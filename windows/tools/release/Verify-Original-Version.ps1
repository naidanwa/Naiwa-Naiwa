# Invoke in x64 Windows PowerShell 5.1, the runtime matching the built app.
param([Parameter(Mandatory)][string]$Application)
$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::ReflectionOnlyLoadFrom($Application)
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$type = $assembly.GetType('Naidan', $true)
if ($type.GetField('Version',$flags).GetRawConstantValue() -cne '0.4.1-preview') { throw 'Wrong embedded app version.' }
if ($type.GetField('DataFolder',$flags).GetRawConstantValue() -cne 'NaidanDesktopPet') { throw 'App was compiled as an isolated demo, not the official build.' }
if (!$assembly.GetType('ReleaseFeed',$true) -or !$assembly.GetType('UpdateSession',$true)) { throw 'Updater types missing.' }
Write-Output 'Verified ordinary installed runtime version 0.4.1-preview and updater.'
