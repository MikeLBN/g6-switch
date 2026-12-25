// DropDeck's quick toggles: offers it one for the G6, and tells it when the
// output changed, so that the toggle always shows the real one.

using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace G6Switch
{
    public static class DropDeck
    {
        // Any open DropDeck reads its toggles again when it gets this message.
        public static void OutputChanged()
        {
            uint msg = RegisterWindowMessage("DropDeck.Toggles");
            if (msg != 0) PostMessage(new IntPtr(0xFFFF), msg, IntPtr.Zero, IntPtr.Zero);
        }

        // Adds the G6 toggle to the DropDeck that is running. Returns null, or
        // what stopped it. Doing it again only brings the commands up to date.
        public static string AddToggle(string thisExe)
        {
            string exe = Running();
            if (exe == null) return "Start DropDeck first.";
            if (!KnowsToggles(File.ReadAllBytes(exe))) return "Update DropDeck first.";
            string file = Path.Combine(Path.GetTempPath(), "G6Switch.toggle.json");
            File.WriteAllText(file, ToggleJson(thisExe), new UTF8Encoding(false));
            ProcessStartInfo psi = new ProcessStartInfo(exe, "--add-toggle \"" + file + "\"");
            psi.UseShellExecute = false;
            using (Process p = Process.Start(psi)) p.WaitForExit(8000);
            try { File.Delete(file); } catch (IOException) { }
            return null;
        }

        public static string ToggleJson(string thisExe)
        {
            string run = "\"" + thisExe + "\" ";
            return "{ \"id\": \"g6\", \"name\": \"Sound Blaster G6\", \"icon\": \"headphones\", \"iconOff\": \"speaker\"" +
                ", \"on\": " + Quote(run + "--headphones --quiet") +
                ", \"off\": " + Quote(run + "--speakers --quiet") +
                ", \"state\": " + Quote(run + "--state") +
                ", \"textOn\": \"headphones\", \"textOff\": \"speakers\" }";
        }

        // Older versions don't have the option and would just ignore it.
        public static bool KnowsToggles(byte[] exe)
        {
            return Encoding.Unicode.GetString(exe).Contains("--add-toggle")
                || Encoding.Unicode.GetString(exe, 1, exe.Length - 1).Contains("--add-toggle");
        }

        private static string Quote(string s)
        {
            return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }

        private static string Running()
        {
            foreach (Process p in Process.GetProcessesByName("DropDeck"))
                using (p)
                {
                    try { return p.MainModule.FileName; }
                    catch (Exception) { }
                }
            return null;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string s);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    }
}
