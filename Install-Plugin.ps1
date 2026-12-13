param([switch]$SkipLaunch)
$ErrorActionPreference = 'Stop'
$cli = Get-Command codex.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Source
if (-not $cli) {
    $package = Get-AppxPackage -Name OpenAI.Codex | Select-Object -First 1
    if ($package) { $cli = Join-Path $package.InstallLocation 'app\resources\codex.exe' }
}
if (-not $cli -or -not (Test-Path -LiteralPath $cli)) { throw 'Codex CLI was not found. Start.cmd works without the optional plugin.' }
# Bundle a known companion with the optional local plugin before the CLI snapshots it.
$exe = Join-Path $PSScriptRoot 'TokenLens.exe'
if (-not (Test-Path -LiteralPath $exe)) { & (Join-Path $PSScriptRoot 'plugins\token-lens\build.ps1') -Output $exe }
Copy-Item -LiteralPath $exe -Destination (Join-Path $PSScriptRoot 'plugins\token-lens\TokenLens.exe') -Force
& $cli plugin marketplace add $PSScriptRoot
if ($LASTEXITCODE -ne 0) { throw 'Could not register the local marketplace.' }
& $cli plugin add token-lens-021@token-lens-021
if ($LASTEXITCODE -ne 0) { throw 'Could not install the session tracking plugin.' }
Write-Host 'Review the TokenLens 0.2.1 hooks in Codex Settings > Hooks to enable session tracking.'
if (-not $SkipLaunch) { & (Join-Path $PSScriptRoot 'Start.cmd') }
