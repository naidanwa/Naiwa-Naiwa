# Invoke in x64 Windows PowerShell 5.1, the runtime matching the built app.
param([Parameter(Mandatory)][string]$Application)
$ErrorActionPreference = 'Stop'
# Reflection-only loading does not resolve framework dependencies automatically.
# These are local Windows/.NET framework references, not the target application.
$fw = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
foreach ($assemblyName in @('System','System.Core','System.Xml','System.Runtime.Serialization','System.Xaml','System.Windows.Forms','System.Drawing','System.IO.Compression','System.IO.Compression.FileSystem','System.Xml.Linq')) {
    $file = Join-Path $fw ($assemblyName + '.dll')
    if (Test-Path -LiteralPath $file) { [void][Reflection.Assembly]::ReflectionOnlyLoadFrom($file) }
}
foreach ($assemblyName in @('WindowsBase','PresentationCore','PresentationFramework','UIAutomationClient','UIAutomationTypes')) {
    [void][Reflection.Assembly]::ReflectionOnlyLoadFrom((Join-Path $fw ('WPF\'+$assemblyName+'.dll')))
}
$assembly = [Reflection.Assembly]::ReflectionOnlyLoadFrom($Application)
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$type = $assembly.GetType('Naidan', $true)
if ($type.GetField('Version',$flags).GetRawConstantValue() -cne '0.4.2-preview') { throw 'Wrong embedded app version.' }
if ($type.GetField('DataFolder',$flags).GetRawConstantValue() -cne 'NaidanDesktopPet') { throw 'App was compiled as an isolated demo, not the official build.' }
if (!$assembly.GetType('ReleaseFeed',$true) -or !$assembly.GetType('UpdateSession',$true)) { throw 'Updater types missing.' }
if (!$assembly.GetType('NaidanCursor',$true) -or !$assembly.GetType('ClickEffects',$true)) { throw 'Cursor and click effects missing.' }
Write-Output 'Verified ordinary installed runtime version 0.4.2-preview and updater.'
