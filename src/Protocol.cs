// The Sound BlasterX G6's output commands. They go to the G6's second HID
// interface (MI_04) as 64-byte reports, the same way Sound Blaster Command
// sends them. Captured and documented by soundblaster-x-g6-cli
// (https://github.com/nils-skowasch/soundblaster-x-g6-cli).

using System;

namespace G6Switch
{
    public enum Output
    {
        Unknown = 0,
        Speakers = 2,
        Headphones = 4,
    }

    public static class Protocol
    {
        public const ushort VendorId = 0x041E;
        public const ushort ProductId = 0x3256;
        public const int ControlInterface = 4;
        public const int PayloadLength = 64;

        private const byte Marker = 0x5A;
        private const byte CmdOutput = 0x2C;

        // 5a 2c 05 00 <02 speakers | 04 headphones> 00 00 00 ...
        public static byte[] SetOutputCommand(Output output)
        {
            if (output != Output.Speakers && output != Output.Headphones)
                throw new ArgumentException("Output must be speakers or headphones.");
            return Pad(new byte[] { Marker, CmdOutput, 0x05, 0x00, (byte)output, 0x00, 0x00, 0x00 });
        }

        // 5a 2c 01 01: the G6 answers with the output it is using now.
        public static byte[] QueryOutputCommand()
        {
            return Pad(new byte[] { Marker, CmdOutput, 0x01, 0x01 });
        }

        // The answer is 5a 2c 05 01 <code> ... (with or without a leading
        // report ID byte, depending on how it was read).
        public static Output ParseOutputReport(byte[] report)
        {
            if (report == null) return Output.Unknown;
            for (int start = 0; start <= 1 && start + 4 < report.Length; start++)
            {
                if (report[start] == Marker && report[start + 1] == CmdOutput &&
                    report[start + 3] == 0x01)
                {
                    byte code = report[start + 4];
                    if (code == (byte)Output.Speakers) return Output.Speakers;
                    if (code == (byte)Output.Headphones) return Output.Headphones;
                    return Output.Unknown;
                }
            }
            return Output.Unknown;
        }

        public static Output Other(Output output)
        {
            return output == Output.Headphones ? Output.Speakers : Output.Headphones;
        }

        // Windows wants the report ID (0) in front and the buffer to be the
        // interface's full report length.
        public static byte[] BuildReport(byte[] payload, int reportLength)
        {
            int len = Math.Max(reportLength, payload.Length + 1);
            byte[] buf = new byte[len];
            Array.Copy(payload, 0, buf, 1, Math.Min(payload.Length, len - 1));
            return buf;
        }

        // True for the G6's control interface, e.g.
        // \\?\hid#vid_041e&pid_3256&mi_04#...
        public static bool IsControlPath(string path)
        {
            if (path == null) return false;
            string p = path.ToLowerInvariant();
            return p.Contains("vid_041e&pid_3256") && p.Contains("&mi_04");
        }

        public static bool IsG6Path(string path)
        {
            return path != null && path.ToLowerInvariant().Contains("vid_041e&pid_3256");
        }

        private static byte[] Pad(byte[] head)
        {
            byte[] b = new byte[PayloadLength];
            Array.Copy(head, b, head.Length);
            return b;
        }
    }
}
