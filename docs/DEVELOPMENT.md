# 开发与测试 · Development and testing

[简体中文](../README.md) · [English](../README_EN.md) · [MIT](../LICENSE)

## 本地构建 · Build locally

在 Windows x64 上安装 .NET SDK 和 .NET Framework 4.8 Targeting Pack。构建脚本从本机 SDK 读取 Roslyn，直接引用 .NET Framework 4.8 程序集。测试过的 SDK 版本为 11.0.101。以下命令从仓库根目录执行。

Use Windows x64 with a .NET SDK and the .NET Framework 4.8 Targeting Pack. The script uses the installed SDK's Roslyn compiler and local reference assemblies. No NuGet restore is required. SDK 11.0.101 was used for v1.0. Run from the repository root.

```powershell
.\src\Build.ps1 -Tests
.\build\Tests.exe unit
.\build\Tests.exe demo .\build\demo
```

- `build\Qingzhou.exe` 是正式程序。去掉 `-Tests` 可只生成正式程序。`build\Tests.exe` 为测试工具，故障模拟代码只在测试构建启用。
- `unit` 执行 14 项离线检查。两个本机回环服务分别返回不同标记，验证切换前已建立的连接仍到达旧服务，切换后新连接到达新服务。
- `demo` 用合成数据渲染概览和排名到指定目录，会覆盖同名 PNG。无需订阅、真实配置或网络请求。
- The production binary is `build\Qingzhou.exe`. Omit `-Tests` for a production-only build. Fault simulation is available only in the separate test build.
- `unit` runs 14 offline checks. Two loopback servers return different markers to prove that old and new connections reach different destinations after a switch.
- `demo` renders two screenshots with synthetic data. It overwrites PNG files with the same names in the output folder. No subscription, real configuration or external network access is needed.

## 代码入口 · Follow a request

| 文件 · File | 用户操作与执行顺序 | Execution path |
| --- | --- | --- |
| [View.cs](../src/View.cs) | `Program.Main` 防止重复启动，加载本机配置。`Desk` 管理窗口、托盘和用户操作。 | Single-instance startup, local settings, WPF window and tray. |
| [Store.cs](../src/Store.cs) | `Source.Detect` 查找 v2rayN。`Check` 检查版本与数据库。`Create` 分配本机端口和账号。`Change` 先备份，再用事务修改入口，校验失败时回滚。 | Detect v2rayN, check compatibility, allocate a local profile and back up before a checked transaction. |
| [Options.cs](../src/Options.cs) | `Options` 检查参数范围及权重总和，`Portable` 校验导入的偏好。 | Validate thresholds, presets and imported preferences. |
| [Engine.cs](../src/Engine.cs) | `Engine.Start` 读取入口并启动 `Loop`。`Sync` 同步候选，`Warm` 预热，`Health` 和 `Measure` 分别执行健康检查与串行下载。 | Start the engine, synchronize candidates, warm up and schedule independent checks and downloads. |
| [Xray.cs](../src/Xray.cs) | `Node.Build` 转换支持的节点，`Core` 通过标准输入配置独立的 Xray 进程。`Relay` 在接受连接时确定一次目标端口。 | Translate supported nodes, configure a separate Xray process over stdin and pin the destination for each accepted connection. |
| [Probe.cs](../src/Probe.cs) | `Probe.Run` 通过 SOCKS 和 TLS 探测，返回成功状态、时间和字节数。 | Measure HTTPS requests through each authenticated SOCKS endpoint. |
| [Engine.cs](../src/Engine.cs) | `Metric` 更新样本，`History.Choose` 应用门槛并改选。没有可用节点时清空转发目标。`Stop` 取消任务并释放监听与子进程。 | Update scores, apply switching rules and clear the target if all candidates fail. Stop cancels tasks and releases listeners and child processes. |

[Build.ps1](../src/Build.ps1) 使用 [app.manifest](../src/app.manifest) 和 [app.ico](../src/app.ico)。如需重新生成图标，可运行 [Icon.ps1](../src/Icon.ps1)。The icon script redraws and overwrites the application icon. It is optional.

## 入口修复测试 · Profile repair tests

在隔离副本上，`ui` 会删除测试入口，覆盖保留统计、无统计、拒绝修复、冲突、备份失败和写入回滚。`full` 还会验证修复后继续启动、认证 HTTPS 请求、运行中再次丢失、单次告警及恢复。测试前请确认副本与原目录不同。

The `ui` suite simulates missing profiles with and without statistics and checks cancellation, conflicts, backup failure and rollback on a private copy. The `full` suite also exercises startup after repair, authenticated HTTPS, removal during operation, a single error notification and recovery.

## 可选集成测试 · Optional integration tests

**仅使用有权测试的独立环境。** [Tests.cs](../tests/Tests.cs) 的 `ui`、`full` 和 `net` 会把 v2rayN 配置、数据库和程序复制到一个尚不存在的私有测试目录。测试文件、截图和输出可能包含真实节点信息。请在仓库外运行，使用后妥善清理，切勿上传。`full` 和 `net` 会产生真实流量。

Use a dedicated installation you have permission to test. These modes copy v2rayN configuration, the database and binaries into a new private directory. Keep test copies, screenshots and logs outside the repository and remove them after testing. The `full` and `net` modes use real traffic.

```text
Tests.exe ui   <v2rayN-folder> <enabled-subscription-name> <new-private-folder>
Tests.exe full <v2rayN-folder> <enabled-subscription-name> <new-private-folder>
Tests.exe net  <v2rayN-folder> <enabled-subscription-name> <new-private-folder>
```

- `ui` 测试配置读写和界面渲染，需多个兼容候选。Exercises database operations and WPF rendering with multiple compatible nodes.
- `full` 还测试真实探测和故障恢复，预期有 Hysteria2 和两条名称以 `XHTTP H1` 结尾的兼容节点。Adds live probes and recovery checks with a specific fixture containing Hysteria2 and two compatible names ending in `XHTTP H1`.
- `net` 逐个测试可用候选，每个最多下载 2 MB，另计连接开销。Tests nodes individually with up to 2 MB of download payload each, plus overhead.

**注意**　`preview` 会读取已有配置，`deploy` 会在指定的 v2rayN 数据库中创建真实入口。它们不属于离线测试或常规安装步骤。请使用 `demo` 生成可公开的截图。

**Caution**　`preview` reads existing settings and `deploy` writes a real profile to the supplied v2rayN database. Neither is part of the offline suite or normal setup. Use `demo` for public screenshots.
