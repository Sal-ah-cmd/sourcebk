namespace SourceBK;

/// <summary>One part of a build, such as "Downloading Furnace #", and how long it took. Numbers are blurred, so that the next version has the same parts.</summary>
public sealed record Stage
{
    public string Name { get; set; } = "";
    public int Seconds { get; set; }
}

/// <summary>A whole build, part by part.</summary>
public sealed record Course
{
    public List<Stage> Stages { get; set; } = [];
    public bool Full { get; set; }               // With all of the processor. In the background it takes longer.
    [System.Text.Json.Serialization.JsonIgnore] public TimeSpan Total => TimeSpan.FromSeconds(Stages.Sum(s => s.Seconds));
}

/// <summary>How long a program's last builds took. One that begins with nothing takes far longer than one that only compiles what's new.</summary>
public sealed record Times : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public Course? Whole { get; set; }
    public Course? Quick { get; set; }

    public static Times Of(ProgramFolder folder)
    {
        try { return File.Exists(folder.Times) ? Json.Read(File.ReadAllText(folder.Times), Json.Default.Times) : new(); }
        catch (Problem) { return new(); } // Only good for guessing.
    }
}

/// <summary>What a build has done so far, and how long the rest takes. That's only said if this program was built before. Anything else would be a guess.</summary>
public sealed class Pace(Course? before, Func<DateTimeOffset>? clock = null)
{
    readonly Func<DateTimeOffset> now = clock ?? (() => DateTimeOffset.UtcNow);
    readonly Lock gate = new();
    readonly List<(string Name, string Key, DateTimeOffset Began)> stages = [];
    int at = -1, percent = -1; // Where that is in the build from before, if it had such a part.
    bool same;

    public void Take(Progress progress)
    {
        string step = progress.Step == null ? "" : $", {char.ToLowerInvariant(progress.Step[0])}{progress.Step[1..]}", name = progress.Text + step, key = Recipe.Blur(progress.Text) + step;
        lock (gate)
        {
            percent = progress.Percent;
            if (stages.Count > 0 && stages[^1].Key == key) return;
            stages.Add((name, key, now()));
            int found = before?.Stages.FindIndex(at + 1, s => s.Name == key) ?? -1;
            same = found >= 0;
            if (same) at = found;
        }
    }

    /// <summary>The parts so far, with how long each took or has taken. Without those that were over at once.</summary>
    public List<(string Name, TimeSpan Took, bool Now)> Parts
    {
        get
        {
            lock (gate)
            {
                List<(string, TimeSpan, bool)> all = [];
                for (int i = 0; i < stages.Count; i++)
                    if (((i + 1 < stages.Count ? stages[i + 1].Began : now()) - stages[i].Began) is var took && (i + 1 == stages.Count || took.TotalSeconds >= 1)) all.Add((stages[i].Name, took, i + 1 == stages.Count));
                return all;
            }
        }
    }

    public TimeSpan? Left
    {
        get
        {
            lock (gate)
            {
                if (before == null || stages.Count == 0) return null;
                double rest = before.Stages.Skip(at + 1).Sum(s => s.Seconds);
                if (!same) return TimeSpan.FromSeconds(rest);
                double here = (now() - stages[^1].Began).TotalSeconds, last = Math.Max(0, before.Stages[at].Seconds - here);
                // Once some of it is done, how quickly that went says more than the last time.
                if (percent is >= 10 and <= 100 && here >= 10) last = here * (100 - percent) / percent is var pace && percent >= 50 ? pace : (pace + last) / 2;
                return TimeSpan.FromSeconds(rest + last);
            }
        }
    }

    public Course Course(bool full)
    {
        lock (gate)
        {
            List<Stage> all = [];
            for (int i = 0; i < stages.Count; i++) all.Add(new() { Name = stages[i].Key, Seconds = (int)Math.Round(((i + 1 < stages.Count ? stages[i + 1].Began : now()) - stages[i].Began).TotalSeconds) });
            return new() { Stages = [.. all.Where(s => s.Seconds > 0)], Full = full };
        }
    }
}

/// <summary>How long a kind of build takes on a PC with four processor cores, and how much room its source and build files need. Measured, not guessed.</summary>
public sealed record Takes
{
    public List<int> Minutes { get; set; } = []; // One number, or the least and the most.
    public int Megabytes { get; set; }
}

/// <summary>What to expect of a build before it begins. Without times, nobody knows. "Mine" means they're from this PC.</summary>
public sealed record Expected(TimeSpan? Least, TimeSpan? Most, bool Mine, long Tools, long Build, long Free)
{
    public long Room => Tools + Build;

    /// <summary>Drives slow down and Windows complains when they're filled to the brim.</summary>
    public bool Fits => Free > Room + (1L << 30);

    static Takes? Known(Recipe recipe, string system)
    {
        if (recipe.For(system)?.Takes is { } said) return said;
        return recipe.Type != null ? TypeBook.Known.All().FirstOrDefault(t => t.Name == recipe.Type)?.Builds.GetValueOrDefault(system)?.Takes : RecipeBook.Known.For(recipe.Source)?.For(system)?.Takes;
    }

    /// <summary>The numbers in recipes, as this PC has shown itself to be: 2 takes twice as long as the PC they were measured on, and 0.5 half as long.</summary>
    public bool Tuned { get; init; }

    /// <summary>
    /// How this PC compares with the one that the times in the recipes are from, going by what was built here from nothing
    /// with all of its processor. The one in the middle counts, so a single odd build doesn't matter. Null without any.
    /// </summary>
    public static double? Speed(Library library)
    {
        List<double> all = [];
        foreach (Entry entry in library.Programs())
            if (Known(entry.Recipe, library.System) is { Minutes: [var least, ..] } takes && Times.Of(entry.Folder).Whole is { Full: true, Total.TotalSeconds: > 5 and var seconds })
                all.Add(seconds / 60 / ((least + takes.Minutes[^1]) / 2.0));
        all.Sort();
        return all.Count == 0 ? null : Math.Clamp(all.Count % 2 == 1 ? all[all.Count / 2] : (all[all.Count / 2 - 1] + all[all.Count / 2]) / 2, 0.1, 10);
    }

    /// <summary>"entry" is the program, if it's in the library already.</summary>
    public static Expected Of(Library library, Recipe recipe, Entry? entry = null)
    {
        ProgramFolder folder = entry?.Folder ?? library.Home.Program(recipe.Id);
        long there = entry == null ? 0 : Files.Size(folder.Work) + Files.Size(folder.Given), tools = library.Tools.Room(recipe.For(library.System)?.Tools ?? []), free = Place.Free(folder.Large);
        Takes? takes = Known(recipe, library.System);
        long build = Math.Max(0, (takes?.Megabytes ?? 0) * (1L << 20) - there);
        if (entry != null && Times.Of(folder) is var times && (there > 0 ? times.Quick ?? times.Whole : times.Whole) is { } course) return new(course.Total, course.Total, true, tools, build, free);
        double? speed = takes is { Minutes.Count: > 0 } ? Speed(library) : null;
        return takes is { Minutes: [var least, ..] } ? new(TimeSpan.FromMinutes(Math.Max(1, least * (speed ?? 1))), TimeSpan.FromMinutes(Math.Max(1, takes.Minutes[^1] * (speed ?? 1))), false, tools, build, free) { Tuned = speed != null } : new(null, null, false, tools, build, free);
    }
}
