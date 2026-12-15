param([switch]$Zip)

$ErrorActionPreference = 'Stop'
$run = Join-Path $PSScriptRoot 'demo-run'
$archive = Join-Path $PSScriptRoot 'Naiwa-Demo-Windows-x64.zip'
$project = Split-Path -Parent $PSScriptRoot
if ((Test-Path -LiteralPath $run) -or ($Zip -and (Test-Path -LiteralPath $archive))) {
    throw 'Please move the previous demo output before starting a clean build.'
}

& node (Join-Path $PSScriptRoot 'tools\MakeDemo.cjs') $run
if ($LASTEXITCODE -ne 0) { throw 'Demo generation failed. Install the dependencies as described in README.md.' }
$exe = Join-Path $run 'Naiwa-Demo.exe'
& (Join-Path $PSScriptRoot '源码\Build.ps1') -ModernPreview -OutputPath $exe
if (!(Test-Path -LiteralPath $exe -PathType Leaf) -or !(Test-Path -LiteralPath ($exe + '.config') -PathType Leaf)) {
    throw 'Missing executable or runtime configuration.'
}

foreach ($file in 'LICENSE', 'THIRD_PARTY_NOTICES.md') {
    Copy-Item -LiteralPath (Join-Path $project $file) -Destination $run
}
Write-Host "Demo ready: $exe"
if ($Zip) {
    Compress-Archive -LiteralPath $run -DestinationPath $archive
    Write-Host "Sample archive: $archive"
}
