using Avalonia.Threading;

namespace SourceBK;

/// <summary>One build: while it waits for its turn, while it runs, and after it ended.</summary>
sealed class Job(Entry entry, string? release, bool again)
{
    readonly Lock gate = new();
    Progress latest = new(Lang.Build.GettingReady);

    public Entry Entry => entry;

    /// <summary>Empty until it's known, if the newest one was asked for.</summary>
    public string Release { get; set; } = release ?? "";
    public bool Again => again;
    public CancellationTokenSource Stop { get; } = new();
    public DateTime Began { get; set; }
    public DateTime Ended { get; set; }
    public bool InLine => Began == default;
    public bool Running => !InLine && Ended == default;
    public Outcome? Result { get; set; }

    /// <summary>What went wrong, in words for the user. Null if nothing did.</summary>
    public string? Problem { get; set; }
    public MissingTool? Missing { get; set; }

    /// <summary>What it builds, "Furnace 0.6.8".</summary>
    public string Name => Release.Length == 0 || Versions.IsCode(Release) ? entry.Recipe.Name : Ui.Named(entry, Release);

    public Progress Latest
    {
        get { lock (gate) return latest; }
        set { lock (gate) latest = value; }
    }
}

/// <summary>Runs builds away from the window, so it never freezes. One at a time, like the engine wants it. The others wait in line.</summary>
sealed class Work(Library library)
{
    readonly List<Job> line = [], past = [];

    public Job? Now { get; private set; }
    public IReadOnlyList<Job> Next => line;

    /// <summary>What ended since SourceBK was opened, the last one first. Only the last build of each program.</summary>
    public IReadOnlyList<Job> Past => past;
    public bool Busy => Now != null || line.Count > 0;
    public int Count => line.Count + (Now == null ? 0 : 1);

    /// <summary>A build got in line, started or ended. Always raised on the window's thread.</summary>
    public event Action? Changed;

    public Job? For(string id) => Now?.Entry.Id == id ? Now : line.Find(j => j.Entry.Id == id) ?? past.Find(j => j.Entry.Id == id);

    /// <summary>Forgets how a program's last build ended, or all of them, once the user has moved on.</summary>
    public void Clear(string? id = null) => past.RemoveAll(j => id == null || j.Entry.Id == id);

    /// <summary>Takes a build out of the line again, or stops the one that's running.</summary>
    public void Drop(Job job)
    {
        job.Stop.Cancel();
        if (line.Remove(job)) Changed?.Invoke();
    }

    /// <summary>Builds a version as soon as nothing else is being built. Without one, the newest.</summary>
    public void Start(Entry entry, string? release = null, bool again = false)
    {
        if (For(entry.Id) is { Ended: var ended } && ended == default) return; // It's in there already.
        Clear(entry.Id);
        line.Add(new(entry, release, again));
        if (Now == null) Run(); else Changed?.Invoke();
    }

    async void Run()
    {
        while (line.Count > 0)
        {
            Job job = Now = line[0];
            line.RemoveAt(0);
            job.Began = DateTime.Now;
            Changed?.Invoke();
            bool stopped = false;
            try { job.Result = await Task.Run(() => Build(job)); }
            catch (OperationCanceledException) { stopped = true; }
            catch (MissingTool ex) { job.Missing = ex; job.Problem = ex.Message; }
            catch (Problem ex) { job.Problem = ex.Message; }
            catch (Exception ex) { job.Problem = Lang.Common.Unexpected(ex.Message); }
            Dispatcher.UIThread.VerifyAccess();
            job.Ended = DateTime.Now;
            Now = null;
            if (!stopped) past.Insert(0, job);
        }
        Changed?.Invoke();
    }

    Outcome Build(Job job)
    {
        Entry entry = job.Entry;
        if (job.Release.Length == 0)
        {
            job.Latest = new(Lang.Program.LookingForVersions.TrimEnd('.'));
            (entry, List<string> releases) = library.Look(entry, job.Stop.Token);
            job.Release = entry.Choices.Version ?? Versions.Latest(releases, entry.Choices.Betas) ?? releases[0];
        }
        return library.Build(entry, job.Release, false, p => job.Latest = p, null, job.Stop.Token, job.Again);
    }
}
