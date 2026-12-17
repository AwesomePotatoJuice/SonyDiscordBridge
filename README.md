# Sony XM5 for Discord

[Русский](README.ru.md)

A Windows tray utility that maps the Sony WH-1000XM5 touch gestures to Discord without switching the headset to Hands-Free mode.

| Gesture | Action |
| --- | --- |
| Swipe back | Discord **Toggle Mute** (F23) |
| Swipe forward | Discord **Toggle Deafen** (F24) |
| Double-tap | Play/pause in the active Windows media player |

**Record toggle shortcut** lets you choose a global hotkey, for example `Ctrl+Shift+F9`, to enable or disable the bridge. It works while the window is in the tray. The shortcut stays set after a restart.

## Install

1. Download the Windows x64 ZIP from [Releases](https://github.com/AwesomePotatoJuice/SonyDiscordBridge/releases), extract it, and open the MSI. The installer is unsigned. It installs for the current user and adds a Start menu shortcut and a per-user Startup shortcut. At sign-in it starts in the tray. Use **Task Manager → Startup apps → Sony XM5 for Discord** to enable or disable startup. Windows 11 x64 is the tested platform. A separate .NET installation isn't needed.
2. In Discord Desktop, open **User Settings → Keybinds** and assign **Toggle Mute** to F23 and **Toggle Deafen** to F24. To record those keys, click **Send F23 in 5 sec** or **Send F24 in 5 sec** in the utility, switch to Discord, and start **Record Keybind** before the countdown ends.
3. Click **Enable gestures**. Click the tray icon to open the window again. Use **Disable gestures** to return Next/Previous to the media player, or **Exit** to stop the utility.

## Build from source

Requires Windows x64, the [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0), and NuGet access for the first build. WiX is restored as a project dependency; no global WiX installation is needed.

```powershell
git clone https://github.com/AwesomePotatoJuice/SonyDiscordBridge.git
cd SonyDiscordBridge
.\build.cmd
```

The script runs `dotnet msbuild build.proj -t:Package -m:1`. It publishes a self-contained EXE, runs a desktop smoke test, and packages an MSI, Russian usage notes, and checksums. Find the EXE in `artifacts/payload/` and the release ZIP in `artifacts/`. For a normal development build, use `dotnet build SonyDiscord.slnx`.

## How it works

C#, .NET 10, and Windows Forms. The utility receives media commands through Windows System Media Transport Controls. Next and Previous send Windows key events; Play/Pause is passed to the media player. It doesn't use your Discord account or the microphone. No AutoHotkey or driver is required.

This is an independent utility, not affiliated with Sony or Discord. See [LICENSE](LICENSE).
