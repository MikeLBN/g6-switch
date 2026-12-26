# G6 Switch

A tray icon that switches a Creative Sound BlasterX G6 between its **speakers**
(line out) and **headphones** outputs, without Sound Blaster Command.

## Use

Run `G6Switch.exe`. No install is needed. An icon appears in the tray:

- **Left-click** the icon to switch to the other output.
- **Scroll** over the icon to change the G6's volume (2% per notch). Hovering
  shows the output and the volume.
- **Right-click** for a menu: Speakers, Headphones, Start with Windows, Add to
  DropDeck, Exit.

The icon shows the output the G6 is using now (a speaker or headphones), and
follows changes made elsewhere. It's crossed out when the G6 isn't connected.

From a shortcut, a hotkey tool or Task Scheduler, these switch the output
without starting the tray icon:

```
G6Switch.exe --speakers
G6Switch.exe --headphones
G6Switch.exe --toggle
G6Switch.exe --state
```

`--state` switches nothing: its exit code is 0 for headphones, 1 for speakers
and 2 when the G6 isn't connected. Add `--quiet` to the others to get no message
box when something goes wrong, only exit code 1.

Tip: make a desktop shortcut to `G6Switch.exe --toggle` and give it a
"Shortcut key" in its Properties for a global hotkey.

## DropDeck

**Add to DropDeck** in the menu puts a quick toggle for the G6 in
[DropDeck](https://github.com/MikeLBN/dropdeck)'s island: lit is headphones. It
follows the G6 when you switch it here. DropDeck has to be running. After moving
`G6Switch.exe` to another folder, choose it again.

## Notes

- It sends the same USB commands Sound Blaster Command sends. It doesn't
  change EQ, volume or any other setting. The G6 keeps its own volume for
  each output.
- Sound Blaster Command can stay installed; you don't need it running.

## Build

`build.bat` compiles `out\G6Switch.exe` with the C# compiler that comes with
Windows (.NET Framework 4.8). GitHub Actions builds, tests and publishes a
release for every push to `main`.

## Credits

The G6's USB commands were captured and documented by
[soundblaster-x-g6-cli](https://github.com/nils-skowasch/soundblaster-x-g6-cli)
by Nils Skowasch.

## Disclaimer

**Made by Claude, Anthropic's AI model, directed by MikeLBN.** MikeLBN decided what it should do and steered the changes; Claude wrote the code.

It is provided "as is", without warranty of any kind, express or implied, including but not limited to the warranties of merchantability, fitness for a particular purpose and noninfringement. In no event shall MikeLBN, or anyone else involved in making it, be liable for any claim, damages, loss of data or other liability arising from the software or from using it. You use it at your own risk, so keep backups of anything that matters.

It is not an official product of Anthropic or of any company whose products it works with. Names and trademarks belong to their owners.

## Dependencies

- .NET Framework 4.8 (part of Windows). No other libraries
- [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons) by Microsoft, MIT ([license](licenses/fluent-ui-system-icons.txt)): the speaker and headphones in the tray
- [soundblaster-x-g6-cli](https://github.com/nils-skowasch/soundblaster-x-g6-cli) by Nils Skowasch: the USB commands come from it
