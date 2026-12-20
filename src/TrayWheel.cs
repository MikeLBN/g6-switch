// Windows doesn't tell tray icons about the mouse wheel, so this watches the
// wheel with a low-level mouse hook and reports turns made while the pointer
// is over our icon. Those turns are kept from reaching the taskbar.

using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace G6Switch
{
    internal sealed class TrayWheel : IDisposable
    {
        // Called on the UI thread with the wheel turn in notches (+ away from you).
        public event Action<float> Turned;

        private readonly NotifyIcon icon;
        private readonly HookProc proc;
        private readonly Control invoker;
        private IntPtr hook;

        public TrayWheel(NotifyIcon icon, Control invoker)
        {
            this.icon = icon;
            this.invoker = invoker;
            proc = OnMouse;
            hook = SetWindowsHookEx(WH_MOUSE_LL, proc, GetModuleHandle(null), 0);
        }

        public bool Active { get { return hook != IntPtr.Zero; } }

        private IntPtr OnMouse(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0 && (int)wParam == WM_MOUSEWHEEL)
            {
                try
                {
                    MSLLHOOKSTRUCT m = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                    short delta = (short)((m.mouseData >> 16) & 0xFFFF);
                    if (delta != 0 && PointerOverIcon())
                    {
                        float notches = delta / 120f;
                        invoker.BeginInvoke((MethodInvoker)delegate
                        {
                            Action<float> h = Turned;
                            if (h != null) h(notches);
                        });
                        return (IntPtr)1;
                    }
                }
                catch (Exception)
                {
                    // Never let a problem here hold up the mouse.
                }
            }
            return CallNextHookEx(hook, code, wParam, lParam);
        }

        private bool PointerOverIcon()
        {
            IntPtr hwnd;
            int id;
            if (!IconIdentity(out hwnd, out id)) return false;

            NOTIFYICONIDENTIFIER nid = new NOTIFYICONIDENTIFIER();
            nid.cbSize = Marshal.SizeOf(typeof(NOTIFYICONIDENTIFIER));
            nid.hWnd = hwnd;
            nid.uID = id;
            RECT r;
            if (Shell_NotifyIconGetRect(ref nid, out r) != 0) return false;

            // GetCursorPos and the icon rectangle use the same (DPI-scaled)
            // coordinates for this process.
            POINT p;
            if (!GetCursorPos(out p)) return false;
            return p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom;
        }

        // NotifyIcon keeps the window and ID it registered with the shell in
        // private fields (.NET Framework 4.x).
        private bool IconIdentity(out IntPtr hwnd, out int id)
        {
            hwnd = IntPtr.Zero;
            id = 0;
            const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic;
            FieldInfo wf = typeof(NotifyIcon).GetField("window", f);
            FieldInfo idf = typeof(NotifyIcon).GetField("id", f);
            if (wf == null || idf == null) return false;
            NativeWindow w = wf.GetValue(icon) as NativeWindow;
            if (w == null || w.Handle == IntPtr.Zero) return false;
            hwnd = w.Handle;
            id = (int)idf.GetValue(icon);
            return true;
        }

        public void Dispose()
        {
            if (hook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(hook);
                hook = IntPtr.Zero;
            }
        }

        private const int WH_MOUSE_LL = 14;
        private const int WM_MOUSEWHEEL = 0x020A;

        private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NOTIFYICONIDENTIFIER
        {
            public int cbSize;
            public IntPtr hWnd;
            public int uID;
            public Guid guidItem;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint threadId);

        [DllImport("user32.dll")]
        private static extern bool UnhookWindowsHookEx(IntPtr hook);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT p);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string name);

        [DllImport("shell32.dll")]
        private static extern int Shell_NotifyIconGetRect(ref NOTIFYICONIDENTIFIER id, out RECT rect);
    }
}
