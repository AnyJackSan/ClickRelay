<p align="center"><img src="src/Artwork/ClickMark.png" width="84" alt="ClickRelay 图标"></p>
<h1 align="center">ClickRelay · 连点助手</h1>
<p align="center">Windows x64 便携式鼠标连点与手柄连发工具</p>
<p align="center"><a href="https://github.com/AnyJackSan/ClickRelay/releases/latest">下载最新版</a> · <a href="README.md">English</a> · <a href="LICENSE">MIT</a></p>

按住鼠标侧键连点左键，用键盘按键触发鼠标点击，或者让两只手柄分别连发不同按键。每条规则都能单独设置触发方式、速度与次数。

![ClickRelay 中文界面，含鼠标和两只手柄的示例规则](docs/zh-CN.png)

## 快速上手

1. 从[发布页](https://github.com/AnyJackSan/ClickRelay/releases/tag/v0.3)下载 **ClickRelay-v0.3-win-x64.zip**，完整解压到可写文件夹，双击 **ClickRelay.exe**。
2. 首次启动默认是 **鼠标侧键 1 → 左键**。按 **F8**，把指针移到「鼠标测试」，按住后退侧键即可查看连点次数，松开停止。
3. 点「新增」添加规则，选择设备后点「识别」或手动选择触发键，再选输出键。「按住」松开即停；「切换」再按一次停止。
4. 勾选要运行的规则，**F8** 启用或暂停，**F12** 停止全部。编辑规则会暂停连发。「保存」或启用时写入程序目录下的 `settings.xml`。

程序默认暂停。首次打开跟随 Windows 显示语言，点「English」或「中文」即可切换，无需重启。选择会保存在 `language.txt`。要沿用兼容的旧版规则，退出程序后将原来的 `settings.xml` 复制到新目录即可。

## 两只手柄同时使用

先接好两只 XInput 手柄，点「刷新设备」，分别按键，在底栏核对编号。可给同一只手柄新增多条规则，也可点「复制到手柄 2」后再修改。例如：

| 输入设备 | 触发 → 输出 | 方式 | 间隔 |
|---|---|---|---|
| 手柄 1 | RB → RB | 按住 | 80 ms |
| 手柄 1 | RT → X | 切换 | 100 ms |
| 手柄 2 | RT → Y | 按住 | 120 ms |

- **输出手柄按键需要另装 [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases)**。压缩包仅含客户端 DLL，不含驱动，程序不会自动安装驱动。该驱动上游项目已停止维护。只输出鼠标点击无需安装。
- 在游戏里为每位玩家指定窗口底部显示的**虚拟手柄**。两路输入和两路虚拟输出占满四个 XInput 插槽。程序不会隐藏实体手柄；若游戏同时读取实体与虚拟设备，可能重复触发。
- 「屏蔽原键」只在虚拟手柄上过滤原触发键，其他按键与摇杆正常转发。一只手柄断开只停止该设备的规则，重连后请核对编号并重新启用。
- 次数填 0 表示不限。按下时长须短于间隔。游戏漏按时，可尝试间隔 100 ms、按下 30 ms。

## 编译与测试

使用 Windows x64、.NET Framework 4.8 和 PowerShell。在仓库根目录执行 `.\src\Build.ps1`，构建脚本使用系统自带的 .NET Framework 编译器，自动从 NuGet 获取并校验[指定版本的客户端](vendor/THIRD-PARTY.txt)。使用 `.\src\Build.ps1 -Offline` 跳过获取客户端；`.\Package.ps1` 按固定文件清单生成便携压缩包与 SHA-256 校验文件。

程序生成在 `artifacts\bin`。请在干净的测试目录运行以下可选测试。报告写入指定文件或预览图旁。

| 参数 | 测试内容 |
|---|---|
| `--self-test result.txt` | 计时、释放、切换与路由 |
| `--ui-check preview.png` | 双语界面与规则编辑，不启用全局监听 |
| `--gamepad-test pads.txt` | 临时创建四只虚拟手柄，需要 ViGEmBus 和四个空闲插槽 |

## 许可

项目采用 [MIT 许可](LICENSE)。随包分发的 [ViGEmClient](vendor/ViGEmClient-LICENSE.txt) 保留其独立 MIT 许可。
