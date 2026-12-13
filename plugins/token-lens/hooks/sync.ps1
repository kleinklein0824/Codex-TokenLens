# TokenLens plugin entry point. Hooks run only after the user enables/trusts them in Codex.
$ErrorActionPreference = 'Stop'
try {
    $record = [Console]::In.ReadToEnd() | ConvertFrom-Json
    $id = [Guid]::Empty
    $leaf = [IO.Path]::GetFileName([string]$record.transcript_path)
    if ($leaf -match '([a-fA-F0-9-]{36})\.jsonl$') { $value = $Matches[1] } else { $value = [string]$record.session_id }
    if (-not [Guid]::TryParse($value, [ref]$id)) { return }

    $store = Join-Path $env:LOCALAPPDATA 'TokenLens-0.2.1'
    [IO.Directory]::CreateDirectory($store) | Out-Null
    [IO.File]::WriteAllText((Join-Path $store 'follow.txt'),$id.ToString())
    if ($record.hook_event_name -ne 'SessionStart') { return }

    # A saved false value is an explicit opt-out. Missing settings use the enabled default.
    $settings = Join-Path $store 'settings.json'
    if (Test-Path -LiteralPath $settings -PathType Leaf) {
        $prefs = Get-Content -LiteralPath $settings -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($prefs.StartOnSession -is [bool] -and -not $prefs.StartOnSession) { return }
    }

    $plugin = Split-Path -Parent $PSScriptRoot
    $exe = Join-Path $store 'TokenLens.exe'
    if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
        # Marketplace installs contain source files, so compile once on first use.
        & (Join-Path $plugin 'build.ps1') -Output $exe
        if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { return }
    }
    Start-Process -FilePath $exe -ArgumentList @('--session-start','--data',('"' + $store + '"')) -WindowStyle Hidden
} catch { return }
