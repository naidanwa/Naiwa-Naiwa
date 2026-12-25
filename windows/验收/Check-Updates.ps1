# Run only on a disposable Windows x64 CI runner with a generated DEMO.txt asset set.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$demo = Join-Path $root 'demo-run'
if (!(Test-Path -LiteralPath (Join-Path $demo 'DEMO.txt'))) { throw 'First generate the sample resource set.' }
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $fw 'csc.exe'
$src = Join-Path $root '源码'
$test = Join-Path $PSScriptRoot 'CheckUpdates.cs'
$logic = Join-Path $demo 'CheckUpdates.exe'
$panel = Join-Path $demo 'CheckPanel.exe'
$refs = @('/nologo','/platform:x64','/target:exe','/reference:System.Runtime.Serialization.dll','/reference:System.Xml.dll')
& $compiler @refs "/out:$logic" "$src\ReleaseFeed.cs" "$src\UpdateSession.cs" $test
if ($LASTEXITCODE -ne 0) { throw 'Update fixture build failed' }
& $logic (Join-Path $env:TEMP ('CheckUpdates-' + [guid]::NewGuid().ToString('N')))
if ($LASTEXITCODE -ne 0) { throw 'Offline fixtures failed' }
$refs += @("/reference:$fw\WPF\WindowsBase.dll","/reference:$fw\WPF\PresentationCore.dll",
    "/reference:$fw\WPF\PresentationFramework.dll","/reference:$fw\WPF\UIAutomationClient.dll",
    "/reference:$fw\WPF\UIAutomationTypes.dll",'/reference:System.Xaml.dll',
    '/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll',
    '/reference:System.IO.Compression.dll','/reference:System.IO.Compression.FileSystem.dll','/reference:System.Xml.Linq.dll',
    '/define:COMPANION_PREVIEW,COMPANION_QA,MODERN_PREVIEW','/main:CheckUpdateWindow')
$inputs = @(Get-ChildItem -LiteralPath $src -File -Filter '*.cs' | ForEach-Object { $_.FullName })
& $compiler @refs "/out:$panel" "/win32manifest:$src\WindowsModern.manifest" @inputs $test "$PSScriptRoot\CheckUpdateWindow.cs"
if ($LASTEXITCODE -ne 0) { throw 'Control-panel harness build failed' }
Copy-Item -LiteralPath "$src\WindowsModern.config" -Destination "$panel.config"
& $panel
if ($LASTEXITCODE -ne 0) { throw 'Offscreen control-panel test failed' }

