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

    /// <summary>How far its download is, while another program is still being built. Null before that begins, and if it couldn't.</summary>
    public Progress? Coming { get; set; }

    /// <summary>What it needs is here already.</summary>
    public bool Ready { get; set; }
    public bool Failed { get; set; }

    /// <summary>It has to download something, and this connection is a metered one. Until that's over, or the user doesn't mind.</summary>
    public bool Held { get; set; }
    public bool Anyway { get; set; }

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
    public bool Busy => Now != null || line.Exists(j => !j.Held);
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
        Changed?.Invoke();
        if (!running) Run();
    }

    /// <summary>The user wants it now, also over this connection.</summary>
    public void Anyway(Job job)
    {
        (job.Anyway, job.Held) = (true, false);
        Changed?.Invoke();
    }

    bool running;

    /// <summary>The next one that can be built right now. Null if all of them have to download something and the connection is a metered one.</summary>
    async Task<Job?> Free()
    {
        List<Job> held = [];
        foreach (Job job in line.ToList())
            try { if (!job.Anyway && await Task.Run(() => library.Loads(job.Entry, job.Release))) held.Add(job); }
            catch (Problem) { } // Its build runs into the same, and says so.
        bool other = false;
        foreach (Job job in line) if (job.Held != held.Contains(job)) (job.Held, other) = (held.Contains(job), true);
        if (other) Changed?.Invoke();
        return line.Find(j => !j.Held);
    }

    async void Run()
    {
        running = true;
        while (line.Count > 0)
        {
            Job job = line[0];
            if (!job.Anyway && library.Settings.WaitForHotspot && await Task.Run(() => Network.Metered))
            {
                if (await Free() is not { } free) { await Task.Delay(2000); continue; }
                job = free;
            }
            if (!line.Contains(job)) continue; // Taken out meanwhile.
            Now = job;
            job.Held = false;
            line.Remove(job);
            job.Began = DateTime.Now;
            Changed?.Invoke();
            bool stopped = false;
            Ahead(job);
            try
            {
                if (coming is { } still) // Its own download, which began while the one before was being built.
                {
                    job.Latest = job.Coming ?? job.Latest;
                    watched = job;
                    await still;
                    (watched, coming) = (null, null);
                    job.Stop.Token.ThrowIfCancellationRequested();
                }
                job.Result = await Task.Run(() => Build(job));
            }
            catch (OperationCanceledException) { stopped = true; }
            catch (MissingTool ex) { job.Missing = ex; job.Problem = ex.Message; }
            catch (Problem ex) { job.Problem = ex.Message; }
            catch (Exception ex) { job.Problem = Lang.Common.Unexpected(ex.Message); }
            Dispatcher.UIThread.VerifyAccess();
            job.Ended = DateTime.Now;
            Now = null;
            if (!stopped) past.Insert(0, job);
        }
        running = false;
        Changed?.Invoke();
    }

    Task? coming; // What's being downloaded for the next one in line.
    Job? watched;

    /// <summary>
    /// While one program is being compiled, its processor is busy and the internet isn't. So the next one's source comes then.
    /// Only the next one: what's further back may still be taken out of the line.
    /// </summary>
    async void Ahead(Job now)
    {
        while (now.Running)
        {
            await Task.Delay(500);
            if (!now.Running || !now.Latest.Text.StartsWith(Lang.Build.Building(""), StringComparison.Ordinal) || line.Count == 0) continue;
            Job next = line[0];
            if (next.Ready || next.Coming != null || next.Again || next.Failed || !next.Anyway && library.Settings.WaitForHotspot && await Task.Run(() => Network.Metered)) continue;
            if (!now.Running || !line.Contains(next)) continue; // That took a moment.
            next.Coming = new(Lang.Build.GettingReady);
            Task task = coming = Task.Run(() =>
            {
                try
                {
                    string? release = library.Ahead(next.Entry, next.Release, p => { next.Coming = p; if (watched == next) next.Latest = p; }, next.Stop.Token);
                    if (release != null) (next.Release, next.Ready) = (release, true);
                }
                catch (Exception) { } // The build runs into the same, and says so.
                next.Failed = !next.Ready;
                next.Coming = null;
            });
            Changed?.Invoke();
            // Whatever comes first: if the build ends, the next one begins by waiting for this.
            while (!task.IsCompleted && now.Running) await Task.Delay(200);
            if (!now.Running) return;
            if (coming == task) coming = null;
            Changed?.Invoke();
        }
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
