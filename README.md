# TokenLens 0.2.1 · Nightshift 夜航

**A quiet Windows companion for Codex. See token usage, context, cache and performance without leaving your session.**
**面向 Codex 的 Windows 本地用量面板，在当前会话旁查看 Token、上下文、缓存与性能。**

[![MIT License](https://img.shields.io/badge/license-MIT-7f6bea.svg)](LICENSE)
[![Windows 10/11](https://img.shields.io/badge/platform-Windows%2010%2F11-168b9a.svg)](#requirements--requirements)
[![Codex plugin](https://img.shields.io/badge/Codex-plugin-7f6bea.svg)](#install-from-codex--从-codex-安装)

[![Watch the TokenLens demo](docs/demo-poster.png)](docs/tokenlens-demo-0.2.1.mp4)

**▶ [Watch the 25-second demo](docs/tokenlens-demo-0.2.1.mp4)** · [Release notes](docs/RELEASE_v0.2.1.md) · [中文说明](#中文说明)

## At a glance

- A small floating lens sits beside the Codex composer and opens a detailed dashboard.
- Track context, input, output, reasoning, cache hit rate, throughput, first-token latency and request duration.
- Save **input, output, cache-read and cache-write prices** per model and mode, in USD or CNY.
- Follow the active local session with optional Codex hooks; pin a session or keep the panel visible.
- Read Codex session data locally. TokenLens does not send telemetry to a TokenLens server.

> Preview images use synthetic sample data. TokenLens is an independent community project and is not affiliated with or endorsed by OpenAI.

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

Then install and enable **TokenLens 0.2.1** (`token-lens-021`). If your Codex build does not show the repository marketplace picker, use the CLI:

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
- **Official limits:** the latest five-hour and weekly quota snapshots found in local Codex logs. A proxy may not provide these fields.
- **Session selection:** follow the most recently active session, or pin one of the recent main sessions.

### Model pricing

Enter prices per **1,000,000 tokens**. The four nullable prices are stored separately for each model and mode (relay or official); leave a field blank when the provider does not publish that rate. USD and CNY are supported.

The current cache-difference figure uses only cache-read tokens and the input/cache-read prices. It shows additional cost when cache reads are more expensive than normal input. Output and cache-write prices are saved for reference but are not yet included in a total cost estimate. Multipliers, subscription discounts and provider-specific billing adjustments are also outside the estimate.

## Requirements · 系统要求

- Windows 10 or Windows 11.
- .NET Framework 4.8 for the desktop companion and first-run source build.
- A supported Codex desktop installation for composer positioning and Codex hooks. The dashboard can still be opened manually if the composer anchor is unavailable.

The composer lens uses Windows UI Automation and adapts to the current Codex editor layout. A Codex update may change that layout. Use `Open-Panel.cmd` if the lens is not visible.

## Privacy · 本地数据

TokenLens reads local files under `%CODEX_HOME%\sessions` or `%USERPROFILE%\.codex\sessions`, and keeps preferences under `%LOCALAPPDATA%\TokenLens-0.2.1`. Session logs can contain conversation and tool content; TokenLens parses the local files on your PC and does not upload them to a TokenLens service. Review the hook scripts in `plugins/token-lens/hooks/` before enabling them.

## Uninstall

1. Exit TokenLens from its settings or run `Exit.cmd`.
2. In Codex, disable/remove `token-lens-021` and remove the `token-lens-021` marketplace if you no longer need it.
3. Delete the extracted folder and, if desired, `%LOCALAPPDATA%\TokenLens-0.2.1`. Do not delete your Codex `sessions` folder unless you intend to remove your Codex history.

## Build from source

```powershell
.\Build.cmd
.\tests\run.ps1
```

The application is built with C# 5, WPF and the .NET Framework compiler. To regenerate the demo video, install Python 3 with Pillow and FFmpeg, then run:

```powershell
python .\tools\render_demo.py
```

## 中文说明

TokenLens 是独立社区项目，为 Codex 提供 Windows 桌面伴随面板。它在本机读取会话日志，展示上下文、输入/输出/推理 Token、缓存命中、平均 TPS、首字延迟和请求耗时。

### 安装与自动启动

在 Codex 的 **Plugins → Add marketplace** 添加 `kleinklein0824/Codex-TokenLens`，安装并启用 **TokenLens 0.2.1**。然后到 **Settings → Hooks** 审阅并信任 `SessionStart` 与 `UserPromptSubmit`。这是 Codex 要求的一次性安全确认；完成后，新建或恢复会话时会默认启动 TokenLens。仅打开尚未开始会话的空白窗口时，Codex 不一定会发出启动事件。插件设置中可以关闭自动启动。

也可使用上方 PowerShell 命令安装。若只想运行桌面面板，可从 Releases 下载 Windows ZIP，解压后运行 `TokenLens.exe` 或 `Start.cmd`。

### 价格与隐私

每百万 Token 可分别设置输入、输出、缓存读取和缓存写入价格，支持美元与人民币，并按模型、模式保存。当前缓存差额只用缓存读取量与输入/缓存读取单价计算；输出价和缓存写入价暂时只保存，不计入总费用。

会话日志可能包含对话和工具内容。TokenLens 只在本机读取 `%CODEX_HOME%\sessions` 或 `%USERPROFILE%\.codex\sessions`，不上传到 TokenLens 服务。启用 Hook 前可先阅读 `plugins/token-lens/hooks/` 中的脚本。

## License

MIT. See [LICENSE](LICENSE).
