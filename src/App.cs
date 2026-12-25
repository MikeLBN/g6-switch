// G6 Switch - a tray icon that switches a Sound BlasterX G6 between its
// speakers (line out) and headphones outputs.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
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

                if (output == Output.Headphones) DrawHeadphones(g, ink);
                else DrawSpeaker(g, ink);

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

        private static void DrawSpeaker(Graphics g, Color ink)
        {
            using (SolidBrush b = new SolidBrush(ink))
            using (Pen p = new Pen(ink, 1.4f))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                PointF[] cone =
                {
                    new PointF(1.5f, 5.6f), new PointF(4.4f, 5.6f), new PointF(8.2f, 2.3f),
                    new PointF(8.2f, 13.7f), new PointF(4.4f, 10.4f), new PointF(1.5f, 10.4f),
                };
                g.FillPolygon(b, cone);
                g.DrawArc(p, 7.0f, 5.2f, 5.6f, 5.6f, -50, 100);
                g.DrawArc(p, 6.2f, 2.6f, 9.0f, 10.8f, -55, 110);
            }
        }

        private static void DrawHeadphones(Graphics g, Color ink)
        {
            using (SolidBrush b = new SolidBrush(ink))
            using (Pen p = new Pen(ink, 1.5f))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                g.DrawArc(p, 2.2f, 1.8f, 11.6f, 12.0f, 180, 180);
                g.DrawLine(p, 2.2f, 7.8f, 2.2f, 10.0f);
                g.DrawLine(p, 13.8f, 7.8f, 13.8f, 10.0f);
                FillRounded(g, b, 1.2f, 8.6f, 4.0f, 6.0f, 1.4f);
                FillRounded(g, b, 10.8f, 8.6f, 4.0f, 6.0f, 1.4f);
            }
        }

        private static void FillRounded(Graphics g, Brush b, float x, float y, float w, float h, float r)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                float d = r * 2;
                path.AddArc(x, y, d, d, 180, 90);
                path.AddArc(x + w - d, y, d, d, 270, 90);
                path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
                path.AddArc(x, y + h - d, d, d, 90, 90);
                path.CloseFigure();
                g.FillPath(b, path);
            }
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
