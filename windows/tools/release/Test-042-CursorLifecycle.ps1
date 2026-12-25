# Never execute on a personal Windows desktop. Exercises the installed application's
# actual current-user global cursor feature on a disposable GitHub-hosted VM only.
param([Parameter(Mandatory)][string]$Application)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:RUNNER_OS -ne 'Windows' -or $env:RUNNER_ARCH -ne 'X64') { throw 'Disposable GitHub-hosted Windows x64 runner required.' }
# Use separate Windows PowerShell processes so disabling tests persistent state across restarts.
$keyPath = 'Control Panel\Cursors'
$roles = @('Arrow','Hand','AppStarting','Wait','IBeam','SizeWE','SizeNS')
$names = $roles + @('','Scheme Source')
$key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($keyPath,$true)
if (!$key) { throw 'Cursor key is absent.' }
$dir = Join-Path $env:LOCALAPPDATA 'NaidanDesktopPet\Cursors'
if (Test-Path -LiteralPath $dir) { throw 'Existing cursor profile; refusing to touch.' }
function Snapshot {
    $saved=@{}
    foreach($name in $names) {
        if ($key.GetValueNames() -contains $name) {
            $saved[$name]=@($key.GetValueKind($name),$key.GetValue($name,$null,[Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames))
        }
    }
    return $saved
}
function Match-Snapshot($before) {
    $after=Snapshot
    if ($before.Count -ne $after.Count) { throw 'Cursor registry shape not restored.' }
    foreach($name in $before.Keys) {
        if (!$after.ContainsKey($name) -or $before[$name][0] -ne $after[$name][0] -or $before[$name][1] -cne $after[$name][1]) { throw "Cursor registry value not restored: $name" }
    }
}
$before=Snapshot
$work=Join-Path ([IO.Path]::GetTempPath()) ('NaiwaCursor-'+[guid]::NewGuid())
$null=New-Item -ItemType Directory -Path $work
$src=Join-Path $work 'Probe.cs'
# Naidan.Home means AppDomain.BaseDirectory; the test helper must live beside the
# installed application, not in PowerShell's directory.
$helper=Join-Path (Split-Path -Parent $Application) ('NaiwaCursorProbe-'+[guid]::NewGuid()+'.exe')
@'
using System;
using System.Reflection;
using System.IO;
internal static class Probe
{
    internal static int Main(string[] args)
    {
        var assembly = Assembly.LoadFrom(args[0]);
        var t=assembly.GetType("NaidanCursor", true);
        var flags=BindingFlags.Static|BindingFlags.NonPublic;
        bool enabled=(bool)t.GetProperty("Enabled",flags).GetValue(null,null);
        if (args[1]=="Enable" && !enabled) t.GetMethod("SetEnabled",flags).Invoke(null,new object[]{true});
        else if (args[1]=="Disable" && enabled) t.GetMethod("SetEnabled",flags).Invoke(null,new object[]{false});
        else return 2;
        return 0;
    }
}
'@ | Set-Content -LiteralPath $src -Encoding utf8
$csc=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /platform:x64 /target:exe "/out:$helper" $src
if ($LASTEXITCODE -ne 0) { throw 'Cursor lifecycle probe build failed.' }
try {
    & $helper $Application Enable
    if ($LASTEXITCODE -ne 0) { throw 'Installed cursor enable failed.' }
    foreach($role in $roles) {
        $p=Join-Path $dir "$role.ani"
        if (!(Test-Path -LiteralPath $p -PathType Leaf) -or $key.GetValue($role) -ne $p) { throw "Missing installed active cursor: $role" }
    }
    if (!(Test-Path -LiteralPath (Join-Path $dir 'Original.xml') -PathType Leaf)) { throw 'Missing original cursor backup.' }
    & $helper $Application Disable
    if ($LASTEXITCODE -ne 0) { throw 'Installed cursor restore failed.' }
    Match-Snapshot $before
    Write-Host 'PASS: actual installed cursor enable, retained registry across process exit, disable, exact registry restoration.'
} finally {
    # Recover even if the installed implementation threw. Preserve data type and
    # unexpanded original values using the held registry key in this test runner.
    foreach($name in $names) {
        if ($before.ContainsKey($name)) { $key.SetValue($name,$before[$name][1],$before[$name][0]) }
        else { $key.DeleteValue($name,$false) }
    }
    Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class CursorTestRestore {
    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)]
    public static extern bool Reload(uint a,uint b,IntPtr c,uint d);
}
"@
    if (![CursorTestRestore]::Reload(0x57,0,[IntPtr]::Zero,2)) { throw 'Emergency restoration reload failed on disposable runner.' }
    $key.Dispose()
    Remove-Item -LiteralPath $helper -Force
    Remove-Item -LiteralPath $work -Recurse -Force
}
