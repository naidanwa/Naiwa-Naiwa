; Build only from a clean release staging directory containing runtime files.
#ifndef RuntimePath
  #error Specify validated runtime folder with /DRuntimePath=...
#endif
#ifndef ReleaseOutput
  #error Specify output directory with /DReleaseOutput=...
#endif
#define PetVersion "0.4.2"
#define PetExe "奶蛙桌宠.exe"
; Keep the published v0.2 shortcut paths stable across in-place upgrades.
#define ShellShortcut "奶蛋蛙桌宠"
; This release is not a source-demo installer. Do not silently omit v13 assets.
#if !FileExists(RuntimePath + "\素材\naidan-cursors.zip")
  #error Missing authorized v0.4.2 runtime cursor assets
#endif
#if !FileExists(RuntimePath + "\素材\点击特效\ArrowDown.ani")
  #error Missing authorized v0.4.2 runtime cursor assets
#endif
#if !FileExists(RuntimePath + "\素材\点击特效\ArrowUp.ani")
  #error Missing authorized v0.4.2 runtime cursor assets
#endif
#if !FileExists(RuntimePath + "\素材\点击特效\HandDown.ani")
  #error Missing authorized v0.4.2 runtime cursor assets
#endif
#if !FileExists(RuntimePath + "\素材\点击特效\HandUp.ani")
  #error Missing authorized v0.4.2 runtime cursor assets
#endif


[Setup]
AppId={{C83B0E31-8CCE-4528-AA48-B65CD48D4DA6}
AppName=奶蛙桌宠
AppVersion={#PetVersion}-preview
VersionInfoVersion={#PetVersion}
AppPublisher=奶蛋蛙
AppPublisherURL=https://github.com/naidanwa/Naiwa-Naiwa
AppUpdatesURL=https://github.com/naidanwa/Naiwa-Naiwa/releases
DefaultDirName={localappdata}\Programs\NaidanDesktopPet
DefaultGroupName={#ShellShortcut}
UninstallDisplayIcon={app}\{#PetExe}
OutputDir={#ReleaseOutput}
OutputBaseFilename=Naidanwa-{#PetVersion}-preview-Windows-x64-setup
; The application icon is optional for source-only builds.
MinVersion=10.0
SetupArchitecture=x64
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
PrivilegesRequired=lowest
CloseApplications=yes
RestartApplications=no
DisableProgramGroupPage=yes
WizardStyle=modern
UsePreviousAppDir=yes
Compression=lzma2
SolidCompression=yes

[Languages]
#ifdef UseVendorChinese
Name: "chinesesimp"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
#endif
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
#ifdef UseVendorChinese
chinesesimp.DesktopTask=创建桌面快捷方式
chinesesimp.MissingFramework=请先从 Microsoft 官网安装 .NET Framework 4.8 或更新版本，再重新打开本安装包。

#endif
english.DesktopTask=Create a desktop shortcut
english.MissingFramework=Install .NET Framework 4.8 or later from Microsoft, then reopen this installer.

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopTask}"; Flags: unchecked

[Files]
Source: "{#RuntimePath}\{#PetExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#RuntimePath}\{#PetExe}.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#RuntimePath}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#RuntimePath}\THIRD_PARTY_NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#RuntimePath}\BUNDLED_ASSETS_NOTICE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#RuntimePath}\素材\*"; DestDir: "{app}\素材"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#RuntimePath}\角色\*"; DestDir: "{app}\角色"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#RuntimePath}\先看这里.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#ShellShortcut}"; Filename: "{app}\{#PetExe}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#ShellShortcut}"; Filename: "{app}\{#PetExe}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#PetExe}"; Description: "{cm:LaunchProgram,奶蛙桌宠}"; Flags: nowait postinstall skipifsilent unchecked

[Code]
function InitializeSetup(): Boolean;
var ReleaseNumber: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM32, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', ReleaseNumber) and (ReleaseNumber >= 528040);
  if not Result then
    SuppressibleMsgBox(ExpandConstant('{cm:MissingFramework}'), mbError, MB_OK, IDOK);
end;
