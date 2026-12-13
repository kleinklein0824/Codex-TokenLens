# TokenLens 0.2.2 — Nightshift 夜航

TokenLens is a lightweight Windows companion for Codex. This update adds local cost estimates based on the model rates you configure.

## Highlights

- **Per-turn estimate:** see the estimated amount for the currently selected turn.
- **Session estimate:** switch to the session view to total usage across its model requests.
- **Per-model pricing:** mixed-model sessions apply each model's own rates in the selected relay or official mode.
- **Four rate categories:** input, output, cache read and cache write, with USD or CNY.
- **Currency-safe totals:** USD and CNY remain separate; no exchange rate is assumed.
- **Honest partial estimates:** missing rates and unreported token categories are listed in the amount button tooltip. Cache-write usage is counted when local logs expose the token count; providers with multiple cache lifetimes still use the one cache-write rate configured in TokenLens.
- **README preview:** the animated GIF plays inline; the full MP4 remains available as a download.
- **Settings compatibility:** existing 0.2.1 price and preference files remain in use.

## Cost formula

```text
(input − cache read − cache write) × input rate
+ cache read × cache-read rate
+ cache write × cache-write rate
+ output × output rate
```

Rates are per 1,000,000 tokens. These local estimates exclude provider multipliers, subscription discounts, taxes and billing adjustments. The cache-difference figure remains separate and is not the total cost.

## Install

In Codex, add `kleinklein0824/Codex-TokenLens` under **Plugins → Add marketplace**, then install or update **TokenLens 0.2.2** (`token-lens-021`). Review and enable its hooks under **Settings → Hooks** once. After that approval, new or resumed sessions start the companion by default.

For standalone use, download `TokenLens-0.2.2-windows.zip`, extract the folder on Windows 10/11 with .NET Framework 4.8, then run `TokenLens.exe` or `Start.cmd`.

## 中文摘要

0.2.2 新增本轮与会话费用估算。程序按日志中的模型用量，使用用户为各模型设置的输入、输出、缓存读取和缓存写入单价计算；混合模型逐个套用对应价格，人民币和美元分开展示。缺少价格或缓存写入用量未上报时会标为部分估算。原有 0.2.1 设置路径保持不变，已保存的单价会继续使用。README 改用自动播放的 GIF 预览，并保留完整 MP4 下载。
