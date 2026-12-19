<div align="center">

# EVA Control

**The missing control program for the Wraith EVA wireless headset.**
Equalizer, microphone processing with AI noise suppression, button remapping, battery, virtual 7.1 and more,
in one small Windows app.

**English** · [Türkçe](README.tr.md)

![EVA Control: status page](docs/screenshots/en-home.png)

</div>

> **Unofficial.** EVA Control is a community project. It is not made, endorsed or supported by Wraith.
> "Wraith" and "EVA" are used only to say which headset it works with.

## Why

The Wraith EVA has no official software. EVA Control fills that gap without touching the headset itself:
**no command is ever sent to the headset or its dongle**. Everything happens on the Windows side, so it can't
break your headset, and uninstalling puts Windows back exactly as it was.

## Features

| | |
|---|---|
| **Status** | Connection mode (2.4G / Bluetooth / USB-C) shown in the headset's LED colour, battery with history and time left (battery is reported over Bluetooth), automatic switching of the Windows sound device when you change mode. |
| **Equalizer** | 10-band EQ you drag on a live curve, bass / mid / treble, left-right balance, level. Built-in profiles (Game, Music, Music energetic, FPS footsteps, Movie, Bass, Voice, Flat) plus unlimited profiles of your own, import / export, "restore default" everywhere. Automatic protection against distortion. |
| **Microphone** | Volume boost, hum cut, body, clarity (studio-style), brightness, background-noise gate, **AI noise suppression (RNNoise)**, clear presets, record-and-listen test, live level meter. Works in **Discord** and every other app, including Discord's voice mode. |
| **Crackle protection** | A zero-latency limiter on both the headphones and the mic: boosts never distort. |
| **Mute** | One click (or a headset button) mutes the mic in every app; optional Discord mute-icon sync. Also shows when the mic was muted **on the headset** itself. |
| **Buttons** | Give every headset button a new job or switch it off: single, double, triple press and hold (see below). |
| **Smart features** | Volume limit (hearing protection), game / chat balance, per-game EQ profiles, virtual 7.1 surround (Windows Sonic / Dolby Atmos) with a surround test sound. |
| **App** | Turkish and English, tray icon with battery and mute status, start with Windows, dark modern window. Uses about 80 MB with the window open and about 6 MB in the tray. |

<table>
<tr>
<td><img src="docs/screenshots/en-eq.png" alt="Equalizer"></td>
<td><img src="docs/screenshots/en-mic.png" alt="Microphone"></td>
</tr>
<tr>
<td><img src="docs/screenshots/en-features.png" alt="Smart features"></td>
<td><img src="docs/screenshots/en-buttons.png" alt="Buttons"></td>
</tr>
</table>

## Download and install

Get the latest files from the [**Releases**](../../releases) page:

| File | For |
|---|---|
| `EVAControl-x.y.z-Setup.exe` | **Most people.** Installs the app and the sound module, adds it to the Start menu, uninstalls cleanly from Windows Settings → Apps. |
| `EVAControl-x.y.z-Portable-win-x64.zip` | Unzip and run, no installation. Install the sound module from Settings inside the app when you want EQ / mic processing. |
| `SHA256SUMS.txt` | Checksums to verify the downloads. |

**Requirements:** Windows 10 (1809 or newer) or Windows 11, 64-bit. Microsoft Edge WebView2 (already part of
Windows 11 and up-to-date Windows 10). Nothing else: .NET is included.

**"Windows protected your PC"?** The program isn't code-signed (signing certificates are expensive for a free
project), so SmartScreen may warn the first time. Click **More info → Run anyway**. You can check the file
against `SHA256SUMS.txt`, or build it yourself from this source.

During setup Windows asks for administrator permission once: it's needed to add the sound module to Windows'
audio engine. The sound briefly stops while the audio service restarts.

## How it works (and why it's safe)

* **Sound module.** EQ, microphone processing, noise suppression and the limiter run in a small audio
  processing module (`EvaApo.dll`) that Windows loads into its own audio engine, only for the EVA's devices.
  That's why it also works in Discord's voice mode and adds **no delay** (the optional AI noise suppression
  adds 10 ms to the microphone only).
* **Backups.** Before changing any Windows audio setting, setup backs up the original value. Uninstall
  (or `eva-engine-setup.ps1 -Action uninstall`) restores every one of them.
* **Read-only towards the headset.** Buttons are read from the headset's standard media-key channel; nothing is
  written to it. The headset's vendor channel is never used.
* **Private.** No account, no telemetry, no ads. EVA Control makes no internet connections of its own (the window uses Windows' built-in WebView2, which Microsoft keeps up to date). Your settings stay in
  `%APPDATA%\EVAControl`, the sound module's in `C:\ProgramData\EVAControl`. The live mic meter and the
  record-and-listen test never store or send your voice.

## Buttons: what can be changed

The EVA has a 5-way control: a center button and up / down / left / right.

| Button | Single | Double | Triple | Hold |
|---|:-:|:-:|:-:|:-:|
| Center | ✅ | ✅ (slow) | ✅ (slow) | – |
| Up / Down | ✅ | ✅ | ✅ | ✅ |
| Left / Right | ✅ | ✅ | ✅ | – |

Available jobs: its normal job, nothing, play / pause, next, previous, volume ± , mute mic (Discord too),
mute headphones, EQ on / off, next EQ profile, open EVA Control.

Some gestures are handled **inside the headset** and never reach the PC, so no program can change them:
fast double press of the center button (the headset's own mic mute), 3× voice assistant, 5× Bluetooth
disconnect, holding the center button (language / power), holding left / right for 2 s (game-music mode /
2.4G-Bluetooth). For the same reason, double and triple presses on the center button are *slow* presses
(half a second apart). Button remapping works over 2.4G and USB-C; in Bluetooth mode buttons reach Windows another way.

## Connections

| | 2.4G dongle | USB-C cable | Bluetooth |
|---|:-:|:-:|:-:|
| Auto sound-device switching | ✅ | ✅ | ✅ |
| EQ, per-game EQ, mic processing, limiter, AI noise suppression | ✅ | ✅ | not yet |
| Button remapping | ✅ | ✅ | – |
| Battery level | last known | last known | ✅ live |
| Mute, game / chat balance, virtual 7.1 | ✅ | ✅ | ✅ |

## Troubleshooting

* **EQ / mic settings have no effect:** open *Settings*. If "Sound module" isn't *Installed*, press **Install** or
  **Repair** (for example the first time you use the USB-C cable). Details are logged to
  `C:\ProgramData\EVAControl\setup.log`.
* **Equalizer APO is installed:** the sound module refuses to install on top of it. Uninstall Equalizer APO,
  restart, then press Install.
* **In Discord:** set Noise Suppression to *None* and switch off Automatic Gain Control; EVA Control already does both.
* **Virtual 7.1 sounds the same:** surround only changes sound that *is* surround. Pick 7.1 / surround in the
  game's audio settings, and try *Walk a test sound around me*. Music and Discord are stereo and stay unchanged.

## Build it yourself

EVA Control is a Windows program: its core (the audio processing module, device switching, button handling,
Windows Sonic) is built on Windows-only parts of the operating system, so **there is no Linux or macOS
version**. The full source is here, and anyone can build it on Windows:

1. Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), the
   [Visual Studio 2022 Build Tools](https://visualstudio.microsoft.com/downloads/) with *Desktop development
   with C++* (includes a Windows SDK) and, for the setup EXE, [Inno Setup 6](https://jrsoftware.org/isinfo.php).
2. In PowerShell, in this folder:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1            # or add -SkipInstaller
   ```
3. Results are in `dist\`. Building installs or changes nothing on your PC. The sound module's 41 offline tests run
   as part of the build without touching any audio device.

```
app/         the program (C#, .NET 8, Windows Forms + WebView2)
ui/          the window (HTML / CSS / JS); open ui/index.html in a browser for a demo
engine/      the sound module (C++ audio processing object), its offline tests, RNNoise
installer/   sound-module setup script (install / uninstall / repair) and the Inno Setup script
tools/       icon and headset-image generators, source image
docs/        screenshots
```

## License

[MIT](LICENSE) © EVA Control contributors. Third-party components (RNNoise, WebView2 SDK, .NET, Geist font) are
listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
