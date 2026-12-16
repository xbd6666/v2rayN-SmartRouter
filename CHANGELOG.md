# 更新记录 · Changelog

## v1.0.1 · 2026-12-16

- 入口丢失时支持在「策略管理」修复，也可从启动、测速或重新绑定继续修复。先备份，保留端口、统计、偏好与历史。
- 运行中检测到入口失效时，只停止受影响的策略，提示一次。可单独移除失效的本地策略。
- 增加冲突保护、备份失败与事务回滚测试，验证修复后可通过入口访问 HTTPS。

- Repair missing local profiles from policy management, start, speed test or rebind. Back up first and retain the port, statistics, preferences and history.
- Stop only the affected policy on a broken binding, notify once and support local-only removal.
- Test conflicts, backup failures, rollback and authenticated HTTPS after repair.

## [v1.0](https://github.com/xbd6666/v2rayN-SmartRouter/releases/tag/v1.0) · 2026-12-16

### 轻舟首次公开发布

- 支持 Windows x64 和 v2rayN 7.25.x 便携版。按订阅创建独立的本机 SOCKS 入口。
- 结合下载、响应和稳定性选路，提供四套预设、定时检测、故障恢复和节点排除。
- 正常改选保留已有连接，新连接走新节点。原节点掉线后应用可能需要重连。
- 提供节点排名、托盘操作、配置备份、偏好迁移和脱敏日志。
- 按 MIT 许可证发布源代码，附中英文说明、构建脚本和离线测试。

### First public release

- Create local SOCKS profiles for individual subscriptions in portable v2rayN 7.25.x on Windows x64.
- Rank candidates using throughput, response time and stability, with four presets, scheduled checks, recovery and exclusions.
- Preserve existing connections during normal route changes. A failed node may require an application reconnect.
- Inspect rankings, use tray controls, back up configuration, transfer preferences and export redacted logs.
- Publish the source under MIT with bilingual documentation, a build script and offline tests.
