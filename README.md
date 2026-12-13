# ClickRelay

ClickRelay is a Windows auto-clicker for keyboards, mice and gamepads. Run several devices at once, with a separate trigger, output, interval and repeat count for each rule. Hold a button to repeat or tap it to toggle.

[Download for Windows x64](https://github.com/AnyJackSan/ClickRelay/releases/download/v0.3.1/ClickRelay-v0.3.1-win-x64.zip) · [简体中文](README.zh-CN.md) · [Still image](docs/en.png)

Extract the ZIP and run `ClickRelay.exe`. **F8** enables or pauses checked rules. **F12** stops all repeats.

![Eight-second demo: a mouse side button repeats left clicks, F triggers five right clicks, and two pads repeat X and Y independently. Simulated inputs, sped up.](docs/demo-en.gif)

## Set up a shortcut

The default rule is `Side 1 → Left`. Press F8, move the pointer over **Test clicks** in the bottom right and hold the Back button. Watch the counter go up.

To try the `F → Right` rule in the demo, click **Add** and select **Keyboard**. Click **Detect** and press F. Set **Output** to **Right click**, **Mode** to **Toggle** and **Count** to 5. Now a single tap of F triggers five right clicks.

Editing pauses all repeats. Press F8 again to enable the checked rules together.

## Same trigger, different players

Say both players press RT. Player one wants X, player two wants Y.

Connect both XInput pads and click **Refresh**. Press a button on each pad to see its number at the bottom of the window.

Set up `RT → X` on Pad 1. Click **Copy to Pad 2** and change the copy’s output to Y. To repeat RB on Pad 1 as well, select the Pad 1 row and click **Add**. Set the trigger to RB and the output to **Same button**.

Press F8 and check the bottom bar. If it says `Pad 1 → Virtual #3`, assign controller 3 to player one in your game. Games that read both controllers may register a press twice. **Block original** filters the trigger on the virtual pad. It can’t hide the physical one.

Two physical pads and two virtual pads fill all four XInput slots. If one disconnects, the other keeps working. Check the numbers after reconnecting, then enable the rules again.

## First time using gamepad output

If [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0) is missing, ClickRelay downloads and verifies the installer from the original project when you enable gamepad output. Check that the Windows prompt names Nefarius Software Solutions e.U. as the publisher before approving the installation. The driver is no longer maintained. Mouse clicks don’t need it, even if a gamepad triggers them.

If a game misses presses, try a 100 ms interval with a 30 ms press. Keep the press shorter than the interval. Set **Count** to 0 for unlimited repeats.

ClickRelay writes your rules to disk when you save or enable them. To keep your rules when upgrading, close ClickRelay and copy `settings.xml` into the new folder. The interface follows your Windows language. The button at the top saves your choice in `language.txt`.

[Build and test](docs/build.md) · [MIT](LICENSE) · [ViGEmClient license](vendor/ViGEmClient-LICENSE.txt)
