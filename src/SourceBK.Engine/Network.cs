using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Microsoft.Win32;

namespace SourceBK;

/// <summary>Whether this PC is online over a connection where every download counts: one that Windows calls metered, or a phone's hotspot.</summary>
public static partial class Network
{
    /// <summary>How that's found out. Tests put something else here.</summary>
    internal static Func<bool> Look { get; set; } = () => OperatingSystem.IsWindows() && (Costs(Cost()) || Phone());

    static (DateTime When, bool Is) last;
    static readonly Lock gate = new();

    /// <summary>True on such a connection. Asked at most every few seconds.</summary>
    public static bool Metered
    {
        get
        {
            lock (gate)
            {
                if (DateTime.UtcNow - last.When > TimeSpan.FromSeconds(3)) last = (DateTime.UtcNow, Look());
                return last.Is;
            }
        }
    }

    /// <summary>Has the next question looked up again.</summary>
    internal static void Forget() { lock (gate) last = default; }

    /// <summary>Reads what Windows says about a connection. 1 is one without limits and 0 is unknown. Everything else costs or counts: a plan with a limit, by the megabyte, roaming, or over the limit.</summary>
    internal static bool Costs(uint cost) => (cost & 0xFFFF) is 2 or 4 || (cost & 0x50000) != 0;

    static uint Cost()
    {
        nint pointer = 0;
        try
        {
            Guid manager = new("DCB00C01-570F-4A9B-8D69-199FDBA5723B"), face = typeof(INetworkCostManager).GUID;
            if (CoCreateInstance(manager, 0, 0x17, face, out pointer) != 0) return 0; // Someone has turned that service off.
            return new StrategyBasedComWrappers().GetOrCreateObjectForComInstance(pointer, CreateObjectFlags.UniqueInstance) is INetworkCostManager costs && costs.GetCost(out uint cost, 0) == 0 ? cost : 0;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException) { return 0; }
        finally { if (pointer != 0) Marshal.Release(pointer); }
    }

    /// <summary>
    /// A phone's hotspot is only metered for Windows if the user has said so. But phones can be told apart: an iPhone always
    /// hands out the same few addresses, and Android writes into its answer that it's metered. True if there's no other way to
    /// the internet.
    /// </summary>
    static bool Phone()
    {
        try
        {
            List<NetworkInterface> ways = [.. NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp) && n.GetIPProperties().GatewayAddresses.Any(g => g.Address.ToString() is not ("0.0.0.0" or "::")))];
            return ways.Count > 0 && ways.TrueForAll(n => IsPhone(n.GetIPProperties().GatewayAddresses.Select(g => g.Address.ToString()), Told(n.Id)));
        }
        catch (NetworkInformationException) { return false; }
    }

    internal static bool IsPhone(IEnumerable<string> gateways, byte[] told) => gateways.Contains("172.20.10.1") || told.AsSpan().IndexOf("ANDROID_METERED"u8) >= 0;

    /// <summary>What the other end has told Windows when it connected, as it came.</summary>
    static byte[] Told(string id)
    {
        if (!OperatingSystem.IsWindows()) return [];
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\{id}");
        return key?.GetValue("DhcpInterfaceOptions") as byte[] ?? [];
    }

    [LibraryImport("ole32.dll")] private static partial int CoCreateInstance(in Guid type, nint outer, uint context, in Guid face, out nint pointer);
}

// Only the first one is used.
[GeneratedComInterface, Guid("DCB00008-570F-4A9B-8D69-199FDBA5723B")]
partial interface INetworkCostManager
{
    [PreserveSig] int GetCost(out uint cost, nint address);
    [PreserveSig] int GetDataPlanStatus(nint status, nint address);
    [PreserveSig] int SetDestinationAddresses(uint length, nint addresses, short append);
}
