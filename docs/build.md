# Build and test / 编译和测试

Windows x64, .NET Framework 4.8, PowerShell. Run these from the repository root.

在仓库根目录打开 PowerShell，使用 Windows x64 和 .NET Framework 4.8。

```powershell
.\src\Build.ps1
.\Package.ps1
```

`Build.ps1` uses the .NET Framework compiler. It restores the x64 client from a [pinned NuGet package](../vendor/THIRD-PARTY.txt), then checks the package and DLL hashes. `-Offline` skips restoration. The EXE goes in `artifacts\bin`. `Package.ps1` builds the ZIP and SHA-256 file in `artifacts`.

`Build.ps1` 调用系统自带的 .NET Framework 编译器。脚本从 [NuGet 指定版本](../vendor/THIRD-PARTY.txt)提取 x64 客户端，核对包和 DLL 的散列值。加 `-Offline` 可跳过下载和提取。程序在 `artifacts\bin`，打包脚本把 ZIP 和 SHA-256 校验文件写到 `artifacts`。

Run these checks from a clean directory. They never install a driver.

在干净目录里运行以下检查。测试不会安装驱动。

| ClickRelay.exe | Checks / 检查内容 |
|---|---|
| `--self-test result.txt` | Timing, release and routing / 计时、松键和转发 |
| `--ui-check preview.png` | Rule editing and language switching / 规则编辑和双语切换 |
| `--gamepad-test pads.txt` | Four temporary virtual controllers. Requires ViGEmBus and four free XInput slots. / 临时创建四只虚拟手柄，需装好 ViGEmBus 并空出四个 XInput 插槽。 |

[Driver setup tests](https://github.com/AnyJackSan/ClickRelay/blob/v0.3.1/tests/DriverTests.cs) use a stand-in for the elevated installer. Run `.\tests\Test-Driver.ps1` to check the decision logic. Add `-Online` to fetch the pinned installer and check its signature without running it.

[驱动测试](https://github.com/AnyJackSan/ClickRelay/blob/v0.3.1/tests/DriverTests.cs)用模拟程序代替需要提权的安装程序。执行 `.\tests\Test-Driver.ps1` 检查安装条件和结果处理。加 `-Online` 会下载并校验指定版本的安装包，不会运行它。
