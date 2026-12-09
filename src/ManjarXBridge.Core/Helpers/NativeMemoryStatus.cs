using System;
using System.Runtime.InteropServices;

namespace ManjarXBridge.Core.Helpers
{
    /// <summary>
    /// GlobalMemoryStatusEx P/Invoke wrapper. This is the most reliable source for
    /// total/available physical memory and commit (RAM + page file) information.
    /// MANJAR uses it as a fallback when WMI fails and as the live source for the
    /// 16 GB low-memory advisor. Values come from the Windows kernel, never estimates.
    /// </summary>
    public static class NativeMemoryStatus
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        public sealed class MemoryStatus
        {
            public bool IsValid { get; set; }
            /// <summary>Windows memory load in percent (0-100).</summary>
            public uint MemoryLoadPercent { get; set; }
            /// <summary>Installed physical RAM actually visible to Windows, in bytes.</summary>
            public long TotalPhysBytes { get; set; }
            /// <summary>Currently available physical memory, in bytes.</summary>
            public long AvailPhysBytes { get; set; }
            /// <summary>Commit limit in bytes (physical RAM + all page files).</summary>
            public long CommitLimitBytes { get; set; }
            /// <summary>Commit charge still available, in bytes.</summary>
            public long CommitAvailableBytes { get; set; }

            public long CommitChargeBytes
            {
                get
                {
                    long used = CommitLimitBytes - CommitAvailableBytes;
                    return used > 0 ? used : 0;
                }
            }
        }

        public static MemoryStatus Read()
        {
            var status = new MEMORYSTATUSEX();
            status.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            try
            {
                if (GlobalMemoryStatusEx(ref status))
                {
                    return new MemoryStatus
                    {
                        IsValid = true,
                        MemoryLoadPercent = status.dwMemoryLoad,
                        TotalPhysBytes = unchecked((long)status.ullTotalPhys),
                        AvailPhysBytes = unchecked((long)status.ullAvailPhys),
                        CommitLimitBytes = unchecked((long)status.ullTotalPageFile),
                        CommitAvailableBytes = unchecked((long)status.ullAvailPageFile)
                    };
                }
            }
            catch (DllNotFoundException)
            {
                // Non-Windows platform (unit tests) - caller must treat this as unavailable.
            }
            catch (EntryPointNotFoundException)
            {
            }
            return new MemoryStatus { IsValid = false };
        }
    }
}
