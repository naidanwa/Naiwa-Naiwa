param(
    [Parameter(Mandatory)][string]$Iscc,
    [Parameter(Mandatory)][string]$Work,
    [Parameter(Mandatory)][string]$Output
)
$ErrorActionPreference = 'Stop'
$windows = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$repo = Split-Path -Parent $windows
if (!$IsWindows -or $env:PROCESSOR_ARCHITECTURE -ne 'AMD64') { throw 'Use PowerShell 7 on x64 Windows.' }
if (!(Test-Path -LiteralPath $Iscc -PathType Leaf) -or (Test-Path -LiteralPath $Work) -or (Test-Path -LiteralPath $Output)) { throw 'Compiler must exist and output directories must be new.' }
$null = New-Item -ItemType Directory -Path $Work,$Output
$runtime = Join-Path $Work 'original-runtime'
& node (Join-Path $windows 'tools/MakeReleaseArt.cjs') $runtime
if ($LASTEXITCODE -ne 0) { throw 'Original preview pack generation failed.' }
& node (Join-Path $PSScriptRoot 'Validate-Art.cjs') $runtime
if ($LASTEXITCODE -ne 0) { throw 'Original asset verification failed.' }
& node (Join-Path $windows 'tools/CheckReleaseArt.cjs') $runtime
if ($LASTEXITCODE -ne 0) { throw 'Artwork, frame or audio quality fixtures failed.' }
Copy-Item -LiteralPath (Join-Path $repo 'LICENSE'),(Join-Path $repo 'THIRD_PARTY_NOTICES.md') -Destination $runtime
Copy-Item -LiteralPath (Join-Path $runtime 'ART_RELEASE.json') -Destination (Join-Path $Work 'ART_RELEASE.json')
Remove-Item -LiteralPath (Join-Path $runtime 'ART_RELEASE.json')
@'
奶蛙桌宠 / Naiwa-Naidan — 0.4.0-preview
系统：原生 x64 Windows 10 / 11，需 .NET Framework 4.8 或更新版本。
这是原创新素材预览版，外观和声效可能不同于早期版本。
右键桌宠 → 通用 → 版本更新，可查看新版本或关闭自动检查。
此程序仅提醒，不会自动下载或安装。请从官方页面下载：
https://github.com/naidanwa/Naiwa-Naiwa/releases
源代码使用 MIT 许可证，请查阅 LICENSE 和 THIRD_PARTY_NOTICES.md。
'@ | Set-Content -LiteralPath (Join-Path $runtime '先看这里.txt') -Encoding utf8
$src = Join-Path $windows '源码'
$app = Join-Path $runtime '奶蛙桌宠.exe'
& (Join-Path $src 'Build.ps1') -OutputPath $app -IconPath (Join-Path $runtime '素材/naidan.ico')
if (!(Test-Path -LiteralPath "$app.config" -PathType Leaf)) { throw 'Runtime binary/config missing.' }
& $Iscc "/DRuntimePath=$runtime" "/DReleaseOutput=$Output" (Join-Path $src 'WindowsSetup.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compile failed.' }
$installer = Join-Path $Output 'Naidanwa-0.4.0-preview-Windows-x64-setup.exe'
if (!(Test-Path -LiteralPath $installer -PathType Leaf)) { throw 'Expected installer was not produced.' }
(Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash.ToLowerInvariant()
