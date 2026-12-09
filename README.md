# RestWell

Windows 桌面休息提醒工具。设置工作倒计时，到期后在每个显示器上全屏显示：

> 请劳逸结合，合理安排工作时间。定时休息，定时喝水。

## 使用

从 [最新 Release](https://github.com/RacingK93/RestWell/releases/latest) 下载 Assets 中的单文件 EXE，双击即可运行，无需安装 .NET 或附带 DLL 文件。
也可[直接下载 v1.1.1 单文件 EXE](https://github.com/RacingK93/RestWell/releases/download/v1.1.1/RestWell-1.1.1-win-x64.exe)。
单文件版本首次运行会将内部运行时组件释放到用户临时目录，因此首次启动可能稍慢。

自行构建后，也可运行 `dist/RestWell-win-x64/RestWell.exe`，或解压 `dist/RestWell-win-x64.zip` 后运行。
文件夹/ZIP 版本同样自带 .NET 运行时，需要保留整个解压文件夹。
这两个版本适用于 Windows 10/11 x64，不支持 Windows 7/8 或 macOS。

- 30 / 40 / 50 分钟预设；首次使用默认 30 分钟，已保存的自定义时长保持不变，也支持自定义分钟、秒数。
- 暂停、继续、结束本轮；休息时长 1–180 分钟。
- 全屏提醒覆盖所有显示器，支持混合 DPI；Esc、Alt+F4 或页面按钮结束所有屏幕上的提醒。
- 默认手动开始下一轮，可选自动循环。提前开始下一轮会结束当前休息。
- 最小化、关闭主窗口转入托盘，右键托盘图标彻底退出。
- 默认开启“忘记开启时提醒我”：未开始计时或暂停满 5 分钟后，在所有屏幕显示开启提醒，可直接开始/继续或选择“5 分钟后提醒”。
- 可在主窗口关闭未计时提醒，开关会自动保存；旧版本设置升级后默认开启。
- 仅应用运行期间检查，最小化到托盘后继续检查；彻底退出后不检查，不增加开机启动。
- 单实例：再次打开程序会唤起已运行的窗口。
- 设置保存在 `%LOCALAPPDATA%\RestWell\settings.json`。重启仅恢复设置，倒计时需手动开始。

## 时间与系统行为

计时以 Windows 单调递增的系统运行时间为依据，而非累加界面刷新次数，也不依赖电脑日期。
睡眠期间时间照常经过；唤醒后如果工作时间已过，开始一次完整休息，不补发多次提醒。
暂停后剩余时间冻结。工作期间锁屏，到期后等待解锁再开始休息。
休息期间锁屏不会暂停休息；自动循环会等解锁后再开始下一轮。
手动模式下休息结束仍保留提醒页面，由用户选择下一轮或结束。
未计时检查使用相同的单调时钟，后台每 250 毫秒刷新一次；闲置/暂停达到 5 分钟即显示开启提醒。
锁屏期间不显示开启提醒，到期后解锁时再显示一次；睡眠期间经过的时间也计入 5 分钟。
正常专注、休息和已显示的休息结束页面不会叠加开启提醒。关闭开启提醒后重新计满 5 分钟，Esc/Alt+F4 同样视为稍后提醒。

提醒使用普通用户权限的置顶窗口，覆盖桌面和普通应用。Windows 锁屏、UAC 安全桌面、部分独占全屏游戏不保证可覆盖。
应用不会阻止系统快捷键，也不会锁住电脑。通知权限被禁用不影响全屏提醒。

## 开发

技术：C# / .NET 10 LTS / WPF / Windows Forms NotifyIcon / Win32 多屏定位。
无第三方 NuGet 依赖，无服务器或数据库。Windows 10/11 x64 桌面环境。

安装 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) 后，克隆项目并生成单文件 EXE：

```powershell
git clone https://github.com/RacingK93/RestWell.git
cd RestWell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Publish-PortableExe.ps1
```

输出为 `dist/RestWell-1.1.1-win-x64.exe`。`dist` 是构建产物目录，不包含在源码仓库中。

其他开发命令（在项目根目录执行）：

```powershell
powershell -ExecutionPolicy Bypass -File scripts/Build.ps1
dotnet run --project src/RestWell.App
powershell -ExecutionPolicy Bypass -File scripts/Publish.ps1
powershell -ExecutionPolicy Bypass -File scripts/Publish-PortableExe.ps1
```

构建脚本也能找到本机开发时准备的 `%LOCALAPPDATA%\RestWell\Development\dotnet` SDK。
`Publish.ps1` 会构建、执行计时逻辑检查，并发布自带运行时的 x64 文件夹与 ZIP。
`Publish-PortableExe.ps1` 会执行同样的构建检查，并生成可单独分发的 EXE 及 SHA256 校验文件。
单文件发布配置位于 `src/RestWell.App/Properties/PublishProfiles/PortableExe.pubxml`，关闭裁剪以保留 WPF 资源和反射所需代码。
首次还原和发布可能需要联网下载微软的运行时包；应用使用时不联网。

```text
src/RestWell.Core       计时状态机、时间抽象，无界面依赖
src/RestWell.App        WPF 窗口、MVVM、托盘、设置、多屏与系统事件
tests/RestWell.Core.Tests  假时钟驱动的可重复场景检查
scripts                构建、发布和应用图标生成
```

核心检查覆盖暂停恢复、延迟刷新、睡眠跨期、锁屏等待、自动循环、手动退出及时间边界。
单独运行：`dotnet run --project tests/RestWell.Core.Tests`。

## 手动验收

1. 设置 0 分 5 秒，开始后确认所有屏幕完整显示提醒；Esc 同步关闭。
2. 计时中暂停，等待后继续，确认剩余时间从暂停处恢复。
3. 最小化、关闭主窗口后计时仍在；托盘菜单可暂停、结束和退出。
4. 重复双击程序，确认只有一个实例。
5. 锁屏期间到期，解锁后出现完整休息倒计时。
6. 睡眠超过工作时间后唤醒，确认只提醒一次。
7. 检查不同缩放比例、多屏热插拔，以及休息完成后的手动/自动循环。
8. 应用保持未计时或暂停满 5 分钟，确认出现“记得开启番茄钟”；Esc 后 5 分钟再次提醒。
9. 开启提醒中点击开始/继续，确认使用当前设置或暂停剩余时间，并关闭所有提醒窗口。
10. 关闭“忘记开启时提醒我”，确认不再提醒，重启后保留关闭状态。

开发实测结果见 `VALIDATION.md`。
