# MicBlaster

**English** · [Français](README.fr.md)

*by Ptijoy*

Distorts your microphone sound on purpose. Two versions:

- `MicBlaster.cs`: Windows app, with monitoring and an "EXTRÊME" (extreme) mode (bass and broken sound).
- `micblaster.html`: web page to open in a browser.

The interface is in French.

## Sending the sound to Discord or a game

The app does not create a microphone. You need a virtual audio device: **Voicemeeter** or **VB-CABLE**
(free, from VB-Audio: https://vb-audio.com). Restart the PC after installing.

### With Voicemeeter

1. Open Voicemeeter and leave it open.
2. In MicBlaster: "Micro" (microphone) = your real microphone, "Sortie" (output) = **Voicemeeter Input**.
3. In Voicemeeter, on the "Virtual Input" strip, enable **B** (or **B1**).
4. In Discord or the game: microphone = **Voicemeeter Output** (or **Voicemeeter Out B1**).

### With VB-CABLE

1. In MicBlaster: "Sortie" (output) = **CABLE Input**.
2. In Discord or the game: microphone = **CABLE Output**.

In Discord, turn off noise suppression and automatic gain control, otherwise the effect is weakened.

Watch the volume, especially with headphones.

## Building the Windows version

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /codepage:65001 /target:winexe /optimize /out:MicBlaster.exe MicBlaster.cs
```

## Download

Go to [Releases](https://github.com/Ptijoy/MicBlaster/releases) and get `MicBlaster.exe` (no installation) or `MicBlaster.msi` (installer).

## Not signed: the warning is expected

This project's `.exe` and `.msi` files are **not signed** (a signing certificate costs money).
Windows SmartScreen may show "Windows protected your PC", and some antivirus programs
may flag an unsigned, rarely downloaded program (false positive).

- SmartScreen: **More info → Run anyway**.
- Only download from this repository's [Releases](https://github.com/Ptijoy/MicBlaster/releases) page.
- To check a file, compare its hash: `Get-FileHash ./MicBlaster.exe -Algorithm SHA256`
- If in doubt, do not disable your antivirus: build it yourself from the source code.
