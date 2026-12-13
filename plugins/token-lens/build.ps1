param([string] $Output = (Join-Path $PSScriptRoot 'TokenLens.exe'), [string] $TestSource)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$fx = Split-Path $compiler
$arguments = @('/nologo', '/optimize+', '/warn:4', '/codepage:65001', '/langversion:5', '/utf8output', "/out:$Output", "/win32manifest:$PSScriptRoot\app.manifest", "/win32icon:$PSScriptRoot\assets\lens.ico")
foreach ($lib in 'PresentationCore','PresentationFramework','WindowsBase','UIAutomationClient','UIAutomationTypes','UIAutomationProvider') { $arguments += "/r:$fx\WPF\$lib.dll" }
foreach ($lib in 'System.Xaml','System.Web.Extensions','System.Core','System.Xml') { $arguments += "/r:$fx\$lib.dll" }
foreach ($file in Get-ChildItem -LiteralPath "$PSScriptRoot\src\UI" -Filter '*.xaml' -File) { $arguments += "/resource:$($file.FullName),$($file.Name)" }
$arguments += "/resource:$PSScriptRoot\assets\lens.png,lens.png"
$sources = (Get-ChildItem -LiteralPath "$PSScriptRoot\src" -Recurse -Filter '*.cs' -File).FullName
if ($TestSource) { $arguments += '/target:exe', '/main:TokenLens.Tests', $TestSource } else { $arguments += '/target:winexe', '/main:TokenLens.Program' }
& $compiler @arguments @sources
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }
