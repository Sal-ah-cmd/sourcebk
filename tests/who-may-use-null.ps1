# Why can't a sandboxed program open NUL? Prints who may, on this Windows.
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class N {
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateFileW(string n, uint a, uint s, IntPtr p, uint c, uint f, IntPtr t);
  [DllImport("advapi32.dll")] static extern uint GetSecurityInfo(IntPtr h, int type, uint what, IntPtr o, IntPtr g, IntPtr d, IntPtr s, out IntPtr sd);
  [DllImport("advapi32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool ConvertSecurityDescriptorToStringSecurityDescriptorW(IntPtr sd, uint rev, uint what, out IntPtr text, out uint len);
  public static string Who() { IntPtr h = CreateFileW("NUL", 0x20000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h == new IntPtr(-1)) return "open failed " + Marshal.GetLastWin32Error();
    IntPtr sd, t; uint n; uint r = GetSecurityInfo(h, 6, 0x4|0x10, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out sd); if (r != 0) return "error " + r; ConvertSecurityDescriptorToStringSecurityDescriptorW(sd, 1, 0x4|0x10, out t, out n); return Marshal.PtrToStringUni(t); }
}
'@
"NUL may be used by: $([N]::Who())"
