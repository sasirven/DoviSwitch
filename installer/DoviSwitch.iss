; Inno Setup script. Build with: iscc /DAppVersion=1.2.3 /DSourceDir=..\artifacts\dist installer\DoviSwitch.iss
#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\dist"
#endif

[Setup]
AppId={{6E5B2D3A-1B6F-4C0E-9B7A-D0D1507C0A11}
AppName=DoviSwitch
AppVersion={#AppVersion}
AppPublisher=DoviSwitch contributors
AppPublisherURL=https://github.com/sasirven/DoviSwitch
DefaultDirName={autopf}\DoviSwitch
DefaultGroupName=DoviSwitch
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\artifacts\installer
OutputBaseFilename=DoviSwitch-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
LicenseFile=..\LICENSE
UninstallDisplayName=DoviSwitch
ChangesEnvironment=yes
WizardStyle=modern

[Files]
Source: "{#SourceDir}\doviswitch.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion

[Tasks]
Name: "autostart"; Description: "Start the DoviSwitch watcher when I sign in"; GroupDescription: "Watcher:"
Name: "addtopath"; Description: "Add DoviSwitch to PATH (use ""doviswitch"" from a terminal)"; GroupDescription: "Command line:"

[Run]
Filename: "{app}\doviswitch.exe"; Parameters: "watch install"; Flags: runhidden; Tasks: autostart
Filename: "{app}\doviswitch.exe"; Parameters: "doctor"; Description: "Check my setup (ETW access, monitors)"; Flags: postinstall nowait skipifsilent shellexec runasoriginaluser

[UninstallRun]
Filename: "{app}\doviswitch.exe"; Parameters: "watch uninstall"; Flags: runhidden; RunOnceId: "Unwatch"

[Registry]
; Settings written by 'doviswitch config set monitors'; removed on uninstall, never created here.
Root: HKCU; Subkey: "Software\DoviSwitch"; Flags: uninsdeletekey dontcreatekey
Root: HKCU; Subkey: "Environment"; ValueType: expandsz; ValueName: "Path"; ValueData: "{olddata};{app}"; Tasks: addtopath; Check: NeedsAddPath(ExpandConstant('{app}'))

[Code]
function NeedsAddPath(Param: string): Boolean;
var
  Paths: string;
begin
  if not RegQueryStringValue(HKCU, 'Environment', 'Path', Paths) then
    Paths := '';
  Result := Pos(';' + Uppercase(Param) + ';', ';' + Uppercase(Paths) + ';') = 0;
end;
