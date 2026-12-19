; EVA Control - Windows setup (Inno Setup 6). Built by build.ps1:
;   ISCC /DAppVersion=1.0.0 /DSourceDir=..\build\app /O..\dist EVAControl.iss
; Installs the app, optionally the sound module (EQ / microphone processing) and "start with Windows".
; Uninstall removes all of it and puts Windows' audio settings back exactly as they were.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\build\app"
#endif

[Setup]
AppId={{54D85F41-B50C-4E89-940E-EEEF2C3062C3}
AppName=EVA Control
AppVersion={#AppVersion}
AppVerName=EVA Control {#AppVersion}
AppPublisher=EVA Control contributors
AppComments=Unofficial control app for the Wraith EVA headset (not affiliated with Wraith)
DefaultDirName={autopf}\EVA Control
DefaultGroupName=EVA Control
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
OutputBaseFilename=EVAControl-{#AppVersion}-Setup
SetupIconFile=..\app\eva.ico
UninstallDisplayIcon={app}\EVAControl.exe
UninstallDisplayName=EVA Control
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
; Administrator rights are needed to add the sound module to Windows' audio engine.
PrivilegesRequired=admin
CloseApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"

[CustomMessages]
en.TaskEngine=Install the sound module (equalizer, microphone settings, noise suppression, crackle protection)
tr.TaskEngine=Ses modülünü kur (ekolayzır, mikrofon ayarları, gürültü engelleme, cızırtı koruması)
en.TaskStartup=Start with Windows (waits next to the clock)
tr.TaskStartup=Windows ile başlat (saatin yanında bekler)
en.EngineStatus=Installing the sound module (sound may stop for a few seconds)...
tr.EngineStatus=Ses modülü kuruluyor (ses birkaç saniye kesilebilir)...
en.EngineUndo=Restoring Windows audio settings...
tr.EngineUndo=Windows ses ayarları geri yükleniyor...
en.RunApp=Open EVA Control
tr.RunApp=EVA Kontrol'ü aç

[Tasks]
Name: "engine"; Description: "{cm:TaskEngine}"
Name: "startup"; Description: "{cm:TaskStartup}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\EVA Control"; Filename: "{app}\EVAControl.exe"

[Run]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\engine\eva-engine-setup.ps1"" -Action install -Log -Dll ""{app}\engine\EvaApo.dll"""; StatusMsg: "{cm:EngineStatus}"; Tasks: engine; Flags: runhidden waituntilterminated
; "Start with Windows" belongs to the signed-in user, not the administrator account the setup runs as.
Filename: "{app}\EVAControl.exe"; Parameters: "--startup-on"; Tasks: startup; Flags: runasoriginaluser waituntilterminated
Filename: "{app}\EVAControl.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/IM EVAControl.exe /F"; Flags: runhidden; RunOnceId: "StopApp"
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\engine\eva-engine-setup.ps1"" -Action uninstall"; StatusMsg: "{cm:EngineUndo}"; Flags: runhidden waituntilterminated; RunOnceId: "EngineUninstall"

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

[Code]
// A running EVA Control would keep its files locked: close it first (install and update).
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM EVAControl.exe /F', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Result := '';
end;

// "Start with Windows" may also have been switched on inside the app: remove it on uninstall.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'EVAControl');
end;
