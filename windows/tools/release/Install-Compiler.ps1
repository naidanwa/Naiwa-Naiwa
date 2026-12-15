param([Parameter(Mandatory)][string]$Path)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:RUNNER_OS -ne 'Windows' -or $env:RUNNER_ARCH -ne 'X64') { throw 'Compiler installation is permitted only on a disposable GitHub-hosted Windows x64 runner.' }
$expected = 'a549929319f9120716677c685535ca4671e4b937b5fdc87e2585f32d8eb30e8c'
$tool = Join-Path $env:RUNNER_TEMP 'innosetup-6.7.4.exe'
$download = 'https://github.com/jrsoftware/issrc/releases/download/is-6_7_4/innosetup-6.7.4.exe'
Invoke-WebRequest -Uri $download -MaximumRedirection 3 -MaximumRetryCount 1 -TimeoutSec 45 -OutFile $tool
if ((Get-FileHash -LiteralPath $tool -Algorithm SHA256).Hash -ne $expected) { throw 'Inno Setup compiler hash mismatch; refusing to run.' }
if (Test-Path -LiteralPath $Path) { throw 'Compiler target must not exist.' }
$p = Start-Process -FilePath $tool -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/CURRENTUSER',"/DIR=`"$Path`"" -PassThru
if (!$p.WaitForExit(90000)) { $p.Kill(); throw 'Compiler installer timed out.' }
if ($p.ExitCode -ne 0 -or !(Test-Path -LiteralPath (Join-Path $Path 'ISCC.exe') -PathType Leaf)) { throw "Inno setup installer failed: $($p.ExitCode)" }
