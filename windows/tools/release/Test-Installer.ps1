param([Parameter(Mandatory)][string]$Installer,[Parameter(Mandatory)][string]$ExpectedSha256,[Parameter(Mandatory)][string]$Work)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:RUNNER_OS -ne 'Windows' -or $env:RUNNER_ARCH -ne 'X64') { throw 'Use only a disposable GitHub-hosted Windows x64 runner.' }
if ($ExpectedSha256 -cnotmatch '^[a-f0-9]{64}$' -or (Get-FileHash -LiteralPath $Installer -Algorithm SHA256).Hash -ne $ExpectedSha256) { throw 'Candidate hash mismatch.' }
if (Test-Path -LiteralPath $Work) { throw 'Test directory must not exist.' }
$null = New-Item -ItemType Directory -Path $Work
$profilePath = Join-Path $env:LOCALAPPDATA 'NaidanDesktopPet'
$appId = '{C83B0E31-8CCE-4528-AA48-B65CD48D4DA6}_is1'
$reg = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$appId"
$systemReg = @("HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$appId","HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\$appId")
$desk = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) '奶蛙桌宠.lnk'
$menu = Join-Path ([Environment]::GetFolderPath('Programs')) '奶蛙桌宠\奶蛙桌宠.lnk'
$defaultDir = Join-Path $env:LOCALAPPDATA 'Programs\NaidanDesktopPet'
if ((@($profilePath,$reg,$desk,$menu,$defaultDir) + $systemReg) | Where-Object { Test-Path -LiteralPath $_ }) { throw 'Unexpected stale app or profile; refusing to touch it.' }
$setup = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART')
$ws = New-Object -ComObject WScript.Shell
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class NaiwaSmokeWindow {
    private delegate bool Check(IntPtr hwnd, IntPtr state);
    [DllImport("user32.dll")] private static extern bool EnumWindows(Check fn, IntPtr state);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd,StringBuilder text,int length);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
    public static IntPtr Find(int target,string title) {
        var found=IntPtr.Zero;
        EnumWindows((h,s) => {
            uint pid; GetWindowThreadProcessId(h,out pid);
            if (pid != (uint)target || !IsWindowVisible(h)) return true;
            var text=new StringBuilder(128); GetWindowText(h,text,text.Capacity);
            if (text.ToString()!=title) return true;
            found=h;
            return false;
        },IntPtr.Zero);
        return found;
    }
    public static bool Close(IntPtr hwnd) { return PostMessage(hwnd,0x0010,IntPtr.Zero,IntPtr.Zero); }
}
'@
function Run-Setup([string]$File,[string[]]$Arguments) {
    $p = Start-Process -FilePath $File -ArgumentList $Arguments -PassThru
    if (!$p.WaitForExit(120000)) { $p.Kill(); throw "Installer timed out: $File" }
    if ($p.ExitCode -ne 0) { throw "Installer failed ($($p.ExitCode)): $File" }
}
function Verify-Install([string]$InstallDir) {
    $record = Get-ItemProperty -LiteralPath $reg
    if ($record.DisplayVersion -ne '0.4.0-preview' -or $record.InstallLocation.TrimEnd('\') -ne $InstallDir) { throw 'Wrong registration or install directory.' }
    if ($systemReg | Where-Object { Test-Path -LiteralPath $_ }) { throw 'Unexpected machine-wide installation.' }
    $app = Join-Path $InstallDir '奶蛙桌宠.exe'
    foreach ($name in @('奶蛙桌宠.exe','奶蛙桌宠.exe.config','LICENSE','THIRD_PARTY_NOTICES.md','先看这里.txt','素材\body-standard.png')) {
        if (!(Test-Path -LiteralPath (Join-Path $InstallDir $name) -PathType Leaf)) { throw "Missing installed file: $name" }
    }
    foreach ($link in @($desk,$menu)) {
        if (!(Test-Path -LiteralPath $link -PathType Leaf) -or $ws.CreateShortcut($link).TargetPath -ne $app) { throw "Bad shortcut: $link" }
    }
    $ps = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    & $ps -NoProfile -NonInteractive -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Verify-Version.ps1') $app | Write-Host
    if ($LASTEXITCODE -ne 0) { throw 'Installed version verification failed.' }
    return $app
}
function Verify-Launch([string]$App,[bool]$WithPanel) {
    $p=$null
    try {
        if ($WithPanel) { $p=Start-Process -PassThru -FilePath $App -WorkingDirectory (Split-Path -Parent $App) -ArgumentList '--settings' }
        else { Start-Process -FilePath $desk }
        $limit=[DateTime]::UtcNow.AddSeconds(25)
        $pet=[IntPtr]::Zero
        $panel=[IntPtr]::Zero
        do {
            Start-Sleep -Milliseconds 250
            if (!$p) { $p=Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $App } | Select-Object -First 1 }
            if (!$p) { continue }
            if ($p.HasExited) { throw "Pet exited unexpectedly: $($p.ExitCode)" }
            $pet=[NaiwaSmokeWindow]::Find($p.Id,'奶蛙桌宠')
            if ($WithPanel) { $panel=[NaiwaSmokeWindow]::Find($p.Id,'奶蛙桌宠控制面板') }
        } until ([DateTime]::UtcNow -gt $limit -or ($pet -ne [IntPtr]::Zero -and (!$WithPanel -or $panel -ne [IntPtr]::Zero)))
        if ($pet -eq [IntPtr]::Zero -or ($WithPanel -and $panel -eq [IntPtr]::Zero)) { throw 'Expected WPF window not visible.' }
        if (![NaiwaSmokeWindow]::Close($pet) -or !$p.WaitForExit(12000) -or $p.ExitCode -ne 0) { throw 'Pet could not close cleanly.' }
    } finally { if ($p -and !$p.HasExited) { $p.Kill() } }
}
function Run-Uninstall([string]$Dir,[string]$Name) {
    $uninstaller = Join-Path $Dir 'unins000.exe'
    if ((Get-ItemProperty -LiteralPath $reg).UninstallString.Trim('"') -ne $uninstaller) { throw 'Unexpected uninstall path.' }
    Run-Setup $uninstaller ($setup + ('/LOG="{0}\{1}.log"' -f $Work,$Name))
    if (@($reg,$desk,$menu,(Join-Path $Dir '奶蛙桌宠.exe')) | Where-Object { Test-Path -LiteralPath $_ }) { throw 'Application or links left after uninstall.' }
}
function Get-ProfileHashes([string]$Folder) {
    $hashes=@{}
    Get-ChildItem -LiteralPath $Folder -File | ForEach-Object { $hashes[$_.Name]=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
    return $hashes
}
function Compare-Profile([hashtable]$Before) {
    $now=Get-ProfileHashes $profilePath
    foreach ($name in $Before.Keys) { if ($Before[$name] -ne $now[$name]) { throw "Installer changed profile: $name" } }
}
$fresh=Join-Path $Work 'install-fresh'
Run-Setup $Installer ($setup + ('/DIR="{0}"' -f $fresh) + '/TASKS=desktopicon' + ('/LOG="{0}\fresh.log"' -f $Work))
Verify-Launch (Verify-Install $fresh) $false
Run-Uninstall $fresh 'fresh-uninstall'
if (!(Test-Path -LiteralPath (Join-Path $profilePath 'position.txt') -PathType Leaf)) { throw 'Missing fresh launch settings after uninstall.' }
Move-Item -LiteralPath $profilePath -Destination (Join-Path $Work 'fresh-profile')
$oldName='Naidanwa-0.2.0-preview-Windows-x64-setup.exe'
$old=Join-Path $Work $oldName
Invoke-WebRequest -Uri "https://github.com/naidanwa/Naiwa-Naiwa/releases/download/v0.2.0-preview/$oldName" -MaximumRedirection 3 -MaximumRetryCount 1 -TimeoutSec 50 -OutFile $old
if ((Get-FileHash -LiteralPath $old -Algorithm SHA256).Hash -ne '5cf735bb5d2e827b65404e66ce9233adbeb7e637ce00e194a9fba50c266f742f') { throw 'Previous installer hash mismatch; refusing to run it.' }
$upgrade=Join-Path $Work 'install-upgrade'
Run-Setup $old ($setup + ('/DIR="{0}"' -f $upgrade) + '/TASKS=desktopicon' + ('/LOG="{0}\old.log"' -f $Work))
$legacy=Get-ItemProperty -LiteralPath $reg
if ($legacy.DisplayVersion -ne '0.2.0-preview' -or $legacy.InstallLocation.TrimEnd('\') -ne $upgrade) { throw 'Legacy AppId, per-user scope or version not confirmed.' }
$fixture=Join-Path $Work 'profile-fixture'
$null=New-Item -ItemType Directory -Path $fixture
[string[]]$settings=@('65','95','280','0','frog','0','1','0','0','0','0.75','1','1','none','original','33','41','0','0','0')
$settings | Set-Content -LiteralPath (Join-Path $fixture 'position.txt') -Encoding utf8NoBOM
@((Get-Date -Format 'yyyyMMdd'),'8','125','75','26') | Set-Content -LiteralPath (Join-Path $fixture 'position.companion') -Encoding utf8NoBOM
'off' | Set-Content -LiteralPath (Join-Path $fixture 'position.updates') -Encoding utf8NoBOM
if (Test-Path -LiteralPath $profilePath) { throw 'Old installer unexpectedly created a profile.' }
Copy-Item -LiteralPath $fixture -Destination $profilePath -Recurse
$before=Get-ProfileHashes $fixture
# Deliberately omit /DIR and /TASKS to check that installer settings are reused.
Run-Setup $Installer ($setup + ('/LOG="{0}\upgrade.log"' -f $Work))
Compare-Profile $before
if ((Get-ItemProperty -LiteralPath $reg).UninstallString -ne $legacy.UninstallString -or (Test-Path -LiteralPath $defaultDir)) { throw 'Upgrade created a second install or changed uninstaller.' }
Verify-Launch (Verify-Install $upgrade) $true
$after=Get-Content -LiteralPath (Join-Path $profilePath 'position.txt')
foreach ($i in 3,4,5,6,7,8,9,10,11,12,15,16,17,18,19) { if ($after[$i] -cne $settings[$i]) { throw "App changed user setting at position $i" } }
$journal=Get-Content -LiteralPath (Join-Path $profilePath 'position.companion')
if ($journal[1] -ne '8' -or $journal[3] -ne '75' -or $journal[4] -ne '26') { throw 'Journal totals lost.' }
if ((Get-ProfileHashes $profilePath)['position.updates'] -ne $before['position.updates']) { throw 'Update opt-out changed.' }
$beforeUninstall=Get-ProfileHashes $profilePath
Run-Uninstall $upgrade 'upgrade-uninstall'
Compare-Profile $beforeUninstall
if ((Get-FileHash -LiteralPath $Installer -Algorithm SHA256).Hash -ne $ExpectedSha256) { throw 'Candidate changed during testing.' }
Write-Output 'Passed install, shortcut, launch, same-AppId upgrade, panel startup, profile preservation and uninstall.'
