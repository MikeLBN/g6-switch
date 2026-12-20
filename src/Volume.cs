// Windows volume of the G6's playback device, through Windows' Core Audio
// API (the same one the taskbar volume slider uses).

using System;
using System.Runtime.InteropServices;

namespace G6Switch
{
    internal static class Volume
    {
        // Changes the G6's volume by delta (0.02 = 2 points). Returns the new
        // level 0..100, or -1 when there's no playback device.
        public static int Change(float delta)
        {
            IAudioEndpointVolume v = Endpoint();
            if (v == null) return -1;
            try
            {
                float level;
                v.GetMasterVolumeLevelScalar(out level);
                level = Math.Max(0f, Math.Min(1f, level + delta));
                // Snap to whole percent so repeated steps stay even.
                level = (float)Math.Round(level * 100f) / 100f;
                Guid ctx = Guid.Empty;
                v.SetMasterVolumeLevelScalar(level, ref ctx);
                if (delta > 0)
                {
                    bool muted;
                    v.GetMute(out muted);
                    if (muted) v.SetMute(false, ref ctx);
                }
                return (int)Math.Round(level * 100f);
            }
            finally
            {
                Marshal.ReleaseComObject(v);
            }
        }

        // Current level 0..100, or -1.
        public static int Get(out bool muted)
        {
            muted = false;
            IAudioEndpointVolume v = Endpoint();
            if (v == null) return -1;
            try
            {
                float level;
                v.GetMasterVolumeLevelScalar(out level);
                v.GetMute(out muted);
                return (int)Math.Round(level * 100f);
            }
            finally
            {
                Marshal.ReleaseComObject(v);
            }
        }

        // The G6's playback device; if it can't be found, the default one.
        private static IAudioEndpointVolume Endpoint()
        {
            IMMDeviceEnumerator en = null;
            IMMDevice chosen = null;
            try
            {
                en = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                chosen = FindG6(en);
                if (chosen == null)
                {
                    try { en.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out chosen); }
                    catch (COMException) { return null; }
                }
                Guid iid = typeof(IAudioEndpointVolume).GUID;
                object o;
                chosen.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out o);
                return (IAudioEndpointVolume)o;
            }
            catch (Exception)
            {
                return null;
            }
            finally
            {
                if (chosen != null) Marshal.ReleaseComObject(chosen);
                if (en != null) Marshal.ReleaseComObject(en);
            }
        }

        private static IMMDevice FindG6(IMMDeviceEnumerator en)
        {
            IMMDeviceCollection all;
            en.EnumAudioEndpoints(EDataFlow.Render, DEVICE_STATE_ACTIVE, out all);
            try
            {
                uint count;
                all.GetCount(out count);
                for (uint i = 0; i < count; i++)
                {
                    IMMDevice dev;
                    all.Item(i, out dev);
                    string name = FriendlyName(dev);
                    if (name != null && IsG6Name(name)) return dev;
                    Marshal.ReleaseComObject(dev);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(all);
            }
            return null;
        }

        // "Speakers (Sound BlasterX G6)", or a name the user gave it that
        // still mentions the G6.
        public static bool IsG6Name(string name)
        {
            string n = name.ToUpperInvariant();
            return n.Contains("SOUND BLASTERX G6") || n.Contains("SOUNDBLASTERX G6") ||
                   n.Contains("SOUND BLASTER X G6") || n.Contains("(G6)") || n.EndsWith(" G6");
        }

        private static string FriendlyName(IMMDevice dev)
        {
            IPropertyStore store = null;
            try
            {
                dev.OpenPropertyStore(STGM_READ, out store);
                PROPERTYKEY key = PKEY_Device_FriendlyName;
                PROPVARIANT pv;
                store.GetValue(ref key, out pv);
                try
                {
                    return pv.vt == VT_LPWSTR ? Marshal.PtrToStringUni(pv.pointer) : null;
                }
                finally
                {
                    PropVariantClear(ref pv);
                }
            }
            catch (Exception)
            {
                return null;
            }
            finally
            {
                if (store != null) Marshal.ReleaseComObject(store);
            }
        }

        private const int CLSCTX_ALL = 0x17;
        private const uint DEVICE_STATE_ACTIVE = 1;
        private const int STGM_READ = 0;
        private const ushort VT_LPWSTR = 31;

        private static readonly PROPERTYKEY PKEY_Device_FriendlyName =
            new PROPERTYKEY(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 14);

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PROPVARIANT pv);

        private enum EDataFlow { Render = 0, Capture = 1, All = 2 }
        private enum ERole { Console = 0, Multimedia = 1, Communications = 2 }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPERTYKEY
        {
            public Guid fmtid;
            public int pid;
            public PROPERTYKEY(Guid f, int p) { fmtid = f; pid = p; }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPVARIANT
        {
            public ushort vt;
            public ushort r1, r2, r3;
            public IntPtr pointer;
            public IntPtr extra;
        }

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorComObject { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            void EnumAudioEndpoints(EDataFlow flow, uint stateMask, out IMMDeviceCollection devices);
            void GetDefaultAudioEndpoint(EDataFlow flow, ERole role, out IMMDevice device);
            void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
            void RegisterEndpointNotificationCallback(IntPtr client);
            void UnregisterEndpointNotificationCallback(IntPtr client);
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceCollection
        {
            void GetCount(out uint count);
            void Item(uint index, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            void Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
            void OpenPropertyStore(int stgmAccess, out IPropertyStore properties);
            void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            void GetState(out uint state);
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            void GetCount(out uint count);
            void GetAt(uint index, out PROPERTYKEY key);
            void GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
            void SetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
            void Commit();
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            void RegisterControlChangeNotify(IntPtr notify);
            void UnregisterControlChangeNotify(IntPtr notify);
            void GetChannelCount(out uint count);
            void SetMasterVolumeLevel(float levelDb, ref Guid context);
            void SetMasterVolumeLevelScalar(float level, ref Guid context);
            void GetMasterVolumeLevel(out float levelDb);
            void GetMasterVolumeLevelScalar(out float level);
            void SetChannelVolumeLevel(uint channel, float levelDb, ref Guid context);
            void SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
            void GetChannelVolumeLevel(uint channel, out float levelDb);
            void GetChannelVolumeLevelScalar(uint channel, out float level);
            void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
            void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }
    }
}
