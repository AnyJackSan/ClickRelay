# 更新日志 / Changelog

## v0.3.6 · 2026-12-20

[下载 Windows x64 版 / Download for Windows x64](https://github.com/AnyJackSan/ClickRelay/releases/download/v0.3.6/ClickRelay-v0.3.6-win-x64.zip) · [v0.3.5 → v0.3.6](https://github.com/AnyJackSan/ClickRelay/compare/v0.3.5...v0.3.6)

### 中文

修复了两只 USB 手柄都能用，按 **F8** 却提示「Xbox Synthetic Gamepad Bus 启动异常，已取消合并」的问题。

- 总线报 **Code 10（0xC0000182）** 时，ClickRelay 会继续检查有线手柄。只有实体手柄正常、隐藏生效、虚拟输出数量正确时，才会显示「已合并」。
- 此更新不修改 Windows 驱动。设备管理器仍可能显示 [Code 10](https://github.com/nefarius/HidHide/issues/223)。

升级时请先退出 ClickRelay，完整解压新版，别漏掉 `ClickRelay.PadGuard.exe`。原有的 `settings.xml` 可以继续用。

### English

Fixed a case where **F8** cancelled merging because the Xbox Synthetic Gamepad Bus failed to start, even though both USB controllers worked.

- For **Code 10 with status 0xC0000182**, ClickRelay now checks the wired controllers before deciding whether to proceed. **Merged** still requires working physical controllers, successful hiding and the expected number of virtual outputs.
- This update does not modify Windows drivers. Device Manager may still show [Code 10](https://github.com/nefarius/HidHide/issues/223).

Quit ClickRelay and extract the full ZIP, including `ClickRelay.PadGuard.exe`. Keep your existing `settings.xml`.

## v0.3.5 · 2026-12-14

[下载 Windows x64 版 / Download for Windows x64](https://github.com/AnyJackSan/ClickRelay/releases/download/v0.3.5/ClickRelay-v0.3.5-win-x64.zip) · [v0.3.3 → v0.3.5](https://github.com/AnyJackSan/ClickRelay/compare/v0.3.3...v0.3.5)

### 中文

- **合并手柄。** 如果按下连发键时游戏多出一名玩家，先退出游戏，打开「合并手柄」，按 **F8**，看到「已合并」再进游戏。摇杆和连发按键会从同一只虚拟手柄输出，不用改 Steam 键位。
- 支持一到两只 USB 有线 Xbox 手柄。第二只没设规则时，按键和摇杆照常转发。**F8** 暂停连发，**F12** 结束合并、恢复实体手柄。
- 修正了虚拟手柄编号识别错误。实体摇杆轻微偏移时，不再误报「虚拟手柄未能归中」。

合并默认关闭，需另装 [HidHide](https://github.com/nefarius/HidHide/releases/tag/v1.5.230.0)。请完整解压，保留 `ClickRelay.PadGuard.exe`。使用 Xbox Synthetic Gamepad Bus 18.14.58.767 的用户，安装前请看 [Code 10 兼容性报告](https://github.com/nefarius/HidHide/issues/223)。

### English

- **Merge pads.** If pressing the repeat button adds another player, close the game, turn on **Merge pads** and press **F8**. Wait for **Merged** before launching the game. Stick input and repeats now share one virtual controller per player. No Steam binding changes are needed.
- Connect one or two wired USB Xbox controllers. A second pad without rules passes through unchanged. **F8** pauses repeats. **F12** ends the session and restores the physical pads.
- Fixed virtual slot detection. A slightly off-center physical stick could previously cause a false neutral-position error.

Merging is off by default and requires a separate [HidHide installation](https://github.com/nefarius/HidHide/releases/tag/v1.5.230.0). Extract the full ZIP, including `ClickRelay.PadGuard.exe`. If you use Xbox Synthetic Gamepad Bus 18.14.58.767, read the [Code 10 compatibility report](https://github.com/nefarius/HidHide/issues/223) before installing.

## v0.3.3 · 2026-12-13

[下载 Windows x64 版 / Download for Windows x64](https://github.com/AnyJackSan/ClickRelay/releases/download/v0.3.3/ClickRelay-v0.3.3-win-x64.zip) · [v0.3.2 → v0.3.3](https://github.com/AnyJackSan/ClickRelay/compare/v0.3.2...v0.3.3)

### 中文

- **批量删除规则。** 点一下规则列表，按 **Ctrl+A** 全选，再点「删除 N 条规则」。只想删几条，先点第一条，再按住 **Ctrl** 点选其他行。
- 删除按钮显示的是高亮行数。左侧的勾选框只决定按 F8 时启用哪些规则，全选不会改变勾选状态。
- 编辑间隔、按下时长或次数时，**Ctrl+A** 只选中当前输入框里的数字。

### English

- **Delete multiple rules at once.** Click the rule list, press **Ctrl+A**, then click **Delete N rules**. To delete just a few, click the first row and **Ctrl-click** the others.
- The delete button counts highlighted rows. Checkboxes control which rules run when you press F8. Selecting all rows leaves the checkboxes unchanged.
- In the interval, press time and count fields, **Ctrl+A** selects only the number you’re editing.

## v0.3.2 · 2026-12-13

[下载 Windows x64 版 / Download for Windows x64](https://github.com/AnyJackSan/ClickRelay/releases/download/v0.3.2/ClickRelay-v0.3.2-win-x64.zip) · [v0.3.1 → v0.3.2](https://github.com/AnyJackSan/ClickRelay/compare/v0.3.1...v0.3.2)

### 中文

- **切换规则更快了。** 键鼠和手柄各自保留按键列表。切换时只更新选中的键，新增规则也不用重画整个列表。
- **修复规则显示空白。** 鼠标移过列表时，有时一行只剩设备名，按键映射、模式、间隔或状态会消失。原因是第一列刷新时擦掉了旁边几列，保存的规则没有丢失。
- **默认使用「键盘 / 鼠标」。** 打开窗口或点「新增」后，点「识别」就能按键盘键或鼠标侧键。只保存过手柄规则时，右侧先显示键鼠草稿，原来的手柄规则和勾选状态不变。
- **可以把按键映射到键盘。** 例如，`Q → E` 选「映射」时，按下 Q 就按下 E，松开 Q 也会松开 E。要连发可以选「按住」或「切换」。鼠标侧键和手柄也能触发键盘按键。只输出键盘或鼠标时不需要虚拟手柄驱动。

**升级前**请保存规则、退出旧版，备份 `settings.xml` 和 `language.txt`（如有）。新版可以读取 v0.3.1 的配置。保存含键盘输出或「映射」模式的规则后，v0.3.1 无法读取这份新配置。

### English

- **Faster rule switching.** ClickRelay keeps separate key lists for desktop devices and gamepads. Switching rules now changes the selection instead of rebuilding both menus. Adding a rule appends just one row.
- **Fixed blank cells.** Moving the pointer over a row could leave only the device name visible. Repainting the first column had erased neighboring cells on screen. The saved rules were intact.
- **Keyboard / Mouse is the default** at startup and when you add a rule. Click **Detect** and press a key or a mouse side button. If you only have gamepad rules, the editor opens with a draft and leaves your rules and checkboxes unchanged.
- **Keyboard output and one-to-one remapping.** With `Q → E` in **Map** mode, E stays down until you release Q. Choose **Hold** or **Toggle** for repeats. Mouse buttons and gamepads can also trigger keystrokes. Keyboard and mouse outputs need no virtual gamepad driver.

**Before upgrading**, save your rules, exit ClickRelay and back up `settings.xml` and `language.txt` if present. This version reads v0.3.1 settings. Once you save rules with keyboard outputs or **Map** mode, v0.3.1 can no longer open that file.

### 切换耗时 / Rule switching

同一台电脑、同一组四条规则，每项切换 12 次，取中位数。下表对比的是修复前后的本机构建，并非两次公开发布的版本。

Median of 12 switches per case on the same PC, using four rules. These are local builds before and after the fix, not two public releases.

| 场景 / Scenario | 修复前 / Before | 修复后 / After |
| --- | ---: | ---: |
| 键盘 ↔ 鼠标 / Keyboard ↔ mouse | 292 ms | 7 ms |
| 手柄 1 ↔ 手柄 2 / Pad 1 ↔ Pad 2 | 208 ms | 14 ms |
| 手柄 ↔ 键鼠 / Gamepad ↔ keyboard or mouse | 240 ms | 25 ms |

另测了 300 次切换。局部重绘测试中，8 个被检查的单元格从 7 个空白降到 0 个。

A separate run covered 300 switches. In the partial repaint test, blank cells dropped from 7 of 8 to 0 of 8.

[测试方法 / Test instructions](docs/build.md)
