using System.Security;
using System.Security.Principal;

namespace SourceBK;

/// <summary>Has Windows start the check every few hours. Nothing of SourceBK runs in between.</summary>
public static class Schedule
{
    internal const string Name = "SourceBK updates";
    static readonly string Tasks = Path.Combine(Environment.SystemDirectory, "schtasks.exe");

    public static void Set(string exe, Settings settings)
    {
        if (!OperatingSystem.IsWindows()) return;
        string file = Path.Combine(Path.GetTempPath(), $"sourcebk-{Guid.NewGuid():N}.xml");
        File.WriteAllText(file, Xml(exe, settings, WindowsIdentity.GetCurrent().Name, DateTime.Now), System.Text.Encoding.Unicode);
        List<string> said = [];
        try
        {
            if (Runner.Run(new(Tasks, ["/Create", "/F", "/TN", Name, "/XML", file], Path.GetTempPath(), Surroundings.Clean()), said.Add) != 0)
                throw new Problem(Lang.Library.Schedule(string.Join(' ', said)));
        }
        finally { File.Delete(file); }
    }

    public static void Remove()
    {
        if (OperatingSystem.IsWindows()) Runner.Run(new(Tasks, ["/Delete", "/F", "/TN", Name], Path.GetTempPath(), Surroundings.Clean()));
    }

    public static bool Exists() =>
        OperatingSystem.IsWindows() && Runner.Run(new(Tasks, ["/Query", "/TN", Name], Path.GetTempPath(), Surroundings.Clean())) == 0;

    /// <summary>
    /// Besides every few hours, Windows also starts it when the night begins or when nobody uses the PC, if updates wait for that.
    /// SourceBK then sees itself whether there's something to do.
    /// </summary>
    static string Also(Settings settings, DateTime now) => settings.BuildWhen switch
    {
        Moment.Night => $"<CalendarTrigger><StartBoundary>{now.Date.AddHours(settings.NightFrom).AddMinutes(5):yyyy-MM-ddTHH:mm:ss}</StartBoundary><ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay></CalendarTrigger>",
        Moment.Idle => "<IdleTrigger />",
        _ => "",
    };

    /// <summary>Runs as the user, without extra rights, only with a network, and catches up if the PC was off.</summary>
    public static string Xml(string exe, Settings settings, string user, DateTime now) => $"""
        <?xml version="1.0" encoding="UTF-16"?>
        <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <RegistrationInfo><Description>Looks for new versions of the programs you build with SourceBK.</Description></RegistrationInfo>
          <Triggers>
            <TimeTrigger>
              <Repetition><Interval>PT{Math.Clamp(settings.CheckHours, 1, 168)}H</Interval></Repetition>
              <StartBoundary>{now.AddMinutes(10):yyyy-MM-ddTHH:mm:ss}</StartBoundary>
            </TimeTrigger>{Also(settings, now)}
          </Triggers>
          <Principals><Principal id="User"><UserId>{SecurityElement.Escape(user)}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>
          <Settings>
            <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
            <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
            <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
            <StartWhenAvailable>true</StartWhenAvailable>
            <RunOnlyIfNetworkAvailable>true</RunOnlyIfNetworkAvailable>
            <ExecutionTimeLimit>PT12H</ExecutionTimeLimit>
            <Priority>7</Priority>
          </Settings>
          <Actions Context="User"><Exec><Command>{SecurityElement.Escape(exe)}</Command><Arguments>--check</Arguments></Exec></Actions>
        </Task>
        """;
}
