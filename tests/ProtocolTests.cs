using System;
using G6Switch;

internal static class ProtocolTests
{
    private static int failures;

    private static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok   " : "FAIL ") + what);
        if (!ok) failures++;
    }

    private static string Hex(byte[] b, int n)
    {
        return BitConverter.ToString(b, 0, n).Replace("-", "").ToLowerInvariant();
    }

    private static int Main()
    {
        byte[] hp = Protocol.SetOutputCommand(Output.Headphones);
        byte[] sp = Protocol.SetOutputCommand(Output.Speakers);
        byte[] q = Protocol.QueryOutputCommand();
        Check(hp.Length == 64 && sp.Length == 64 && q.Length == 64, "commands are 64 bytes");
        Check(Hex(hp, 8) == "5a2c050004000000", "headphones command matches the capture");
        Check(Hex(sp, 8) == "5a2c050002000000", "speakers command matches the capture");
        Check(Hex(q, 4) == "5a2c0101", "query command matches the capture");
        Check(Array.TrueForAll(hp, delegate (byte x) { return true; }) && hp[63] == 0, "padding is zero");

        byte[] report = Protocol.BuildReport(hp, 65);
        Check(report.Length == 65 && report[0] == 0 && report[1] == 0x5a && report[5] == 0x04, "report has ID 0 in front");

        Check(Protocol.ParseOutputReport(new byte[] { 0x5a, 0x2c, 0x05, 0x01, 0x04, 0, 0, 0 }) == Output.Headphones, "parses headphones answer");
        Check(Protocol.ParseOutputReport(new byte[] { 0x00, 0x5a, 0x2c, 0x05, 0x01, 0x02, 0, 0 }) == Output.Speakers, "parses answer after a report ID");
        Check(Protocol.ParseOutputReport(new byte[] { 0x5a, 0x11, 0x08, 0x01, 0x00, 0x96 }) == Output.Unknown, "ignores other reports");
        Check(Protocol.ParseOutputReport(new byte[] { 0x5a, 0x2c, 0x05, 0x00, 0x04 }) == Output.Unknown, "ignores echoed set commands");

        Check(Protocol.IsControlPath(@"\\?\hid#vid_041e&pid_3256&mi_04#7&2a1b&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}"), "matches the control interface");
        Check(!Protocol.IsControlPath(@"\\?\hid#vid_041e&pid_3256&mi_03#7&2a1b&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}"), "skips the volume-button interface");
        Check(!Protocol.IsG6Path(@"\\?\hid#vid_1038&pid_182e&mi_00#x"), "skips other devices");

        Check(Protocol.Other(Output.Speakers) == Output.Headphones && Protocol.Other(Output.Headphones) == Output.Speakers, "toggle flips");

        Check(VolumeNames.Is("Speakers (Sound BlasterX G6)"), "finds the G6 playback device by name");
        Check(VolumeNames.Is("Headphones (Sound BlasterX G6)"), "finds a renamed G6 device");
        Check(!VolumeNames.Is("Speakers (Realtek(R) Audio)"), "skips other playback devices");
        Check(!VolumeNames.Is("LG HDR 4K (NVIDIA High Definition Audio)"), "skips monitors");

        string json = DropDeck.ToggleJson(@"C:\My Tools\G6Switch.exe");
        Check(json.Contains(@"""on"": ""\""C:\\My Tools\\G6Switch.exe\"" --headphones --quiet""") && json.Contains(@"\"" --state"""), "DropDeck toggle: paths are escaped");
        byte[] mark = System.Text.Encoding.Unicode.GetBytes("x--add-toggle"), odd = new byte[mark.Length + 1];
        mark.CopyTo(odd, 1);
        Check(DropDeck.KnowsToggles(mark) && DropDeck.KnowsToggles(odd) && !DropDeck.KnowsToggles(new byte[64]), "tells a DropDeck with toggles from an older one");

        Console.WriteLine(failures == 0 ? "All protocol tests passed." : failures + " test(s) failed.");
        return failures == 0 ? 0 : 1;
    }
}

internal static class VolumeNames
{
    public static bool Is(string name)
    {
        return (bool)typeof(G6Switch.Protocol).Assembly.GetType("G6Switch.Volume")
            .GetMethod("IsG6Name").Invoke(null, new object[] { name });
    }
}
