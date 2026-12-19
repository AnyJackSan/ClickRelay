# Build and test / 编译和测试

Windows x64, .NET Framework 4.8, PowerShell. Run these from the repository root.

在仓库根目录打开 PowerShell，使用 Windows x64 和 .NET Framework 4.8。

```powershell
.\src\Build.ps1
.\Package.ps1
```

`Build.ps1` uses the .NET Framework compiler. It restores the x64 client from a [pinned NuGet package](../vendor/THIRD-PARTY.txt), then checks the package and DLL hashes. `-Offline` skips restoration. The EXE goes in `artifacts\bin`. `Package.ps1` builds the ZIP and SHA-256 file in `artifacts`.

`Build.ps1` 调用系统自带的 .NET Framework 编译器。脚本从 [NuGet 指定版本](../vendor/THIRD-PARTY.txt)提取 x64 客户端，核对包和 DLL 的散列值。加 `-Offline` 可跳过下载和提取。程序在 `artifacts\bin`，打包脚本把 ZIP 和 SHA-256 校验文件写到 `artifacts`。

Run these checks from a clean directory. They never install a driver. Keyboard checks build and inspect input packets without typing into other apps.

在干净目录里运行以下检查。测试不会安装驱动。键盘测试会检查输出事件，不会往当前窗口输入文字。

| ClickRelay.exe | Checks / 检查内容 |
|---|---|
| `--self-test result.txt` | Timing, press/release, fast taps, keyboard packets and shared outputs / 计时、松键、快速点按、键盘事件和共用输出键 |
| `--ui-check preview.png` | Rule editing, Ctrl+A, batch deletion, keyboard capture, XML and language switching / 规则编辑、Ctrl+A 全选、批量删除、键盘识别、配置读写和双语切换 |
| `--gamepad-test pads.txt` | Four temporary virtual controllers. Requires ViGEmBus and four free XInput slots. / 临时创建四只虚拟手柄，需装好 ViGEmBus 并空出四个 XInput 插槽。 |

[Driver setup tests](https://github.com/AnyJackSan/ClickRelay/blob/v0.3.6/tests/DriverTests.cs) use a stand-in for the elevated installer. Run `.\tests\Test-Driver.ps1` to check the decision logic. Add `-Online` to fetch the pinned installer and check its signature without running it.

[驱动测试](https://github.com/AnyJackSan/ClickRelay/blob/v0.3.6/tests/DriverTests.cs)用模拟程序代替需要提权的安装程序。执行 `.\tests\Test-Driver.ps1` 检查安装条件和结果处理。加 `-Online` 会下载并校验指定版本的安装包，不会运行它。

## Xbox bus checks / 手柄总线检查

~~~powershell
$cc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $cc /nologo /platform:x64 /main:ClickRelay.PadGuardTests /out:artifacts\bin\PadGuardTests.exe src\PadGuard\PadGuard.cs tests\PadGuardTests.cs
.\artifacts\bin\PadGuardTests.exe
~~~

Run after building. The default test checks the exact Code 10 signature and rejects unrelated failures. Pass 1 or 2 to also check the corresponding number of connected wired Xbox controllers. This test does not change HidHide settings.

编译后运行。默认测试确认只有指定的 Code 10 组合符合兼容条件。追加参数 1 或 2 可核对已连接的有线 Xbox 手柄数量和设备状态，不会修改 HidHide 设置。

## Rule switching and repaint / 规则切换与重绘

```powershell
.\tests\Test-RuleSwitch.ps1 -Iterations 100
```

Run this after building from source. It opens a hidden preview, switches among four rules and checks that the editor follows the selected row. It then repaints individual cells and checks their neighbors. The report folder contains timings and before/after images. Use `-Iterations 12` for the sample size in the [changelog](../CHANGELOG.md).

在源码目录编译后执行。脚本在隐藏的预览窗口里切换四条规则，核对右侧设置，再单独重绘部分单元格，检查相邻内容是否还在。报告目录里有耗时和重绘前后的截图。要按[更新日志](../CHANGELOG.md)里的样本量测试，改用 `-Iterations 12`。
