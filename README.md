# ClickRelay

ClickRelay remaps keys and repeats inputs on Windows. Use a keyboard, mouse and gamepads together. Each rule has its own trigger, output, interval and repeat count.

[Download for Windows x64](https://github.com/AnyJackSan/ClickRelay/releases/download/v0.3.3/ClickRelay-v0.3.3-win-x64.zip) · [Changelog](CHANGELOG.md) · [Keyboard mapping screenshot](docs/en.png) · [简体中文](README.zh-CN.md)

Extract the Windows x64 ZIP and run `ClickRelay.exe`. **F8** enables or pauses checked rules. **F12** stops all rules.

![Eight-second demo: a mouse side button repeats left clicks, F triggers five right clicks, and two pads repeat X and Y independently. Simulated inputs, sped up.](docs/demo-en.gif)

## Remap Q to E

Keyboard output requires v0.3.2 or later. The editor opens on **Keyboard / Mouse**. New rules use it too. Click **Detect** and press Q. You can also press a mouse side button. Click the **Keyboard** button next to **Output** and press E. Choose **Map**, turn on **Block original** and press F8. Pressing Q now holds E until you release Q.

For repeats, choose **Hold** or **Toggle** instead. Set both keys to F and choose **Hold** to repeat F itself. A mouse side button or gamepad trigger can also send a key such as Space. Choose one key per output. F8 and F12 are reserved.

Try the rule while the settings window is active. **Test input** shows the output key and press count. Switch to another app to send the key there. Each gamepad has its own rules, but keyboard outputs share one keyboard.

## Repeat mouse clicks

The default rule is `Side 1 → Left`. Press F8, move the pointer over **Test input** in the bottom right and hold the Back button. Watch the counter go up.

To try the `F → Right` rule in the demo, click **Add**, click **Detect** and press F. Set **Output** to **Right click**, **Mode** to **Toggle** and **Count** to 5. Now a single tap of F triggers five right clicks.

Editing pauses all repeats. Press F8 again to enable the checked rules together.

To clear the list, click a rule, press **Ctrl+A**, then click the trash button. To delete just a few rules, click the first row and **Ctrl-click** the others. The button shows how many rules will be deleted. Only highlighted rows are deleted. Checkboxes control which rules run.

## Same trigger, different players

Say both players press RT. Player one wants X, player two wants Y.

If you only have gamepad rules, the editor opens with a keyboard and mouse draft. The draft joins the list only when you edit it. Your gamepad rules stay as saved.

Connect both XInput pads and click **Refresh**. Press a button on each pad to see its number at the bottom of the window.

Set up `RT → X` on Pad 1. Click **Copy to Pad 2** and change the copy’s output to Y. To repeat RB on Pad 1 as well, click **Add** and choose **Pad 1**. Set the trigger to RB and the output to **Pad · Same**.

Press F8 and check the bottom bar. If it says `Pad 1 → Virtual #3`, assign controller 3 to player one in your game. Games that read both controllers may register a press twice. **Block original** filters the trigger on the virtual pad. It can’t hide the physical one.

Two physical pads and two virtual pads fill all four XInput slots. If one disconnects, the other keeps working. Check the numbers after reconnecting, then enable the rules again.

## First time using gamepad output

If [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0) is missing, ClickRelay downloads and verifies the installer from the original project when you enable gamepad output. Check that the Windows prompt names Nefarius Software Solutions e.U. as the publisher before approving the installation. The driver is no longer maintained. Keyboard and mouse outputs don’t need the driver, even if a gamepad triggers them.

If a game misses presses, try a 100 ms interval with a 30 ms press. Keep the press shorter than the interval. Set **Count** to 0 for unlimited repeats.

ClickRelay writes your rules to disk when you save or enable them. To keep your rules when upgrading, close ClickRelay and copy `settings.xml` into the new folder. Keep the original file: older builds cannot read profiles saved with keyboard outputs or Map rules. The interface follows your Windows language. The button at the top saves your choice in `language.txt`.

[Build and test](docs/build.md) · [MIT](LICENSE) · [ViGEmClient license](vendor/ViGEmClient-LICENSE.txt)
