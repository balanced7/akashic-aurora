# A packaged build host can see a redirected AppData path that Explorer cannot.
# Persist the physical path, so the desktop launcher and builder share one host,
# settings directory and launch lock regardless of the process that starts them.
if (-not ('Arsenal.Piano.LaunchPath' -as [type])) {
    Add-Type @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
namespace Arsenal.Piano {
    public static class LaunchPath {
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern SafeFileHandle CreateFile(string path, uint access, uint share,
            IntPtr security, uint creation, uint flags, IntPtr template);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern uint GetFinalPathNameByHandle(SafeFileHandle handle,
            StringBuilder path, uint length, uint flags);
        public static string Resolve(string path) {
            using (var handle = CreateFile(System.IO.Path.GetFullPath(path), 0, 7,
                    IntPtr.Zero, 3, 0x02000000, IntPtr.Zero)) {
                if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                var result = new StringBuilder(32768);
                uint length = GetFinalPathNameByHandle(handle, result, 32768, 0);
                if (length == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
                if (length >= 32768) throw new System.IO.PathTooLongException();
                string resolved = result.ToString();
                if (resolved.StartsWith(@"\\?\UNC\")) return @"\\" + resolved.Substring(8);
                return resolved.StartsWith(@"\\?\") ? resolved.Substring(4) : resolved;
            }
        }
    }
}
'@
}
function Resolve-PianoLaunchPath([string]$Path) { [Arsenal.Piano.LaunchPath]::Resolve($Path) }
