// G6 Switch - a tray icon that switches a Sound BlasterX G6 between its
// speakers (line out) and headphones outputs.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("G6 Switch")]
[assembly: AssemblyProduct("G6 Switch")]
[assembly: AssemblyDescription("Switches a Sound BlasterX G6 between speakers and headphones")]

namespace G6Switch
{
    internal static class Device
    {
        private static readonly object gate = new object();

        // Runs one exchange with the G6. Returns the output it ends up on
        // (Unknown if it couldn't tell) or throws with a readable message.
        public static Output Run(Output target)
        {
            lock (gate)
            {
                string problem;
                using (G6Device dev = G6Device.Open(out problem))
                {
                    if (dev == null) throw new InvalidOperationException(problem);
                    if (target == Output.Unknown) return dev.QueryOutput();
                    dev.SetOutput(target);
                    Output now = dev.QueryOutput();
                    return now == Output.Unknown ? target : now;
                }
            }
        }

        public static Output Toggle()
        {
            Output now = Run(Output.Unknown);
            return Run(Protocol.Other(now));
        }
    }

    internal static class Glyphs
    {
        public static bool TaskbarIsLight()
        {
            try
            {
                object v = Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "SystemUsesLightTheme", 0);
                return v is int && (int)v == 1;
            }
            catch { return false; }
        }

        public static Bitmap Draw(Output output, bool connected, bool lightTaskbar, int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                Color ink = lightTaskbar ? Color.FromArgb(28, 28, 28) : Color.White;
                if (!connected) ink = Color.FromArgb(150, ink);
                float s = size / 16f;
                g.ScaleTransform(s, s);

                using (GraphicsPath shape = Shape(output == Output.Headphones ? Headphones : Speaker))
                using (SolidBrush b = new SolidBrush(ink))
                    g.FillPath(b, shape);

                if (!connected)
                {
                    using (Pen slash = new Pen(Color.FromArgb(230, 70, 60), 1.8f))
                    {
                        slash.StartCap = slash.EndCap = LineCap.Round;
                        g.DrawLine(slash, 2.2f, 13.8f, 13.8f, 2.2f);
                    }
                }
            }
            return bmp;
        }

        // speaker_2_16_filled and headphones_16_filled from Microsoft's Fluent UI System Icons
        // (MIT, see licenses), on a 16 x 16 grid. Curves only: M start, L line, C curve, Z close.
        private const string Speaker =
            "M 9 2.5 C 9 2.3 8.88 2.12 8.7 2.04 C 8.51 1.96 8.29 2 8.15 2.14 L 5.22 5 L 3.5 5 C 2.67 5 2 5.66 " +
            "2 6.5 L 2 9.5 C 2 10.32 2.67 11 3.5 11 L 5.22 11 L 8.15 13.87 C 8.3 14.01 8.51 14.05 8.7 13.97 C " +
            "8.89 13.89 9.01 13.7 9 13.5 L 9 2.5 Z M 10.11 5.19 C 10.28 4.98 10.59 4.94 10.81 5.11 L 10.82 " +
            "5.11 L 10.84 5.13 L 11.03 5.31 C 11.13 5.43 11.29 5.61 11.43 5.85 C 11.73 6.33 12 7.05 12 8 C " +
            "12.02 8.99 11.67 9.94 11.03 10.69 L 10.83 10.89 L 10.82 10.89 C 10.82 10.89 10.37 11.13 10.12 " +
            "10.81 C 9.95 10.6 9.98 10.28 10.19 10.11 L 10.21 10.1 L 10.29 10.01 C 10.37 9.93 10.47 9.8 10.58 " +
            "9.63 C 10.78 9.28 11 8.75 11 8 C 11.02 7.27 10.77 6.56 10.3 6 L 10.19 5.89 C 9.98 5.72 9.94 5.41 " +
            "10.11 5.19 Z M 11.81 3.11 C 11.67 2.98 11.47 2.94 11.3 3 C 11.12 3.07 10.99 3.23 10.97 3.41 C " +
            "10.95 3.6 11.03 3.79 11.19 3.89 L 11.2 3.9 L 11.45 4.14 C 12.45 5.17 13.01 6.56 13 8 C 13.01 " +
            "9.56 12.35 11.05 11.2 12.1 L 11.19 12.1 C 10.97 12.27 10.93 12.59 11.1 12.81 C 11.27 13.03 11.59 " +
            "13.07 11.81 12.9 L 11.85 12.86 L 12.17 12.56 C 13.35 11.34 14.01 9.7 14 8 C 14.01 6.15 13.23 " +
            "4.38 11.85 3.14 L 11.82 3.12 L 11.81 3.11 Z";
        private const string Headphones =
            "M 8 1 C 11.87 1 15 4.13 15 8 L 15 12.5 C 15 13.88 13.88 15 12.5 15 L 10.5 15 C 10.22 15 10 14.78 " +
            "10 14.5 L 10 9.5 C 10 9.22 10.22 9 10.5 9 L 14 9 L 14 8 C 14 4.69 11.31 2 8 2 C 4.69 2 2 4.69 2 " +
            "8 L 2 9 L 5.5 9 C 5.78 9 6 9.22 6 9.5 L 6 14.5 C 6 14.78 5.78 15 5.5 15 L 3.5 15 C 2.22 15 1.14 " +
            "14.03 1.01 12.76 L 1 12.5 L 1 8 C 1 4.13 4.13 1 8 1 Z";

        private static GraphicsPath Shape(string data)
        {
            GraphicsPath path = new GraphicsPath(FillMode.Winding);
            string[] t = data.Split(' ');
            PointF at = PointF.Empty;
            int i = 0;
            while (i < t.Length)
            {
                string c = t[i++];
                if (c == "Z") { path.CloseFigure(); continue; }
                PointF p = Next(t, ref i);
                if (c == "M") path.StartFigure();
                else if (c == "L") path.AddLine(at, p);
                else
                {
                    PointF q = Next(t, ref i), r = Next(t, ref i);
                    path.AddBezier(at, p, q, r);
                    p = r;
                }
                at = p;
            }
            return path;
        }

        private static PointF Next(string[] t, ref int i)
        {
            float x = float.Parse(t[i++], CultureInfo.InvariantCulture);
            return new PointF(x, float.Parse(t[i++], CultureInfo.InvariantCulture));
        }
    }

    internal static class Startup
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string Name = "G6 Switch";

        public static bool Enabled
        {
            get
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && k.GetValue(Name) != null;
            }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) k.SetValue(Name, "\"" + Application.ExecutablePath + "\"");
                    else k.DeleteValue(Name, false);
                }
            }
        }
    }

    internal sealed class TrayApp : ApplicationContext
    {
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly ToolStripMenuItem speakersItem = new ToolStripMenuItem("Speakers");
        private readonly ToolStripMenuItem headphonesItem = new ToolStripMenuItem("Headphones");
        private readonly ToolStripMenuItem startupItem = new ToolStripMenuItem("Start with Windows");
        private readonly ToolStripMenuItem dropDeckItem = new ToolStripMenuItem("Add to DropDeck");
        private readonly System.Windows.Forms.Timer poll = new System.Windows.Forms.Timer();
        private readonly SynchronizationContext ui;

        private Output current = Output.Unknown;
        private Output shown = Output.Speakers;
        private bool connected;
        private bool busy;
        private Icon icon;
        private readonly Control invoker = new Control();
        private TrayWheel wheel;
        private int volume = -1;
        private bool muted;

        public TrayApp()
        {
            ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

            ToolStripMenuItem title = new ToolStripMenuItem("G6 Switch " + Program.Version);
            title.Enabled = false;
            ToolStripMenuItem exit = new ToolStripMenuItem("Exit");

            speakersItem.Click += delegate { Switch(Output.Speakers, true); };
            headphonesItem.Click += delegate { Switch(Output.Headphones, true); };
            startupItem.Click += delegate
            {
                try { Startup.Enabled = !startupItem.Checked; }
                catch (Exception ex) { Notify("Couldn't change the startup setting", ex.Message, ToolTipIcon.Error); }
                startupItem.Checked = Startup.Enabled;
            };
            exit.Click += delegate { ExitThread(); };
            dropDeckItem.Click += delegate
            {
                string problem;
                try { problem = DropDeck.AddToggle(Application.ExecutablePath); }
                catch (Exception ex) { problem = ex.Message; }
                if (problem != null) Notify("Couldn't add the toggle", problem, ToolTipIcon.Warning);
            };

            menu.Items.AddRange(new ToolStripItem[]
            {
                title, new ToolStripSeparator(), speakersItem, headphonesItem,
                new ToolStripSeparator(), startupItem, dropDeckItem, exit,
            });
            menu.Opening += delegate { startupItem.Checked = Startup.Enabled; Refresh(); };

            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate (object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) Switch(Protocol.Other(shown), true);
            };
            ReadVolume();
            UpdateTray();
            tray.Visible = true;

            // Scrolling over the icon changes the G6's volume.
            invoker.CreateControl();
            wheel = new TrayWheel(tray, invoker);
            wheel.Turned += OnWheel;

            SystemEvents.UserPreferenceChanged += OnPreferenceChanged;

            poll.Interval = 4000;
            poll.Tick += delegate { ReadVolume(); Refresh(); };
            poll.Start();
            Refresh();
        }

        // Reads the G6's output so the icon follows changes made elsewhere
        // (Sound Blaster Command, unplugging).
        private void Refresh()
        {
            if (busy) return;
            busy = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Output o = Output.Unknown;
                bool ok = true;
                try { o = Device.Run(Output.Unknown); }
                catch { ok = false; }
                ui.Post(delegate
                {
                    busy = false;
                    bool changed = connected != ok || (ok && o != Output.Unknown && o != current);
                    connected = ok;
                    if (ok && o != Output.Unknown) current = o;
                    if (changed) DropDeck.OutputChanged();
                    UpdateTray();
                }, null);
            });
        }

        // 2 points per wheel notch, like the taskbar volume icon.
        private void OnWheel(float notches)
        {
            int v = Volume.Change(notches * 0.02f);
            if (v < 0) return;
            ReadVolume();
            UpdateTray();
        }

        private void ReadVolume()
        {
            try { volume = Volume.Get(out muted); }
            catch { volume = -1; }
        }

        private void Switch(Output target, bool fromUser)
        {
            if (busy) return;
            busy = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Output result = Output.Unknown;
                string error = null;
                try { result = Device.Run(target); }
                catch (Exception ex) { error = ex.Message; }
                ui.Post(delegate
                {
                    busy = false;
                    if (error == null)
                    {
                        connected = true;
                        current = result;
                        DropDeck.OutputChanged();
                        if (result != target)
                            Notify("The G6 didn't switch", "It stayed on " + Name(result).ToLowerInvariant() + ".", ToolTipIcon.Warning);
                    }
                    else
                    {
                        connected = G6Device.IsConnected();
                        if (fromUser) Notify("Couldn't switch the G6", error, ToolTipIcon.Error);
                    }
                    UpdateTray();
                }, null);
            });
        }

        private void UpdateTray()
        {
            if (current != Output.Unknown) shown = current;
            speakersItem.Checked = connected && current == Output.Speakers;
            headphonesItem.Checked = connected && current == Output.Headphones;
            speakersItem.Enabled = headphonesItem.Enabled = connected;

            string vol = volume < 0 ? "" : muted ? "\nVolume: muted" : "\nVolume: " + volume + "%";
            string text = !connected ? "G6 Switch - G6 not connected" + vol
                : current == Output.Unknown ? "G6 Switch" + vol
                : "G6: " + Name(current) + vol + "\nClick to switch, scroll for volume";
            tray.Text = text.Length > 63 ? text.Substring(0, 63) : text;

            Icon old = icon;
            int size = SystemInformation.SmallIconSize.Width;
            using (Bitmap bmp = Glyphs.Draw(shown, connected, Glyphs.TaskbarIsLight(), size))
            {
                IntPtr h = bmp.GetHicon();
                icon = (Icon)Icon.FromHandle(h).Clone();
                NativeIcons.DestroyIcon(h);
            }
            tray.Icon = icon;
            if (old != null) old.Dispose();
        }

        private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            ui.Post(delegate { UpdateTray(); }, null);
        }

        private void Notify(string title, string text, ToolTipIcon kind)
        {
            tray.ShowBalloonTip(4000, title, string.IsNullOrEmpty(text) ? title : text, kind);
        }

        private static string Name(Output o)
        {
            return o == Output.Headphones ? "Headphones" : o == Output.Speakers ? "Speakers" : "Unknown";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
                if (wheel != null) wheel.Dispose();
                invoker.Dispose();
                poll.Dispose();
                tray.Visible = false;
                tray.Dispose();
                menu.Dispose();
                if (icon != null) icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal static class NativeIcons
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr h);
    }

    internal static class Program
    {
        public static string Version
        {
            get
            {
                object[] a = Assembly.GetExecutingAssembly()
                    .GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false);
                string v = a.Length > 0 ? ((AssemblyInformationalVersionAttribute)a[0]).InformationalVersion
                    : Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
                return "v" + v;
            }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--state") return State();

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args.Length > 0)
            {
                bool quiet = Array.IndexOf(args, "--quiet") > 0;
                string a = args[0].TrimStart('-', '/').ToLowerInvariant();
                if (a == "smoke") return Smoke(args.Length > 1 ? args[1] : "icons.png");
                Output target;
                if (a == "speakers") target = Output.Speakers;
                else if (a == "headphones") target = Output.Headphones;
                else if (a == "toggle") target = Output.Unknown;
                else
                {
                    MessageBox.Show("Usage: G6Switch.exe [--speakers | --headphones | --toggle] [--quiet]\n       G6Switch.exe --state",
                        "G6 Switch", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 2;
                }
                try
                {
                    if (target == Output.Unknown) Device.Toggle();
                    else Device.Run(target);
                    DropDeck.OutputChanged();
                    return 0;
                }
                catch (Exception ex)
                {
                    if (!quiet) MessageBox.Show(ex.Message, "G6 Switch", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return 1;
                }
            }

            bool first;
            using (Mutex single = new Mutex(true, @"Local\G6Switch.Tray", out first))
            {
                if (!first) return 0;
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                using (TrayApp app = new TrayApp())
                    Application.Run(app);
            }
            return 0;
        }

        // For other programs: 0 headphones, 1 speakers, 2 not connected.
        private static int State()
        {
            try
            {
                Output o = Device.Run(Output.Unknown);
                if (o == Output.Unknown) o = Device.Run(Output.Unknown);
                return o == Output.Headphones ? 0 : o == Output.Speakers ? 1 : 2;
            }
            catch (Exception) { return 2; }
        }

        // CI check: draws every icon state into one picture and builds the
        // tray menu, without touching any device.
        private static int Smoke(string file)
        {
            Output[] outs = { Output.Speakers, Output.Headphones };
            int[] sizes = { 16, 20, 24, 32, 64 };
            using (Bitmap sheet = new Bitmap(sizes.Length * 72, 4 * 72))
            using (Graphics g = Graphics.FromImage(sheet))
            {
                int row = 0;
                foreach (bool light in new[] { false, true })
                    foreach (Output o in outs)
                    {
                        g.FillRectangle(new SolidBrush(light ? Color.FromArgb(238, 238, 238) : Color.FromArgb(32, 32, 32)),
                            0, row * 72, sheet.Width, 72);
                        for (int i = 0; i < sizes.Length; i++)
                        {
                            using (Bitmap on = Glyphs.Draw(o, true, light, sizes[i]))
                                g.DrawImage(on, i * 72 + 4, row * 72 + 4);
                            using (Bitmap off = Glyphs.Draw(o, false, light, Math.Min(sizes[i], 32)))
                                g.DrawImage(off, i * 72 + 36, row * 72 + 36);
                        }
                        row++;
                    }
                sheet.Save(file, ImageFormat.Png);
            }
            byte[] s = Protocol.SetOutputCommand(Output.Headphones);
            return s.Length == Protocol.PayloadLength ? 0 : 3;
        }
    }
}
