// Talks to the G6 through Windows' own HID functions (hid.dll, setupapi.dll,
// kernel32.dll). No driver, Creative software or runtime is needed.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace G6Switch
{
    public sealed class G6Device : IDisposable
    {
        private readonly SafeFileHandle handle;
        private readonly int outputLength;
        private readonly int inputLength;
        private readonly bool canRead;

        private G6Device(SafeFileHandle handle, int outputLength, int inputLength, bool canRead)
        {
            this.handle = handle;
            this.outputLength = outputLength;
            this.inputLength = inputLength;
            this.canRead = canRead;
        }

        public void SetOutput(Output output)
        {
            Write(Protocol.SetOutputCommand(output));
        }

        // Asks the G6 which output it is using. Returns Unknown if it doesn't say.
        public Output QueryOutput()
        {
            if (!canRead || inputLength < 2) return Output.Unknown;
            Native.HidD_FlushQueue(handle);
            Write(Protocol.QueryOutputCommand());

            DateTime until = DateTime.UtcNow.AddMilliseconds(700);
            while (DateTime.UtcNow < until)
            {
                byte[] report = Read((int)Math.Max(50, (until - DateTime.UtcNow).TotalMilliseconds));
                if (report == null) break;
                Output o = Protocol.ParseOutputReport(report);
                if (o != Output.Unknown) return o;
            }
            return Output.Unknown;
        }

        private void Write(byte[] payload)
        {
            byte[] buf = Protocol.BuildReport(payload, outputLength);
            uint written;
            int err = Transfer(true, buf, 1000, out written);
            if (err == Native.ERROR_TIMEOUT)
                throw new TimeoutException("The G6 didn't take the command.");
            if (err != 0)
            {
                // Some collections only take reports through this call.
                if (!Native.HidD_SetOutputReport(handle, buf, (uint)buf.Length))
                    throw new Win32Exception(err);
            }
            Thread.Sleep(30);
        }

        private byte[] Read(int timeoutMs)
        {
            byte[] buf = new byte[inputLength];
            uint read;
            if (Transfer(false, buf, timeoutMs, out read) != 0 || read == 0) return null;
            if (read < buf.Length) Array.Resize(ref buf, (int)read);
            return buf;
        }

        // One overlapped ReadFile/WriteFile with a timeout. The buffer and the
        // OVERLAPPED block stay pinned until the I/O is over. Returns 0 or a
        // Win32 error code (ERROR_TIMEOUT when it took too long).
        private int Transfer(bool write, byte[] buf, int timeoutMs, out uint count)
        {
            count = 0;
            GCHandle pin = GCHandle.Alloc(buf, GCHandleType.Pinned);
            IntPtr ov = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NativeOverlapped)));
            ManualResetEvent done = new ManualResetEvent(false);
            try
            {
                NativeOverlapped o = new NativeOverlapped();
                o.EventHandle = done.SafeWaitHandle.DangerousGetHandle();
                Marshal.StructureToPtr(o, ov, false);

                IntPtr data = pin.AddrOfPinnedObject();
                bool ok = write
                    ? Native.WriteFile(handle, data, (uint)buf.Length, IntPtr.Zero, ov)
                    : Native.ReadFile(handle, data, (uint)buf.Length, IntPtr.Zero, ov);
                if (!ok)
                {
                    int err = Marshal.GetLastWin32Error();
                    if (err != Native.ERROR_IO_PENDING) return err;
                    if (!done.WaitOne(timeoutMs))
                    {
                        Native.CancelIo(handle);
                        // Wait for the cancel to finish before unpinning.
                        Native.GetOverlappedResult(handle, ov, out count, true);
                        count = 0;
                        return Native.ERROR_TIMEOUT;
                    }
                }
                if (!Native.GetOverlappedResult(handle, ov, out count, false))
                    return Marshal.GetLastWin32Error();
                return 0;
            }
            finally
            {
                done.Close();
                Marshal.FreeHGlobal(ov);
                pin.Free();
            }
        }

        public void Dispose()
        {
            handle.Dispose();
        }

        // Opens the G6's control interface. Returns null and a reason when it
        // can't.
        public static G6Device Open(out string problem)
        {
            problem = null;
            bool sawG6 = false;
            List<string> paths = EnumerateHidPaths();

            // The control interface first; any other G6 collection after it.
            paths.Sort(delegate (string a, string b)
            {
                int ra = Protocol.IsControlPath(a) ? 0 : 1;
                int rb = Protocol.IsControlPath(b) ? 0 : 1;
                return ra != rb ? ra.CompareTo(rb) : string.CompareOrdinal(a, b);
            });

            foreach (string path in paths)
            {
                if (!Protocol.IsG6Path(path)) continue;
                sawG6 = true;
                if (!Protocol.IsControlPath(path)) continue;

                bool canRead;
                SafeFileHandle h = OpenPath(path, out canRead);
                if (h == null) continue;

                int outLen, inLen;
                if (!GetCaps(h, out outLen, out inLen) || outLen < 2)
                {
                    h.Dispose();
                    continue;
                }
                return new G6Device(h, outLen, inLen, canRead);
            }

            problem = sawG6
                ? "The G6 was found, but Windows wouldn't let this app open its control interface."
                : "No Sound BlasterX G6 is connected.";
            return null;
        }

        public static bool IsConnected()
        {
            foreach (string path in EnumerateHidPaths())
                if (Protocol.IsG6Path(path)) return true;
            return false;
        }

        private static SafeFileHandle OpenPath(string path, out bool canRead)
        {
            canRead = true;
            uint[] modes = new uint[] { Native.GENERIC_READ | Native.GENERIC_WRITE, Native.GENERIC_WRITE };
            foreach (uint access in modes)
            {
                SafeFileHandle h = Native.CreateFile(path, access,
                    Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero,
                    Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
                if (!h.IsInvalid)
                {
                    canRead = (access & Native.GENERIC_READ) != 0;
                    return h;
                }
                h.Dispose();
            }
            return null;
        }

        private static bool GetCaps(SafeFileHandle h, out int outputLength, out int inputLength)
        {
            outputLength = 0;
            inputLength = 0;
            IntPtr pre;
            if (!Native.HidD_GetPreparsedData(h, out pre)) return false;
            try
            {
                Native.HIDP_CAPS caps;
                if (Native.HidP_GetCaps(pre, out caps) != Native.HIDP_STATUS_SUCCESS) return false;
                outputLength = caps.OutputReportByteLength;
                inputLength = caps.InputReportByteLength;
                return true;
            }
            finally
            {
                Native.HidD_FreePreparsedData(pre);
            }
        }

        private static List<string> EnumerateHidPaths()
        {
            List<string> paths = new List<string>();
            Guid hidGuid;
            Native.HidD_GetHidGuid(out hidGuid);
            IntPtr set = Native.SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero,
                Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
            if (set == IntPtr.Zero || set == new IntPtr(-1)) return paths;
            try
            {
                for (uint i = 0; ; i++)
                {
                    Native.SP_DEVICE_INTERFACE_DATA did = new Native.SP_DEVICE_INTERFACE_DATA();
                    did.cbSize = Marshal.SizeOf(typeof(Native.SP_DEVICE_INTERFACE_DATA));
                    if (!Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hidGuid, i, ref did))
                        break;

                    uint needed;
                    Native.SetupDiGetDeviceInterfaceDetail(set, ref did, IntPtr.Zero, 0, out needed, IntPtr.Zero);
                    if (needed == 0) continue;

                    IntPtr detail = Marshal.AllocHGlobal((int)needed);
                    try
                    {
                        // cbSize is 8 on 64-bit and 6 on 32-bit (4 + one WCHAR, packed).
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                        if (Native.SetupDiGetDeviceInterfaceDetail(set, ref did, detail, needed, out needed, IntPtr.Zero))
                        {
                            string path = Marshal.PtrToStringUni(new IntPtr(detail.ToInt64() + 4));
                            if (!string.IsNullOrEmpty(path)) paths.Add(path);
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(detail);
                    }
                }
            }
            finally
            {
                Native.SetupDiDestroyDeviceInfoList(set);
            }
            return paths;
        }
    }

    internal static class Native
    {
        public const uint GENERIC_READ = 0x80000000;
        public const uint GENERIC_WRITE = 0x40000000;
        public const uint FILE_SHARE_READ = 0x1;
        public const uint FILE_SHARE_WRITE = 0x2;
        public const uint OPEN_EXISTING = 3;
        public const uint FILE_FLAG_OVERLAPPED = 0x40000000;
        public const uint DIGCF_PRESENT = 0x2;
        public const uint DIGCF_DEVICEINTERFACE = 0x10;
        public const int HIDP_STATUS_SUCCESS = 0x00110000;
        public const int ERROR_IO_PENDING = 997;
        public const int ERROR_TIMEOUT = 1460;

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVICE_INTERFACE_DATA
        {
            public int cbSize;
            public Guid InterfaceClassGuid;
            public int Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDP_CAPS
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        [DllImport("hid.dll")]
        public static extern void HidD_GetHidGuid(out Guid guid);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr data);

        [DllImport("hid.dll")]
        public static extern bool HidD_FreePreparsedData(IntPtr data);

        [DllImport("hid.dll")]
        public static extern int HidP_GetCaps(IntPtr data, out HIDP_CAPS caps);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_SetOutputReport(SafeFileHandle h, byte[] buf, uint len);

        [DllImport("hid.dll")]
        public static extern bool HidD_FlushQueue(SafeFileHandle h);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr parent, uint flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr devInfo, ref Guid classGuid, uint index, ref SP_DEVICE_INTERFACE_DATA data);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SP_DEVICE_INTERFACE_DATA data, IntPtr detail, uint detailSize, out uint required, IntPtr devInfo);

        [DllImport("setupapi.dll")]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool WriteFile(SafeFileHandle h, IntPtr buf, uint len, IntPtr written, IntPtr ov);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadFile(SafeFileHandle h, IntPtr buf, uint len, IntPtr read, IntPtr ov);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetOverlappedResult(SafeFileHandle h, IntPtr ov, out uint transferred, bool wait);

        [DllImport("kernel32.dll")]
        public static extern bool CancelIo(SafeFileHandle h);
    }
}
