# Qingzhou · Smart routing for v2rayN

[简体中文](README.md) · **English**　|　[Download v1.0 source](https://github.com/xbd6666/v2rayN-SmartRouter/archive/refs/tags/v1.0.zip) · [Changelog](CHANGELOG.md)

[![v1.0.1](https://img.shields.io/badge/version-1.0.1-087f68)](CHANGELOG.md)
![Windows x64](https://img.shields.io/badge/Windows-x64-1769aa)
![.NET Framework 4.8](https://img.shields.io/badge/.NET_Framework-4.8-6247aa)
[![MIT](https://img.shields.io/badge/license-MIT-087f68)](LICENSE)

Qingzhou helps you pick a node from one v2rayN subscription. It measures download speed, response time and consistency. When it finds a better route, **new connections use the new node while healthy connections stay on their original node**.

For example, if a faster node appears during a large download, a new browser connection can use it while the download continues on its existing connection. If the original node goes offline, the app may still need to reconnect or resume the transfer.

![Overview with the previous pick, response time, stability and test schedule](docs/images/overview.png)

*Both screenshots use fictional data rendered by the app. The desktop interface is in Simplified Chinese. The steps below include the labels you will see.*

## Get started

**Check compatibility first.** You need Windows 10 or 11 x64, .NET Framework 4.8 or later, Windows `winsqlite3.dll` and [v2rayN](https://github.com/2dust/v2rayN) **7.25.x portable** with a working subscription. The tested combination is v2rayN 7.25.6 with Xray 26.11.9. Qingzhou checks the version and database format. It requires Xray 26.11.9 or newer and a node format version no higher than 4.

1. **Get the app.** If you already have `Qingzhou.exe`, put it in its own writable folder. The [v1.0 release](https://github.com/xbd6666/v2rayN-SmartRouter/releases/tag/v1.0) provides source code. Extract the archive and [build the executable](#build-from-source) if needed.
2. **Find your subscription.** Open v2rayN and update your subscription. Start `Qingzhou.exe`. If it cannot find v2rayN, click **选择程序** (Select program) and pick `v2rayN.exe`. Its folder should contain `guiConfigs` and `bin\xray\xray.exe`.
3. **Create a profile.** Choose a subscription and preset, then click **创建策略** (Create policy). Qingzhou backs up your settings and adds a password-protected local SOCKS profile under the selected subscription. The address `127.0.0.1` means your own PC. Your current node stays selected.
4. **Start before switching.** In **概览** (Overview), click **启动策略** (Start policy). Wait for a specific node name to appear. In v2rayN, select the SOCKS profile with the policy name and press Enter. This first manual switch can restart the v2rayN core. Avoid switching during important calls or downloads.

> Keep both apps running while using this profile. Before stopping Qingzhou or changing settings, select another working node in v2rayN. To run a single test while the policy is stopped, click **立即测速** (Test now). The temporary listener closes when the test finishes.

## Choose a preset

| Use case | Preset | Download | Response | Stability |
| --- | --- | ---: | ---: | ---: |
| Video and large downloads | 下载优先 · Download (default) | 65% | 15% | 20% |
| Everyday browsing | 均衡 · Balanced | 40% | 30% | 30% |
| Interactive work | 响应优先 · Response | 20% | 55% | 25% |
| Long sessions | 稳定优先 · Stability | 30% | 15% | 55% |

Open **节点排名** (Rankings) and click **详情** (Details) to see recent samples, jitter and failures. Stop the policy to exclude a node or change weights, check intervals and switching rules under **高级设置** (Advanced settings). Click **保存设置** (Save settings). Each policy has its own port, history, schedule and preferences.

![Rankings showing route 01 ahead of the faster but less consistent route 02](docs/images/ranking.png)

In this example, route 02 downloads faster, but its response time varies more. Route 01 wins with 91.5 points against 88.5.

### How it compares with Xray strategies

| Strategy | What drives the decision | When to use it |
| --- | --- | --- |
| Xray `leastPing` | Observed latency | Response time matters most |
| Xray `leastLoad` | Observed stability, with configurable conditions such as RTT variation | You want more consistent response times |
| Qingzhou | Measured downloads, response time, success rate and jitter | You need both throughput and consistency and can budget for test traffic |

See the [Xray routing reference](https://xtls.github.io/en/config/routing.html) for the two built-in strategies. Qingzhou runs separately and leaves your existing groups in place. You choose its profile in v2rayN.

### How routing works

- **Health checks.** On startup, Qingzhou checks all candidates in batches. About every 15 seconds it checks the current pick, two leading alternatives and up to four least recently checked nodes. Two consecutive failures suspend a node. Two consecutive successes restore it. Timing includes the proxy connection, TLS handshake and website response.
- **Download samples.** The first round and subsequent hourly rounds test nodes one at a time in random order, with up to 2 MB per node and a 15-second timeout. Qingzhou uses the median of the last three samples, the mean for two, and zero for a failure. Speed stops contributing after 2.5 test intervals without a new sample. Overview shows previous test results.
- **Scoring.** The download component is the speed relative to the fastest eligible node. The response component is `400 / (400 + mean response time in ms)`. Stability is the success rate over the last eight checks divided by `1 + standard deviation of successful times in ms / 250`. Multiply each component by its weight and add the results.
- **Switching.** Normally a challenger must score more than 18% above the current node and at least 300 seconds must have passed since the last switch. Warm-up and the first complete test round trigger an early review. A failed node can be replaced immediately. If all candidates fail, Qingzhou rejects new connections instead of going direct or trying another subscription.
- **Subscription changes.** v2rayN downloads updates. Qingzhou checks the local list about once a minute. When node configurations change it keeps up to two previous core generations for at most 15 minutes. If all nodes share a server, a server outage can take all of them offline.

## Data usage and privacy

With ten candidates, the default schedule downloads up to 20 MB per round, about **14.4 GB over 30 days** of continuous operation, plus health checks, handshakes, retries and manual tests. Add the totals for all running policies.

`Scheduled GB per 30 days ≈ candidates × MB per node × 43200 / interval in minutes / 1000`

For a smaller data budget, try 1 MB every 240 minutes. The same ten candidates would use about 1.8 GB in 30 days. The available ranges are 15–1440 minutes and 1–10 MB per node.

- Health checks go through candidate nodes to `www.google.com/generate_204` with `cp.cloudflare.com/generate_204` as a fallback. Speed tests use `speed.cloudflare.com/__down`. Qingzhou counts response body bytes and discards the content. Unreachable test sites can affect scores.
- Qingzhou uses authenticated loopback connections and passes configuration to a separate Xray process through standard input. Use trusted copies of v2rayN and Xray. No subscriptions, nodes or third-party executables are bundled.
- Before creating, repairing, renaming or deleting a profile, Qingzhou backs up the database and GUI configuration under the v2rayN `backups` directory. Keep backups, `guiConfigs`, `Local` and SOCKS credentials private. For bug reports use **工具 → 导出脱敏日志** (Tools → Export redacted logs) and review the file before sharing.

## Frequently asked questions

**Why are some nodes skipped?** Common VLESS and Trojan profiles with TLS or Reality support RAW, HTTP headers and XHTTP. Fixed-port Hysteria2 with TLS and optional Salamander is also supported. Unsupported options include TUIC, AnyTLS, port hopping, insecure certificate settings, custom certificates, custom XHTTP parameters and chained subscriptions. You may need to exclude a node again after its transport changes.

**What if the local profile was deleted?** Starting with 1.0.1, choose **策略管理 → 修复入口** (Policy management → Repair profile). You can also click **启动** (Start) and confirm the repair to continue. Qingzhou backs up the configuration, keeps the original port, policy ID, preferences and history, and generates a new password. The selected v2rayN node stays unchanged. Switch subscription tabs to refresh the list.

If the profile disappears while running, the affected policy stops at the next sync and reports the problem. Resolve name, port, account or ID conflicts before retrying. To discard a broken association, click **删除** (Delete) and confirm local-only removal. Switch away from the policy in v2rayN first if it is still selected.

**The profile is missing or no node works.** Switch subscription tabs and return. If necessary, restart v2rayN when a brief interruption is acceptable. Avoid creating duplicates. Check that the subscription is enabled, then open **工具 → 检查环境** (Tools → Check environment). Check whether your TUN, routing or firewall rules interfere with Xray.

**Does closing the window stop testing?** A running policy keeps working in the system tray. Double-click the tray icon to return. Stop unused policies to save data. Launch at sign-in is optional and off by default.

**How do I move to a new PC?** Use **工具 → 迁移选路偏好 → 导出** (Tools → Transfer preferences → Export). On the new PC, configure v2rayN and the subscription, create a policy in a clean copy of Qingzhou, then choose **导入** (Import). Repeat for each policy. Account details, subscriptions, ports, history and exclusions stay on the original machine.

**How do I undo setup?** Switch v2rayN to another working node, stop the policy and delete it in **策略管理** (Policy management). Disable launch at sign-in before exiting and removing the app. A complete database restore overwrites subsequent changes, so reserve it for a full rollback.

## Build from source

Install a .NET SDK and the .NET Framework 4.8 Targeting Pack on Windows x64. In PowerShell, run the first command from the extracted repository root to build the app. The last two commands build and run the offline tests.

```powershell
.\src\Build.ps1
.\src\Build.ps1 -Tests
.\build\Tests.exe unit
```

The app is `build\Qingzhou.exe`. Running it requires no SDK. The offline tests use only memory and loopback connections and require no subscription. See the [development and test guide](docs/DEVELOPMENT.md).

## Contributing

[Open an issue](https://github.com/xbd6666/v2rayN-SmartRouter/issues) or submit a pull request. Include versions, steps to reproduce, expected behavior and the actual result. Remove addresses and credentials. Include tests with changes to routing decisions.

Qingzhou is an independent community project released under the [MIT License](LICENSE). Copyright © 2026 xbd6666.
