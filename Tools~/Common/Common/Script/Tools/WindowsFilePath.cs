using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace AIO
{
    // The NT volume name also works with drive aliases and UNC roots.
    internal static class WindowsFilePath
    {
        private const uint OpenExisting = 3;
        private const uint BackupSemantics = 0x02000000;
        private const uint OpenReparsePoint = 0x00200000;
        private const uint VolumeNameNt = 2;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(string name, uint access, FileShare share, IntPtr security,
                                                         uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandleW(SafeFileHandle handle, StringBuilder name, uint size, uint flags);

        internal static string DirectoryPrefix(string root)
        {
            using (var handle = CreateFileW(root, 0, FileShare.ReadWrite | FileShare.Delete, IntPtr.Zero, OpenExisting,
                                            BackupSemantics | OpenReparsePoint, IntPtr.Zero))
            {
                if (handle.IsInvalid) throw PathError();
                return Resolve(handle).TrimEnd('\\') + "\\";
            }
        }

        internal static string Resolve(SafeFileHandle handle)
        {
            var name = new StringBuilder(512);
            while (true)
            {
                uint length = GetFinalPathNameByHandleW(handle, name, (uint)name.Capacity, VolumeNameNt);
                if (length == 0) throw PathError();
                if (length < name.Capacity) return name.ToString();
                name.EnsureCapacity(checked((int)length + 1));
            }
        }

        private static IOException PathError() =>
            new IOException("Cannot verify the opened filesystem path.", new Win32Exception(Marshal.GetLastWin32Error()));
    }
}
