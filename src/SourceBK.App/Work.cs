using Avalonia.Threading;

namespace SourceBK;

/// <summary>One build, while it runs and after it ended.</summary>
sealed class Job(Entry entry, string release)
{
    readonly Lock gate = new();
    Progress latest = new("Getting ready");

    public Entry Entry => entry;
    public string Release => release;
    public CancellationTokenSource Stop { get; } = new();
    public DateTime Began { get; } = DateTime.Now;
    public bool Running { get; set; } = true;
    public Outcome? Result { get; set; }

    /// <summary>What went wrong, in words for the user. Null if nothing did.</summary>
    public string? Problem { get; set; }
    public MissingTool? Missing { get; set; }

    public Progress Latest
    {
        get { lock (gate) return latest; }
        set { lock (gate) latest = value; }
    }
}

/// <summary>Runs builds away from the window, so it never freezes. One at a time, like the engine wants it.</summary>
sealed class Work(Library library)
{
    public Job? Now { get; private set; }
    public bool Busy => Now?.Running == true;

    /// <summary>A build started or ended. Always raised on the window's thread.</summary>
    public event Action? Changed;

    public Job? For(Entry entry) => Now?.Entry.Id == entry.Id ? Now : null;

    /// <summary>Forgets a finished job, once the user has moved on from its result.</summary>
    public void Clear()
    {
        if (!Busy) Now = null;
    }

    public async void Start(Entry entry, string release, bool again = false)
    {
        if (Busy) return;
        Job job = Now = new(entry, release);
        Changed?.Invoke();
        try { job.Result = await Task.Run(() => library.Build(entry, release, false, p => job.Latest = p, null, job.Stop.Token, again)); }
        catch (OperationCanceledException) { Now = null; }
        catch (MissingTool ex) { job.Missing = ex; job.Problem = ex.Message; }
        catch (Problem ex) { job.Problem = ex.Message; }
        catch (Exception ex) { job.Problem = $"Something unexpected went wrong: {ex.Message}"; }
        job.Running = false;
        Dispatcher.UIThread.VerifyAccess();
        Changed?.Invoke();
    }
}
