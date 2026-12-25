param([string]$OutputPath, [switch]$CompanionPreview, [switch]$ModernPreview)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$framework = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$source = Join-Path $PSScriptRoot 'Naidan.cs'
$deskArtwork = Join-Path $PSScriptRoot 'DeskArtwork.cs'
$keyBubble = Join-Path $PSScriptRoot 'KeyBubble.cs'
$characterArt = Join-Path $PSScriptRoot 'CharacterArt.cs'
$softBody = Join-Path $PSScriptRoot 'SoftBody.cs'
$frogPat = Join-Path $PSScriptRoot 'FrogPatArtwork.cs'
$settings = Join-Path $PSScriptRoot 'PetSettings.cs'
$cursor = Join-Path $PSScriptRoot 'NaidanCursor.cs'
$clickEffects = Join-Path $PSScriptRoot 'ClickEffects.cs'
$smallFrog = Join-Path $PSScriptRoot 'SmallFrogArtwork.cs'
$christmasOutfit = Join-Path $PSScriptRoot 'ChristmasOutfit.cs'
$angelOutfit = Join-Path $PSScriptRoot 'AngelOutfit.cs'
$edges = Join-Path $PSScriptRoot 'DesktopEdges.cs'
$progress = Join-Path $PSScriptRoot 'CompanionProgress.cs'
$shift = Join-Path $PSScriptRoot 'ShiftHandoff.cs'
$focusSession = Join-Path $PSScriptRoot 'FocusSession.cs'
$output = if ($OutputPath) { $OutputPath } elseif ($ModernPreview) { Join-Path $root 'Naiwa-Win10-Win11-Preview.exe' } elseif ($CompanionPreview) { Join-Path $root 'Naiwa-CompanionPreview.exe' } else { Join-Path $root '奶蛙桌宠.exe' }
$icon = Join-Path $root '素材\naidan.ico'
$flags = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+',
    "/out:$output", '/reference:System.Runtime.Serialization.dll', '/reference:System.Xml.dll',
    "/reference:$framework\WPF\WindowsBase.dll",
    "/reference:$framework\WPF\PresentationCore.dll",
    "/reference:$framework\WPF\PresentationFramework.dll",
    "/reference:$framework\WPF\UIAutomationClient.dll",
    "/reference:$framework\WPF\UIAutomationTypes.dll",
    '/reference:System.Xaml.dll', '/reference:System.Windows.Forms.dll', '/reference:System.Drawing.dll',
    $source, $deskArtwork, $keyBubble, $characterArt, $softBody, $frogPat, $settings, $smallFrog, $christmasOutfit, $angelOutfit,
    '/reference:System.IO.Compression.dll', '/reference:System.IO.Compression.FileSystem.dll', '/reference:System.Xml.Linq.dll',
    $edges, $progress, $shift, $focusSession, $cursor, $clickEffects,
    (Join-Path $PSScriptRoot 'ReleaseFeed.cs'), (Join-Path $PSScriptRoot 'UpdateSession.cs'),
    (Join-Path $PSScriptRoot 'UpdateUI.cs')
)
if (Test-Path -LiteralPath $icon -PathType Leaf) { $flags += "/win32icon:$icon" }
if ($CompanionPreview -or $ModernPreview) { $flags = @('/define:COMPANION_PREVIEW') + $flags }
if ($ModernPreview -or !$CompanionPreview) {
    $mode = if ($ModernPreview) { 'MODERN_PREVIEW' } else { 'MODERN_WINDOWS' }
    $manifest = Join-Path $PSScriptRoot 'WindowsModern.manifest'
    $flags = @("/define:$mode", "/win32manifest:$manifest") + $flags
}
& (Join-Path $framework 'csc.exe') @flags
if ($LASTEXITCODE -ne 0) { throw 'Naidan build failed.' }
if ($ModernPreview -or !$CompanionPreview) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'WindowsModern.config') -Destination ($output + '.config') -Force
}
