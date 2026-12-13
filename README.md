<p align="center"><img src="src/Artwork/ClickMark.png" width="84" alt="ClickRelay icon"></p>
<h1 align="center">ClickRelay</h1>
<p align="center">A portable mouse auto-clicker and gamepad turbo tool for Windows x64.</p>
<p align="center"><a href="https://github.com/AnyJackSan/ClickRelay/releases/latest">Download</a> · <a href="README.zh-CN.md">简体中文</a> · <a href="LICENSE">MIT</a></p>

Hold a side button to repeat left clicks, bind a keyboard key to the mouse, or give two gamepads different turbo buttons. Each rule has its own trigger, timing and repeat count.

![English UI with mouse and two gamepad rules](docs/en.png)

## Quick start

1. Download **ClickRelay-v0.3-win-x64.zip** from [Releases](https://github.com/AnyJackSan/ClickRelay/releases/tag/v0.3). Extract the entire ZIP to a writable folder and run **ClickRelay.exe**.
2. The default rule is **Mouse · Side 1 → Left**. Press **F8**, point at **Test clicks** and hold the back side button. Release it to stop.
3. Choose **Add** for another rule. Set the device, use **Detect** or pick a trigger, then choose the output. **Hold** repeats while pressed. **Toggle** starts on one press and stops on the next.
4. Check the rules you want. **F8** enables or pauses them; **F12** stops all repeats. Editing a rule pauses repetition. Saving or enabling writes `settings.xml` next to the app.

ClickRelay starts paused. Click **中文** or **English** to change languages without restarting. The first launch follows the Windows display language; the override is stored in `language.txt`. To reuse a compatible profile, close the app and copy your `settings.xml` to the new folder.

## Two gamepads

Connect both XInput controllers before enabling. Click **Refresh**, press a button on each and check the input numbers in the bottom bar. Add multiple rules to one pad or use **Copy to Pad 2**. For example:

| Input | Trigger → output | Mode | Interval |
|---|---|---|---|
| Pad 1 | RB → RB | Hold | 80 ms |
| Pad 1 | RT → X | Toggle | 100 ms |
| Pad 2 | RT → Y | Hold | 120 ms |

- **Gamepad button output requires [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases)**. The ZIP includes the x64 client DLL, not the driver. ClickRelay does not install drivers. The upstream driver project is retired. Mouse output does not need the driver.
- Assign the **virtual** gamepad shown for each input in your game. Two sources and two virtual outputs occupy all four XInput slots. The app does not hide the original devices. Games that read every controller may receive duplicate inputs.
- **Block original** filters the trigger on the virtual pad, not the physical pad. Other controls pass through. A disconnected controller stops its own rules. Recheck slot numbers after reconnecting and re-enable.
- **Count** of 0 means unlimited. Press time must be shorter than the interval. For missed presses, try 30 ms at a 100 ms interval.

## Build and test

Use PowerShell on Windows x64 with .NET Framework 4.8. From the repository root, run `.\src\Build.ps1`. It invokes the .NET Framework compiler and verifies the [pinned native client](vendor/THIRD-PARTY.txt) from NuGet. `.\src\Build.ps1 -Offline` skips client restoration. `.\Package.ps1` builds the portable ZIP and SHA-256 checksum from a fixed file list.

The executable is in `artifacts\bin`. For diagnostics, use a clean test directory. Each option writes its report to the specified file or beside the preview image.

| Arguments | Check |
|---|---|
| `--self-test result.txt` | Timing, release, toggling and routing |
| `--ui-check preview.png` | Both languages and rule editing, without enabling global input hooks |
| `--gamepad-test pads.txt` | Four temporary virtual controllers; requires ViGEmBus and four free XInput slots |

## License

[MIT](LICENSE). The bundled [ViGEmClient](vendor/ViGEmClient-LICENSE.txt) has its own MIT license.
