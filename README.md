# TokenLens 0.2.2 · Nightshift 夜航

**A quiet Windows companion for Codex. See token usage, context, cache, estimated cost and performance without leaving your session.**
**面向 Codex 的 Windows 本地用量面板，在当前会话旁查看 Token、上下文、缓存、预估费用与性能。**

[![MIT License](https://img.shields.io/badge/license-MIT-7f6bea.svg)](LICENSE)
[![Windows 10/11](https://img.shields.io/badge/platform-Windows%2010%2F11-168b9a.svg)](#requirements--requirements)
[![Codex plugin](https://img.shields.io/badge/Codex-plugin-7f6bea.svg)](#install-from-codex--从-codex-安装)

The demo preview below **plays automatically in GitHub's README**, so no click is needed. GitHub shows an MP4 committed to the repository as a file page with raw/download controls instead of an inline player; the preview is therefore an animated GIF. [Open or download the full MP4 demo](docs/tokenlens-demo-0.2.1.mp4).

![TokenLens animated demo preview](docs/demo-preview.gif)

[Release notes](docs/RELEASE_v0.2.2.md) · [中文说明](#中文说明)

## At a glance

- A small floating lens sits beside the Codex composer and opens a detailed dashboard.
- Track context, input, output, reasoning, cache hit rate, throughput, first-token latency and request duration.
- Save **input, output, cache-read and cache-write prices** per model and mode, in USD or CNY.
- See an estimated amount for the **current turn** or the **whole session**. Multi-model sessions use each model's own saved rate; mixed currencies remain separate.
- Follow the active local session with optional Codex hooks; pin a session or keep the panel visible.
- Read Codex session data locally. TokenLens does not send telemetry to a TokenLens server.

> Cost figures are estimates based on locally reported token counts and rates you enter. If a rate is missing or Codex does not report cache-write usage, TokenLens marks the result as partial. Preview images use synthetic sample data. TokenLens is an independent community project and is not affiliated with or endorsed by OpenAI.

## Screenshots

| Relay mode · 中转模式 | Model pricing · 四项模型单价（官方模式截图） |
|:--:|:--:|
| ![TokenLens relay dashboard](docs/relay.png) | ![Input, output, cache read and cache write pricing](docs/pricing.png) |

| Settings · 设置 | Light theme · 浅色主题 |
|:--:|:--:|
| ![TokenLens settings](docs/settings.png) | ![TokenLens light theme](docs/preview-light.png) |

[Full dashboard comparison](docs/preview.png) · [Official quota view](docs/official.png) · [Compact layout](docs/official-125.png) · [Waiting state](docs/waiting.png)

## Install from Codex · 从 Codex 安装

### Add the marketplace

In Codex, open **Plugins → Add marketplace** and add:

```text
kleinklein0824/Codex-TokenLens
```

Then install and enable **TokenLens 0.2.2** (`token-lens-021`). If your Codex build does not show the repository marketplace picker, use the CLI:

```powershell
codex plugin marketplace add kleinklein0824/Codex-TokenLens --sparse .agents/plugins
codex plugin add token-lens-021@token-lens-021
```

Restart Codex after installing so it loads the plugin manifest and hooks.

### Review the hooks once

TokenLens uses `SessionStart` and `UserPromptSubmit` hooks to follow the active conversation and start its Windows companion. Open **Settings → Hooks**, review these events, and trust/enable them. Codex requires this review; installing the plugin alone does not authorize a hook to run.

After the hooks are enabled, a new or resumed Codex session starts TokenLens automatically by default. A blank Codex window that has not opened or resumed a session may not emit `SessionStart`. You can turn automatic startup off in the TokenLens settings.

## Run without the plugin

Download the Windows ZIP from the [GitHub Releases page](https://github.com/kleinklein0824/Codex-TokenLens/releases), extract the complete folder to a location you will keep, then run `TokenLens.exe` or `Start.cmd`. The source checkout can build the companion with `Build.cmd` when .NET Framework 4.8 is installed. `Open-Panel.cmd` opens the dashboard; `Exit.cmd` closes TokenLens.

## What the dashboard shows

- **Context:** used and remaining context, compression count and estimated window fill.
- **Token usage:** input, output, reasoning, cached input and cache hit rate.
- **Performance:** average output TPS for the current turn, first-token latency, duration and a recent request trace.
- **Estimated cost:** switch between the current turn and the session total. Token usage is grouped by model, then priced with that model's rates for the selected relay or official mode. USD and CNY totals are kept separate.
- **Official limits:** the latest five-hour and weekly quota snapshots found in local Codex logs. A proxy may not provide these fields.
- **Session selection:** follow the most recently active session, or pin one of the recent main sessions.

### Model pricing and cost estimates

Enter rates per **1,000,000 tokens**. The estimate uses:

```text
(input tokens − cache-read tokens − cache-write tokens) × input rate
+ cache-read tokens × cache-read rate
+ cache-write tokens × cache-write rate
+ output tokens × output rate
```

Rates are stored separately for each model and mode. When a rate is missing, or the local log does not report a token category needed for the calculation, the dashboard shows an approximate amount and lists the missing data in the amount button's tooltip. This makes cache-write charges partial when Codex does not include cache-write token counts. The cache-write field accepts one rate. If a provider bills different cache lifetimes at different rates, enter the rate that matches your setup; TokenLens combines reported write-token counts and does not split the estimate by lifetime. The estimate does not include provider multipliers, subscription discounts, taxes or billing adjustments.

The cache-difference figure remains a separate comparison of cache-read and regular input prices; it is not the total cost.

## Requirements · 系统要求

- Windows 10 or Windows 11.
- .NET Framework 4.8 for the desktop companion and first-run source build.
- A supported Codex desktop installation for composer placement and optional session hooks. Composer positioning follows the current Codex editor layout; use `Open-Panel.cmd` if the lens is not visible.

## Privacy · 本地数据

TokenLens reads local files under `%CODEX_HOME%\sessions` or `%USERPROFILE%\.codex\sessions`, and keeps preferences under `%LOCALAPPDATA%\TokenLens-0.2.1` to preserve existing 0.2.1 model rates and settings. Session logs can contain conversation and tool content; TokenLens parses the local files on your PC and does not upload them to a TokenLens service. Review the hook scripts in `plugins/token-lens/hooks/` before enabling them.

## Uninstall

1. Exit TokenLens from its settings or run `Exit.cmd`.
2. In Codex, disable/remove `token-lens-021` and remove the `token-lens-021` marketplace if you no longer need it.
3. Delete the extracted folder and, if desired, `%LOCALAPPDATA%\TokenLens-0.2.1`. Do not delete your Codex `sessions` folder unless you intend to remove your Codex history.

## Build from source

```powershell
.\Build.cmd
```

The application is built with C# 5, WPF and the .NET Framework compiler. The animated README preview is generated from the MP4 with FFmpeg. The full 0.2.1 demo is included as a short product overview.

## 中文说明

TokenLens 是独立社区项目，为 Codex 提供 Windows 桌面伴随面板。它在本机读取会话日志，展示上下文、输入/输出/推理 Token、缓存命中、平均 TPS、首字延迟和请求耗时。

### 安装与自动启动

在 Codex 的 **Plugins → Add marketplace** 添加 `kleinklein0824/Codex-TokenLens`，安装并启用 **TokenLens 0.2.2**。然后到 **Settings → Hooks** 审阅并信任 `SessionStart` 与 `UserPromptSubmit`。这是 Codex 要求的一次性安全确认；完成后，新建或恢复会话时会默认启动 TokenLens。仅打开尚未开始会话的空白窗口时，Codex 不一定会发出启动事件。插件设置中可以关闭自动启动。

### 本轮与会话费用

中转或官方模式下，可按模型分别填写输入、输出、缓存读取和缓存写入单价。TokenLens 根据本地日志里的每模型 Token 用量计算本轮金额；切换到“会话”后会按本会话各模型用量和各自单价汇总。美元和人民币分开显示，不做汇率换算。单价缺失或日志未上报所需 Token 类别时，显示部分估算，并可在金额提示中查看缺失项。费用是本地估算，不代表供应商最终账单；缓存写入用量未上报时不会计入精确缓存写入费用。

价格按**每百万 Token**填写，缓存差额仍单独对比输入价与缓存读取价，不等于总费用。

README 的演示预览会自动播放；完整 MP4 可从上方链接打开或下载。

## License

MIT. See [LICENSE](LICENSE).
