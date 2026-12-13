param([string] $OutDir = (Join-Path $PSScriptRoot '..\bin\test'), [string] $Transcript, [switch] $Layout)
$ErrorActionPreference='Stop'
[IO.Directory]::CreateDirectory($OutDir) | Out-Null
$exe=Join-Path $OutDir 'Tests.exe'
& (Join-Path $PSScriptRoot '..\plugins\token-lens\build.ps1') -Output $exe -TestSource (Join-Path $PSScriptRoot 'Tests.cs')
if ($Transcript) { & $exe $OutDir $Transcript } else { & $exe $OutDir }
if ($LASTEXITCODE -ne 0) { throw 'TokenLens tests failed' }
if ($Layout) {
    $layoutExe = Join-Path $OutDir 'Layout.exe'
    & (Join-Path $PSScriptRoot '..\plugins\token-lens\build.ps1') -Output $layoutExe -TestSource (Join-Path $PSScriptRoot 'Layout.cs')
    & $layoutExe
    if ($LASTEXITCODE -ne 0) { throw 'TokenLens accessibility layout test failed' }
}
