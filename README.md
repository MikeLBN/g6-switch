# G6 Switch

A tray icon that switches a Creative Sound BlasterX G6 between its **speakers**
(line out) and **headphones** outputs, without Sound Blaster Command.

## Use

Run `G6Switch.exe`. No install is needed. An icon appears in the tray:

- **Left-click** the icon to switch to the other output.
- **Scroll** over the icon to change the G6's volume (2% per notch). Hovering
  shows the output and the volume.
- **Right-click** for a menu: Speakers, Headphones, Start with Windows, Exit.

The icon shows the output the G6 is using now (a speaker or headphones), and
follows changes made elsewhere. It's crossed out when the G6 isn't connected.

From a shortcut, a hotkey tool or Task Scheduler, these switch the output
without starting the tray icon:

```
G6Switch.exe --speakers
G6Switch.exe --headphones
G6Switch.exe --toggle
```

Tip: make a desktop shortcut to `G6Switch.exe --toggle` and give it a
"Shortcut key" in its Properties for a global hotkey.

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
