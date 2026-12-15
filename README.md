# StartupManager

Windows 11 中文桌面自启管理器。集中查看本机登录和引导入口，把可调度的桌面应用放进命名分组，先保存方案，确认差异后应用。

[下载发行版](https://github.com/tingshi-yuli/StartupManager/releases) · [使用说明](使用说明.md) · [更新记录](CHANGELOG.md) · [配套工作区管理器](https://github.com/tingshi-yuli/WorkspaceManager)

## 使用

解压到当前用户可写的固定目录，双击“开机自启管理.exe”。从“应用与自启项”批量加入程序，在队列中拖放、调整分组顺序和组间等待。保存和导出仅写本地 JSON。“应用到系统”会显示拟修改的入口，确认后在下次 Windows 登录时执行。

可选联动使用工作区管理 2.0 的 `--restore` 参数。两款程序可以独立使用。需要联动时在运行设置中填写工作区程序的位置。

系统驱动、核心服务和受保护任务保持 Windows 的原生启动链。支持把部分项目设为等待条件。具体能力取决于 Windows 版本、登录账户和来源权限。

## 构建与测试

使用 Windows x64、.NET Framework 4.8、WPF 和 PowerShell，在仓库根目录运行。

```powershell
& .\源码\构建.ps1
& .\源码\构建.ps1 -TestBuild
& .\源码\QueueTests.exe
```

测试程序使用当前桌面的只读清单、临时目录、模拟入口和专用子程序。输出截图只用于本地检查，可能包含软件名称和安装路径。请勿公开测试目录。

## 版本与数据

稳定版本通过 Git 标签和 Releases 发布。源码、构建脚本、图标与文档纳入版本控制。本机配置、应用清单、日志、备份及测试产物均不在仓库内。
