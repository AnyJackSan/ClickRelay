// SPDX-License-Identifier: MIT
using System;
using System.Globalization;
using System.IO;

namespace ClickRelay {
    // Language is independent of the rule profile; switching never saves draft rules.
    internal static class L {
        internal static volatile bool Chinese;
        static readonly string Preference=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"language.txt");

        internal static bool Resolve(string code, CultureInfo system) {
            return code=="zh-CN" || (code!="en" && system.TwoLetterISOLanguageName=="zh");
        }
        internal static void Initialize() {
            string code="";
            try { if(File.Exists(Preference))code=File.ReadAllText(Preference).Trim(); }
            catch(IOException) {}
            catch(UnauthorizedAccessException) {}
            Chinese=Resolve(code,CultureInfo.CurrentUICulture);
        }
        internal static void Persist() {
            File.WriteAllText(Preference,Chinese?"zh-CN":"en");
        }

        internal static string LoadError { get { return Chinese ? "读取配置失败，原文件已保留：" : "Could not load settings. The original file was preserved: "; } }
        internal static string Open { get { return Chinese ? "显示设置" : "Open ClickRelay"; } }
        internal static string StopAll { get { return Chinese ? "停止全部" : "Stop all"; } }
        internal static string Exit { get { return Chinese ? "退出" : "Exit"; } }
        internal static string Enable { get { return Chinese ? "启用" : "Enable"; } }
        internal static string EnableTip { get { return Chinese ? "启用或暂停勾选的规则 (F8)" : "Enable or pause checked rules (F8)"; } }
        internal static string Stop { get { return Chinese ? "停止" : "Stop"; } }
        internal static string StopTip { get { return Chinese ? "停止所有规则 (F12)" : "Stop all rules (F12)"; } }
        internal static string Pin { get { return Chinese ? "置顶" : "Pin"; } }
        internal static string PinTip { get { return Chinese ? "窗口置顶" : "Always on top"; } }
        internal static string Save { get { return Chinese ? "保存" : "Save"; } }
        internal static string SaveTip { get { return Chinese ? "保存全部规则" : "Save all rules"; } }
        internal static string GamepadHelp { get { return Chinese ? "手柄帮助" : "Gamepad help"; } }
        internal static string Rules { get { return Chinese ? "按键规则" : "Rules"; } }
        internal static string Add { get { return Chinese ? "新增" : "Add"; } }
        internal static string CopyDefault { get { return Chinese ? "复制到手柄 2" : "Copy to Pad 2"; } }
        internal static string Delete { get { return Chinese ? "删除高亮的规则（Ctrl+A 全选）" : "Delete highlighted rules (Ctrl+A selects all)"; } }
        internal static string DeleteMany(int n) { return Chinese ? "删除 "+n+" 条规则" : "Delete "+n+" rules"; }
        internal static string SelectAll { get { return Chinese ? "勾选 / 取消勾选全部规则" : "Check / uncheck all rules"; } }
        internal static string Editor { get { return Chinese ? "规则设置" : "Edit rule"; } }
        internal static string Device { get { return Chinese ? "设备" : "Device"; } }
        internal static string InputDevice { get { return Chinese ? "输入设备" : "Input device"; } }
        internal static string Trigger { get { return Chinese ? "触发键" : "Trigger"; } }
        internal static string Detect { get { return Chinese ? "识别" : "Detect"; } }
        internal static string DetectTip { get { return Chinese ? "按下要识别的按键，Esc 取消" : "Press the trigger to detect it. Esc cancels."; } }
        internal static string Output { get { return Chinese ? "输出键" : "Output"; } }
        internal static string OutputTip { get { return Chinese ? "按一下要输出的键盘按键，Esc 取消" : "Press a keyboard key to use as output. Esc cancels."; } }
        internal static string OutputPrompt { get { return Chinese ? "按下输出键 · Esc 取消" : "Press output key · Esc cancels"; } }
        internal static string KeyPrefix { get { return Chinese ? "键盘 · " : "Key · "; } }
        internal static string Map { get { return Chinese ? "映射" : "Map"; } }
        internal static string Mapped { get { return Chinese ? "按下" : "Down"; } }
        internal static string MapTip { get { return Chinese ? "按下时按住输出键，松手时释放，不连发" : "Hold the output until the trigger is released. No repeat."; } }
        internal static string InvalidMode { get { return Chinese ? "映射和切换不能同时启用。" : "Map and Toggle cannot both be enabled."; } }
        internal static string Mode { get { return Chinese ? "模式" : "Mode"; } }
        internal static string Hold { get { return Chinese ? "按住" : "Hold"; } }
        internal static string Toggle { get { return Chinese ? "切换" : "Toggle"; } }
        internal static string HoldTip { get { return Chinese ? "按住连发，松开停止" : "Hold to repeat, release to stop"; } }
        internal static string ToggleTip { get { return Chinese ? "按一次开始，再按一次停止" : "Press once to start and again to stop"; } }
        internal static string IntervalMs { get { return Chinese ? "间隔 (ms)" : "Interval (ms)"; } }
        internal static string PressMs { get { return Chinese ? "按下 (ms)" : "Press (ms)"; } }
        internal static string Count { get { return Chinese ? "次数" : "Count"; } }
        internal static string CountTip { get { return Chinese ? "设为 0 不限次数" : "Set to 0 for no limit"; } }
        internal static string PressTip { get { return Chinese ? "按下时长小于间隔" : "Press time must be shorter than the interval"; } }
        internal static string Block { get { return Chinese ? "屏蔽原键" : "Block original"; } }
        internal static string Refresh { get { return Chinese ? "刷新设备" : "Refresh"; } }
        internal static string RefreshTip { get { return Chinese ? "刷新手柄列表" : "Refresh gamepads"; } }
        internal static string TestTip { get { return Chinese ? "在这里试点鼠标。窗口在前台时，键盘输出也显示在这里。" : "Test clicks here. Keyboard output appears here while this window is active."; } }
        internal static string Unavailable { get { return Chinese ? "虚拟输出，不可用" : "Virtual output, unavailable"; } }
        internal static string Connected { get { return Chinese ? "已连接" : "Connected"; } }
        internal static string Offline { get { return Chinese ? "未连接" : "Offline"; } }
        internal static string Pad { get { return Chinese ? "手柄 " : "Pad "; } }
        internal static string Mouse { get { return Chinese ? "鼠标" : "Mouse"; } }
        internal static string DesktopDevice { get { return Chinese ? "键盘 / 鼠标" : "Keyboard / Mouse"; } }
        internal static string NewRule { get { return Chinese ? "新规则" : "New rule"; } }
        internal static string Keyboard { get { return Chinese ? "键盘" : "Keyboard"; } }
        internal static string SameButton { get { return Chinese ? "手柄 · 同一按键" : "Pad · Same"; } }
        internal static string PadPrefix { get { return Chinese ? "手柄 · " : "Pad · "; } }
        internal static string BlockPadTip { get { return Chinese ? "不把触发键转发到虚拟手柄" : "Do not forward the original trigger to the virtual gamepad"; } }
        internal static string BlockInputTip { get { return Chinese ? "屏蔽触发键原有操作" : "Block the trigger's normal action"; } }
        internal static string Side1Back { get { return Chinese ? "侧键 1 · 后退" : "Side 1 · Back"; } }
        internal static string Side2Forward { get { return Chinese ? "侧键 2 · 前进" : "Side 2 · Forward"; } }
        internal static string MouseMiddle { get { return Chinese ? "鼠标中键" : "Middle click"; } }
        internal static string MouseRight { get { return Chinese ? "鼠标右键" : "Right click"; } }
        internal static string Space { get { return Chinese ? "空格" : "Space"; } }
        internal static string MouseLeft { get { return Chinese ? "鼠标左键" : "Left click"; } }
        internal static string Side1 { get { return Chinese ? "侧键 1" : "Side 1"; } }
        internal static string Side2 { get { return Chinese ? "侧键 2" : "Side 2"; } }
        internal static string Idle { get { return Chinese ? "待启用" : "Idle"; } }
        internal static string Unchecked { get { return Chinese ? "未勾选" : "Unchecked"; } }
        internal static string PerSecond { get { return Chinese ? " 次 / 秒" : " / sec"; } }
        internal static string CopyTo { get { return Chinese ? "复制到手柄 " : "Copy to Pad "; } }
        internal static string CopyPad { get { return Chinese ? "复制到手柄" : "Copy to Pad"; } }
        internal static string Changed { get { return Chinese ? "规则已修改，已暂停" : "Rules changed. Paused."; } }
        internal static string SelectPad { get { return Chinese ? "请先选中一条手柄规则。" : "Select a gamepad rule first."; } }
        internal static string Duplicate { get { return Chinese ? "已选中相同规则" : "Matching rule selected"; } }
        internal static string Copied { get { return Chinese ? "已复制到手柄 " : "Copied to Pad "; } }
        internal static string Refreshed { get { return Chinese ? "已刷新" : "Refreshed"; } }
        internal static string Corrupt { get { return Chinese ? "原配置读取失败。请检查 settings.xml，程序不会覆盖它。" : "Cannot read settings.xml. It will not be overwritten."; } }
        internal static string Saved { get { return Chinese ? "已保存" : "Saved"; } }
        internal static string HookError { get { return Chinese ? "键鼠监听未就绪，请重新打开程序。" : "Input hooks are unavailable. Restart ClickRelay."; } }
        internal static string Stopped { get { return Chinese ? "已停止" : "Stopped"; } }
        internal static string Help1 { get { return Chinese ? "先接入手柄，再点“刷新设备”。勾选规则后按 F8 启用，按 F12 全部停止。\n\n" : "Connect your gamepads and click Refresh. Check the rules you want to use. F8 enables or pauses them; F12 stops all repeats.\n\n"; } }
        internal static string MergePads { get { return Chinese ? "合并手柄" : "Merge pads"; } }
        internal static string Merged { get { return Chinese ? " · 已合并" : " · Merged"; } }
        internal static string Help2 { get { return Chinese ? "游戏多出一名玩家？装好 HidHide 后打开“合并手柄”，先按 F8，看到“已合并”再启动游戏。F8 暂停连发，F12 恢复实体手柄。\n\n" : "Seeing an extra player? With HidHide installed, turn on Merge pads and press F8. Wait for Merged before starting the game. F8 pauses repeats; F12 restores the physical pads.\n\n"; } }
        internal static string MergeDevices { get { return Chinese ? "合并仅支持 1–2 个 USB 有线 Xbox 手柄。请断开其他手柄，关闭其他虚拟输出。" : "Merge supports one or two wired USB Xbox pads. Disconnect other controllers and virtual outputs."; } }
        internal static string HideDriver { get { return Chinese ? "无法连接 HidHide。请确认已安装驱动，并关闭其配置窗口。" : "Cannot open HidHide. Check the driver and close the HidHide configuration window."; } }
        internal static string GuardMissing { get { return Chinese ? "请将 ClickRelay.exe 和 ClickRelay.PadGuard.exe 放在同一个文件夹。" : "Keep ClickRelay.exe and ClickRelay.PadGuard.exe together."; } }
        internal static string BusError { get { return Chinese ? "Xbox Synthetic Gamepad Bus 启动异常，已取消合并。请检查设备管理器。" : "Merge cancelled. Check Xbox Synthetic Gamepad Bus in Device Manager."; } }
        internal static string HidePolicy { get { return Chinese ? "检测到已有的 HidHide 隐藏规则，未改动。请检查 HidHide 配置。" : "Existing HidHide settings conflict with merging. No changes made."; } }
        internal static string MergeFailed { get { return Chinese ? "未能确认手柄已合并。请退出游戏，重新插拔 USB 手柄后再试。" : "Could not verify the merged output. Close the game and reconnect the USB controller."; } }
        internal static string RestoreError { get { return Chinese ? "无法确认手柄已恢复。请打开 HidHide Configuration Client 检查设备隐藏状态。" : "Could not verify restoration. Check device hiding in HidHide Configuration Client."; } }
        internal static string Help3 { get { return Chinese ? "“屏蔽原键”只影响虚拟手柄。XInput 共 4 个位置，最多支持 2 路独立输入和输出。" : "Block original affects only the virtual gamepad. XInput has four slots, enough for two physical pads and two virtual outputs."; } }
        internal static string NoPad { get { return Chinese ? "手柄未连接" : "No gamepad connected"; } }
        internal static string Cancel { get { return Chinese ? "取消" : "Cancel"; } }
        internal static string Detected { get { return Chinese ? "已识别 " : "Detected: "; } }
        internal static string Canceled { get { return Chinese ? "已取消" : "Canceled"; } }
        internal static string HotkeyError { get { return Chinese ? "部分热键被占用，请使用窗口里的启停按钮。" : "A hotkey is in use. Use the on-screen controls."; } }
        internal static string TimedOut { get { return Chinese ? "识别超时" : "Detection timed out"; } }
        internal static string ToVirtual { get { return Chinese ? "  →  虚拟 #" : "  →  Virtual #"; } }
        internal static string Disconnected { get { return Chinese ? "（已断开）" : " (lost)"; } }
        internal static string ConnectedPrefix { get { return Chinese ? "已连接 " : "Connected pads: "; } }
        internal static string ConnectedSuffix { get { return Chinese ? " 个手柄" : ""; } }
        internal static string Off { get { return Chinese ? "关闭" : "Off"; } }
        internal static string OutputError { get { return Chinese ? "输出异常" : "Error"; } }
        internal static string Repeating { get { return Chinese ? "连发 " : "Active "; } }
        internal static string Ready { get { return Chinese ? "就绪 " : "Ready "; } }
        internal static string Inactive { get { return Chinese ? "已停 " : "Stopped "; } }
        internal static string SaveDirty { get { return Chinese ? "保存 *" : "Save *"; } }
        internal static string Enabled { get { return Chinese ? "已启用" : "Enabled"; } }
        internal static string ActiveCount { get { return Chinese ? " 条连发中" : " active"; } }
        internal static string Paused { get { return Chinese ? "已暂停" : "Paused"; } }
        internal static string Pause { get { return Chinese ? "暂停" : "Pause"; } }
        internal static string AwaitingTrigger { get { return Chinese ? "请按下触发键    Esc 取消" : "Press a trigger · Esc to cancel"; } }
        internal static string SavePrompt { get { return Chinese ? "退出前保存改动吗？" : "Save changes before exiting?"; } }
        internal static string Unlimited { get { return Chinese ? "不限" : "No limit"; } }
        internal static string Mapping { get { return Chinese ? "按键映射" : "Mapping"; } }
        internal static string Interval { get { return Chinese ? "间隔" : "Interval"; } }
        internal static string Status { get { return Chinese ? "状态" : "Status"; } }
        internal static string ActiveLabel { get { return Chinese ? "连发" : "Active"; } }
        internal static string ReadyLabel { get { return Chinese ? "就绪" : "Ready"; } }
        internal static string ErrorLabel { get { return Chinese ? "异常" : "Error"; } }
        internal static string LB { get { return Chinese ? "LB / L1（左肩键）" : "LB / L1 (bumper)"; } }
        internal static string RB { get { return Chinese ? "RB / R1（右肩键）" : "RB / R1 (bumper)"; } }
        internal static string LT { get { return Chinese ? "LT / L2（左扳机）" : "LT / L2 (trigger)"; } }
        internal static string RT { get { return Chinese ? "RT / R2（右扳机）" : "RT / R2 (trigger)"; } }
        internal static string LS { get { return Chinese ? "LS / L3（左摇杆按下）" : "LS / L3 (stick)"; } }
        internal static string RS { get { return Chinese ? "RS / R3（右摇杆按下）" : "RS / R3 (stick)"; } }
        internal static string Up { get { return Chinese ? "方向键 ↑" : "D-pad ↑"; } }
        internal static string Down { get { return Chinese ? "方向键 ↓" : "D-pad ↓"; } }
        internal static string Left { get { return Chinese ? "方向键 ←" : "D-pad ←"; } }
        internal static string Right { get { return Chinese ? "方向键 →" : "D-pad →"; } }
        internal static string NoInput { get { return Chinese ? "无按键" : "Idle"; } }
        internal static string NoDriver { get { return Chinese ? "未找到 ViGEmBus 虚拟手柄驱动。" : "ViGEmBus driver not found."; } }
        internal static string SlotsFull { get { return Chinese ? "虚拟手柄插槽已满。" : "No free virtual controller slots."; } }
        internal static string ErrorCode { get { return Chinese ? "错误 0x" : "Error 0x"; } }
        internal static string Failure { get { return Chinese ? "失败：" : " failed: "; } }
        internal static string AllocationError { get { return Chinese ? "无法分配虚拟手柄。" : "Cannot allocate a virtual controller."; } }
        internal static string ConnectDriver { get { return Chinese ? "连接虚拟手柄驱动" : "Connect to ViGEmBus"; } }
        internal static string CreationError { get { return Chinese ? "无法创建虚拟手柄。" : "Cannot create a virtual controller."; } }
        internal static string CreatePad { get { return Chinese ? "创建虚拟 Xbox 360 手柄" : "Create virtual Xbox 360 pad"; } }
        internal static string UnverifiedSlot { get { return Chinese ? "无法确认虚拟手柄编号。请刷新设备后重试。" : "Could not identify the virtual controller. Refresh devices and try again."; } }
        internal static string NoSlot { get { return Chinese ? "没有可用的 XInput 输出编号。" : "No free XInput output slots."; } }
        internal static string NeutralError { get { return Chinese ? "虚拟手柄未能归中，编号 " : "Virtual pad failed to center. Slot "; } }
        internal static string Axes { get { return Chinese ? "，轴值 " : ", axes "; } }
        internal static string Buttons { get { return Chinese ? "，按键 " : ", buttons "; } }
        internal static string Triggers { get { return Chinese ? "，扳机 " : ", triggers "; } }
        internal static string SendInput { get { return Chinese ? "发送手柄输入" : "Send gamepad input"; } }
        internal static string InvalidVersion { get { return Chinese ? "配置版本不兼容。" : "Unsupported settings version."; } }
        internal static string InvalidTrigger { get { return Chinese ? "触发键与输入设备不匹配。" : "Trigger does not match input device."; } }
        internal static string InvalidOutput { get { return Chinese ? "输出按键无效。" : "Invalid output key or button."; } }
        internal static string InvalidTime { get { return Chinese ? "按下时长必须小于连发间隔。" : "Press time must be shorter than the interval."; } }
        internal static string InvalidCount { get { return Chinese ? "次数必须在 0 至 10000000 之间。" : "Count must be between 0 and 10,000,000."; } }
        internal static string DuplicateRule { get { return Chinese ? "同一设备已有相同的触发键和输出键。请修改或停用重复规则。" : "Duplicate trigger and output on this device. Change or uncheck one rule."; } }
        internal static string NoRules { get { return Chinese ? "请先添加并勾选至少一条规则。" : "Add and check at least one rule."; } }
        internal static string NoInputPad { get { return Chinese ? "没有可用的输入手柄。请先连接手柄，再刷新设备。" : "No input gamepad available. Connect a pad and click Refresh."; } }
        internal static string SlotError { get { return Chinese ? "XInput 插槽不足。两只输入手柄与两只虚拟输出共需四个插槽，请断开多余设备。" : "No free XInput slots. Two inputs and two virtual outputs use all four slots. Disconnect unused controllers."; } }
        internal static string SlotConflict { get { return Chinese ? "虚拟输出编号冲突，请断开多余手柄后重试。" : "Virtual controller slot conflict. Disconnect unused controllers and try again."; } }
        internal static string Separator { get { return Chinese ? "、" : ", "; } }
        internal static string Skipped { get { return Chinese ? " 未连接，已跳过；其他规则正常运行。" : " offline. Skipped; other rules are still running."; } }
        internal static string Lost { get { return Chinese ? " 已断开，已独立停用。重连后请重新启用。" : " disconnected. Reconnect it and enable rules again."; } }
        internal static string PadPaused { get { return Chinese ? " 已暂停：" : " paused: "; } }
        internal static string ClickError { get { return Chinese ? "Windows 未接受模拟输入。" : "Windows rejected the simulated input."; } }
        internal static string ClickLeft { get { return Chinese ? "左键" : "Left click"; } }
        internal static string ClickRight { get { return Chinese ? "右键" : "Right click"; } }
        internal static string ClickMiddle { get { return Chinese ? "中键" : "Middle"; } }
        internal static string Test { get { return Chinese ? "按键测试" : "Test input"; } }
        internal static string Clicks { get { return Chinese ? " 次" : " clicks"; } }
        internal static string StartupError { get { return Chinese ? "ClickRelay 无法启动" : "ClickRelay could not start"; } }
        internal static string Language { get { return Chinese ? "English" : "中文"; } }
        internal static string LangTip { get { return Chinese ? "Switch to English" : "切换到简体中文"; } }
        internal static string LangError { get { return Chinese ? "无法保存语言设置：" : "Cannot save language preference: "; } }
        internal static string MissingClient { get { return Chinese ? "请将 ViGEmClient.dll 放在程序目录中。" : "Place ViGEmClient.dll next to ClickRelay.exe."; } }
        internal static string DriverHelp { get { return Chinese ? "手柄按键输出需要 ViGEmBus。缺少驱动时自动下载安装，请确认 Windows 管理员提示。" : "Gamepad output needs ViGEmBus. If missing, ClickRelay downloads it and requests Windows administrator approval."; } }
        internal static string DriverStatus(SetupStage stage) {
            switch(stage) {
                case SetupStage.Downloading:return Chinese?"正在下载 ViGEmBus…":"Downloading ViGEmBus…";
                case SetupStage.Verifying:return Chinese?"正在校验安装包…":"Verifying installer…";
                case SetupStage.Installing:return Chinese?"正在安装 ViGEmBus…":"Installing ViGEmBus…";
                case SetupStage.Waiting:return Chinese?"正在连接驱动…":"Connecting to driver…";
                default:return Chinese?"正在检查 ViGEmBus…":"Checking ViGEmBus…";
            }
        }
        internal static string DriverCancelled { get { return Chinese?"已取消安装，连发已暂停。":"Installation canceled. Rules paused."; } }
        internal static string DriverRestart { get { return Chinese?"请重启 Windows 后再启用手柄。":"Restart Windows before enabling gamepad output."; } }
        internal static string SetupUnavailable { get { return Chinese?"ViGEmBus 未就绪。请重启电脑，或检查驱动是否被禁用。":"ViGEmBus is unavailable. Restart Windows or check whether the driver is disabled."; } }
        internal static string SetupFailed { get { return Chinese?"驱动安装失败，错误码 ":"Driver setup failed. Exit code: "; } }
        internal static string BadDownload { get { return Chinese?"下载驱动失败，请检查网络后按 F8 重试。":"Driver download failed. Check the connection and retry with F8."; } }
        internal static string BadInstaller { get { return Chinese?"驱动安装包校验失败，已阻止安装。":"Driver verification failed. Setup blocked."; } }
    }
}
