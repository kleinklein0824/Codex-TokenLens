# TokenLens 0.2.1 — Nightshift 夜航

TokenLens is a lightweight Windows companion for Codex. This release refreshes the dashboard, adds a settings page and optional session hooks, and keeps the experience in a standalone desktop window.

## Highlights

- **Four model price fields:** configure input, output, cache-read and cache-write rates per model and mode, in USD or CNY.
- **Cache-difference estimate:** compare cache-read pricing with normal input pricing; a higher cache-read rate is shown as additional cost.
- **Session following:** optional `SessionStart` and `UserPromptSubmit` hooks keep the dashboard aligned with the active conversation.
- **Session startup:** after the user reviews and enables the hooks in Codex, the companion starts automatically on a new or resumed session by default.
- **Telemetry dashboard:** context, input/output/reasoning tokens, cache hit rate, average TPS, first-token latency, duration and recent output trace.
- **Desktop controls:** composer lens, pinning, light/dark theme, session selection and explicit exit controls.

## Install

Add `kleinklein0824/Codex-TokenLens` from **Codex → Plugins → Add marketplace**, install `token-lens-021`, then review and enable the TokenLens hooks in **Settings → Hooks**. Codex requires the user to trust hooks before they run. See the repository README for the CLI fallback and manual desktop setup.

For standalone use, download `TokenLens-0.2.1-windows.zip`, extract the full folder on Windows 10/11 with .NET Framework 4.8, and run `TokenLens.exe` or `Start.cmd`.

## Notes

- Windows desktop companion; composer positioning depends on the current Codex UI layout.
- The cache-difference figure requires input and cache-read prices. Output and cache-write prices are stored but are not included in a total cost calculation yet.
- Quota values are displayed only when local Codex logs contain quota snapshots.
- Preview screenshots use synthetic sample data.

## 中文摘要

0.2.1 夜航版新增四项模型价格设置（输入、输出、缓存读取、缓存写入），完善设置页和会话跟随 Hook，并默认在 Codex 新建或恢复会话时启动桌面面板。首次安装后，需在 Codex 的 Hooks 设置中审阅并信任 TokenLens Hook。缓存差额目前仅基于输入价和缓存读取价估算；输出和缓存写入价先保存，暂不纳入总费用。详情见 README。