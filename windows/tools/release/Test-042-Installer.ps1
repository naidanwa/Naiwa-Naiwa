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
$desktopDirs = @('DesktopDirectory','CommonDesktopDirectory') | ForEach-Object { [Environment]::GetFolderPath($_) } | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -Unique
$menuDirs = @('Programs','CommonPrograms') | ForEach-Object { [Environment]::GetFolderPath($_) } | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -Unique
if (!$desktopDirs -or !$menuDirs) { throw 'Runner shell folders are missing.' }
$oldDesktop=@(Get-ChildItem -LiteralPath $desktopDirs -Filter '*.lnk' -File | ForEach-Object FullName)
$oldMenu=@(Get-ChildItem -LiteralPath $menuDirs -Filter '*.lnk' -File -Recurse | ForEach-Object FullName)
$defaultDir = Join-Path $env:LOCALAPPDATA 'Programs\NaidanDesktopPet'
if ((@($profilePath,$reg,$defaultDir) + $systemReg) | Where-Object { Test-Path -LiteralPath $_ }) { throw 'Unexpected stale app or profile; refusing to touch it.' }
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
    [DllImport("user32.dll",SetLastError=true)] private static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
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
    public static int AskClose(IntPtr hwnd) { return PostMessage(hwnd,0x0010,IntPtr.Zero,IntPtr.Zero) ? 0 : Marshal.GetLastWin32Error(); }
}
'@
function Run-Setup([string]$File,[string[]]$Arguments) {
    $p = Start-Process -FilePath $File -ArgumentList $Arguments -PassThru
    if (!$p.WaitForExit(120000)) { $p.Kill(); throw "Installer timed out: $File" }
    if ($p.ExitCode -ne 0) { throw "Installer failed ($($p.ExitCode)): $File" }
}
function Verify-Install([string]$InstallDir) {
    $record = Get-ItemProperty -LiteralPath $reg
    if ($record.DisplayVersion -ne '0.4.2-preview' -or $record.InstallLocation.TrimEnd('\') -ne $InstallDir) { throw 'Wrong registration or install directory.' }
    if ($systemReg | Where-Object { Test-Path -LiteralPath $_ }) { throw 'Unexpected machine-wide installation.' }
    $app = Join-Path $InstallDir '奶蛙桌宠.exe'
    foreach ($name in @('奶蛙桌宠.exe','奶蛙桌宠.exe.config','LICENSE','THIRD_PARTY_NOTICES.md','先看这里.txt','素材\body-standard.png','素材\frog-laugh-v5.frames','素材\frog-upper-arms.png','素材\naidan.ico','素材\键鼠音效\frog-laugh-v2.wav','素材\键鼠音效\naidan-cheer.wav','素材\naidan-cursors.zip','素材\点击特效\ArrowDown.ani','素材\点击特效\ArrowUp.ani','素材\点击特效\HandDown.ani','素材\点击特效\HandUp.ani')) {
        if (!(Test-Path -LiteralPath (Join-Path $InstallDir $name) -PathType Leaf)) { throw "Missing installed file: $name" }
    }
    $newDesk=@(Get-ChildItem -LiteralPath $desktopDirs -Filter '*.lnk' -File | Where-Object { $_.FullName -notin $oldDesktop })
    $newMenu=@(Get-ChildItem -LiteralPath $menuDirs -Filter '*.lnk' -File -Recurse | Where-Object { $_.FullName -notin $oldMenu })
    if ($newDesk.Count -ne 1 -or $newMenu.Count -ne 1) {
        foreach ($log in (Get-ChildItem -LiteralPath $Work -Filter '*.log')) {
            Select-String -LiteralPath $log.FullName -Pattern 'Creating shortcut|Creating the shortcut|\.lnk|Selected tasks|Installation process succeeded' | Select-Object -First 14 -ExpandProperty Line | Write-Host
        }
        throw "Expected one new desktop and one Start menu shortcut; found $($newDesk.Count) desktop and $($newMenu.Count) Start menu."
    }
    foreach ($link in @($newDesk[0].FullName,$newMenu[0].FullName)) {
        $reported=($ws.CreateShortcut($link)).TargetPath
        Write-Host "Installed shortcut: $link; COM target reported: $(if ($reported) { 'yes' } else { 'no (verify with actual launch)' })"
        # On some noninteractive runners shell-link COM returns an empty path.
        # A reported target must resolve to the intended executable; both actual
        # launches are checked by PID and installed executable path below.
        if ($reported) {
            $resolved=Resolve-Path -LiteralPath ([Environment]::ExpandEnvironmentVariables($reported)) -ErrorAction SilentlyContinue
            if (!$resolved -or $resolved.Path -ne (Resolve-Path -LiteralPath $app).Path) { throw "Shortcut target differs from installed executable: $link => $reported" }
        }
    }
    $ps = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    & $ps -NoProfile -NonInteractive -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Verify-042-Version.ps1') $app | Write-Host
    if ($LASTEXITCODE -ne 0) { throw 'Installed version verification failed.' }
    return [pscustomobject]@{App=$app; Desktop=$newDesk[0].FullName; Menu=$newMenu[0].FullName}
}
function Verify-Launch([string]$App,[string]$Shortcut,[bool]$WithPanel) {
    $p=$null
    $held=[IntPtr]::Zero
    $launchTime=Get-Date
    try {
        if ($WithPanel) { $p=Start-Process -PassThru -FilePath $App -WorkingDirectory (Split-Path -Parent $App) -ArgumentList '--settings' }
        else { Start-Process -FilePath $Shortcut }
        $limit=[DateTime]::UtcNow.AddSeconds(25)
        $pet=[IntPtr]::Zero
        $panel=[IntPtr]::Zero
        do {
            Start-Sleep -Milliseconds 250
            if (!$p) { $p=Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $App } | Select-Object -First 1 }
            if (!$p) { continue }
            # Get-Process objects for ShellExecute/.lnk launches do not initially
            # hold a handle. Retain it before close so WaitForExit/ExitCode may
            # read the same process even after its window/PID become unavailable.
            if ($held -eq [IntPtr]::Zero) { $held=$p.Handle }
            if ($p.HasExited) { throw "Pet exited unexpectedly: $($p.ExitCode)" }
            $pet=[NaiwaSmokeWindow]::Find($p.Id,'奶蛙桌宠')
            if ($WithPanel) { $panel=[NaiwaSmokeWindow]::Find($p.Id,'奶蛙桌宠控制面板') }
        } until ([DateTime]::UtcNow -gt $limit -or ($pet -ne [IntPtr]::Zero -and (!$WithPanel -or $panel -ne [IntPtr]::Zero)))
        if ($pet -eq [IntPtr]::Zero -or ($WithPanel -and $panel -eq [IntPtr]::Zero)) { throw 'Expected WPF window not visible.' }
        Write-Host "Visible app HWND=$pet; pid=$($p.Id); testing WM_CLOSE."
        $errorCode=[NaiwaSmokeWindow]::AskClose($pet)
        if ($errorCode -ne 0) { throw "Pet WM_CLOSE failed to queue; Win32 error $errorCode." }
        if (!$p.WaitForExit(12000)) { throw "Pet ignored WM_CLOSE for 12 seconds; pid=$($p.Id)." }
        $status=$p.ExitCode
        if ($null -eq $status) { throw "Pet closed but exit result was not available despite retained handle." }
        if ($status -ne 0) {
            $appFile=[IO.Path]::GetFileName($App)
            Get-WinEvent -FilterHashtable @{LogName='Application'; StartTime=$launchTime; Id=1000,1026} -MaxEvents 12 -ErrorAction SilentlyContinue |
                Where-Object { $_.Message -and $_.Message.Contains($appFile) } |
                Select-Object -First 3 |
                ForEach-Object { Write-Host ('Runtime event '+$_.Id+': '+($_.Message -replace '[\r\n]+',' ').Substring(0,[Math]::Min(750,($_.Message -replace '[\r\n]+',' ').Length))) }
            throw "Pet exited following WM_CLOSE with nonzero status: $status."
        }
        Write-Host 'Pet closed through WM_CLOSE with exit code 0.'
    } finally { if ($p) { if (!$p.HasExited) { $p.Kill() }; $p.Dispose() } }
}
function Run-Uninstall([string]$Dir,[string]$Name,$Links) {
    $uninstaller = Join-Path $Dir 'unins000.exe'
    if ((Get-ItemProperty -LiteralPath $reg).UninstallString.Trim('"') -ne $uninstaller) { throw 'Unexpected uninstall path.' }
    Run-Setup $uninstaller ($setup + ('/LOG="{0}\{1}.log"' -f $Work,$Name))
    if (@($reg,$Links.Desktop,$Links.Menu,(Join-Path $Dir '奶蛙桌宠.exe')) | Where-Object { Test-Path -LiteralPath $_ }) { throw 'Application or links left after uninstall.' }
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
Run-Setup $Installer ($setup + ('/DIR="{0}"' -f $fresh) + '/MERGETASKS=desktopicon' + ('/LOG="{0}\fresh.log"' -f $Work))
$freshLinks=Verify-Install $fresh
Verify-Launch $freshLinks.App $freshLinks.Desktop $false
& (Join-Path $PSScriptRoot 'Test-042-CursorLifecycle.ps1') -Application $freshLinks.App
Verify-Launch $freshLinks.App $freshLinks.Menu $false
Run-Uninstall $fresh 'fresh-uninstall' $freshLinks
if (!(Test-Path -LiteralPath (Join-Path $profilePath 'position.txt') -PathType Leaf)) { throw 'Missing fresh launch settings after uninstall.' }
Move-Item -LiteralPath $profilePath -Destination (Join-Path $Work 'fresh-profile')
function Verify-Upgrade([string]$OldVersion,[string]$OldSha) {
    $oldName="Naidanwa-$OldVersion-Windows-x64-setup.exe"
    $old=Join-Path $Work $oldName
    Invoke-WebRequest -Uri "https://github.com/naidanwa/Naiwa-Naiwa/releases/download/v$OldVersion/$oldName" -MaximumRedirection 3 -MaximumRetryCount 1 -TimeoutSec 50 -OutFile $old
    if ((Get-FileHash -LiteralPath $old -Algorithm SHA256).Hash -ne $OldSha) { throw 'Previous installer hash mismatch; refusing to run it.' }
    $upgrade=Join-Path $Work ("upgrade-"+$OldVersion)
    Run-Setup $old ($setup + ('/DIR="{0}"' -f $upgrade) + '/MERGETASKS=desktopicon' + ('/LOG="{0}\old-{1}.log"' -f $Work,$OldVersion))
    $legacy=Get-ItemProperty -LiteralPath $reg
    if ($legacy.DisplayVersion -ne $OldVersion -or $legacy.InstallLocation.TrimEnd('\') -ne $upgrade) { throw 'Legacy AppId, per-user scope or version not confirmed.' }
    $fixture=Join-Path $Work ("profile-fixture-"+$OldVersion)
    $null=New-Item -ItemType Directory -Path $fixture
    [string[]]$settings=@('65','95','280','0','frog','0','1','0','0','0','0.75','1','1','christmas','mint','33','41','0','0','0')
    $settings | Set-Content -LiteralPath (Join-Path $fixture 'position.txt') -Encoding utf8NoBOM
    @((Get-Date -Format 'yyyyMMdd'),'8','125','75','26') | Set-Content -LiteralPath (Join-Path $fixture 'position.companion') -Encoding utf8NoBOM
    'off' | Set-Content -LiteralPath (Join-Path $fixture 'position.updates') -Encoding utf8NoBOM
    if (Test-Path -LiteralPath $profilePath) { throw 'Old installer unexpectedly created a profile.' }
    Copy-Item -LiteralPath $fixture -Destination $profilePath -Recurse
    $before=Get-ProfileHashes $fixture
    # Deliberately omit /DIR and /TASKS to check that installer settings are reused.
    Run-Setup $Installer ($setup + ('/LOG="{0}\upgrade-{1}.log"' -f $Work,$OldVersion))
    Compare-Profile $before
    if ((Get-ItemProperty -LiteralPath $reg).UninstallString -ne $legacy.UninstallString -or (Test-Path -LiteralPath $defaultDir)) { throw 'Upgrade created a second install or changed uninstaller.' }
    $upgradeLinks=Verify-Install $upgrade
    Verify-Launch $upgradeLinks.App $upgradeLinks.Desktop $false
    Verify-Launch $upgradeLinks.App $upgradeLinks.Menu $false
    Verify-Launch $upgradeLinks.App '' $true
    $after=Get-Content -LiteralPath (Join-Path $profilePath 'position.txt')
    foreach ($i in 3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19) { if ($after[$i] -cne $settings[$i]) { throw "App changed user setting at position $i" } }
    $journal=Get-Content -LiteralPath (Join-Path $profilePath 'position.companion')
    if ($journal[1] -ne '8' -or $journal[3] -ne '75' -or $journal[4] -ne '26') { throw 'Journal totals lost.' }
    if ((Get-ProfileHashes $profilePath)['position.updates'] -ne $before['position.updates']) { throw 'Update opt-out changed.' }
    $beforeUninstall=Get-ProfileHashes $profilePath
    Run-Uninstall $upgrade ("upgrade-uninstall-"+$OldVersion) $upgradeLinks
    Compare-Profile $beforeUninstall
    Move-Item -LiteralPath $profilePath -Destination (Join-Path $Work ("saved-"+$OldVersion))
}
Verify-Upgrade '0.2.0-preview' '5cf735bb5d2e827b65404e66ce9233adbeb7e637ce00e194a9fba50c266f742f'
Verify-Upgrade '0.4.0-preview' 'ff377da99eeec6b896ac2a517b8923468608743d697e7245967d3138ad21002b'
Verify-Upgrade '0.4.1-preview' 'bd7559e693c9d5c141f8509607020af313a563256f420d5e615148496e220d68'
if ((Get-FileHash -LiteralPath $Installer -Algorithm SHA256).Hash -ne $ExpectedSha256) { throw 'Candidate changed during testing.' }
Write-Output 'Passed install, shortcut, launch, same-AppId upgrade, panel startup, profile preservation and uninstall.'
