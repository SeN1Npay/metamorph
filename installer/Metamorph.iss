; Metamorph — установщик (Inno Setup 6/7). Собирается скриптом build-installer.cmd [full|public|all].
;
; Редакции (/DEdition=...):
;   Full   — для автора: все функции, включая удалённую помощь (MCP-мост для ИИ, туннели, установка сборок).
;            Файл: Metamorph-Setup-<версия>-Full.exe
;   Public — для других пользователей: код удалённой помощи в сборку не попадает вовсе.
;            Файл: Metamorph-Setup-<версия>.exe
; Обе редакции — одно приложение (один AppId): установка одной заменяет другую, настройки в %AppData%\Metamorph сохраняются.
; Версия берётся из <Version> в Metamorph.App.csproj (build-installer.cmd передаёт /DAppVersion=...).

#ifndef Edition
  #define Edition "Public"
#endif
#ifndef AppVersion
  #define AppVersion "1.6.2"
#endif
#define AppName "Metamorph"
#define AppExe "Metamorph.exe"
#if Edition == "Full"
  #define SourceDir "..\artifacts\publish-Full"
  #define OutputSuffix "-Full"
  #define EditionLabel " (Full)"
#elif Edition == "Public"
  #define SourceDir "..\artifacts\publish-Public"
  #define OutputSuffix ""
  #define EditionLabel ""
#else
  #error Edition must be Full or Public
#endif

[Setup]
AppId={{8F3C2A71-4B5D-4E9A-9C1F-6D2E7B8A9C10}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}{#EditionLabel}
AppPublisher=SeN1Npay
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableDirPage=no
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\artifacts\installer
OutputBaseFilename=Metamorph-Setup-{#AppVersion}{#OutputSuffix}
SetupIconFile=..\src\Metamorph.App\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}{#EditionLabel}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=force
RestartApplications=no
MinVersion=10.0.17763

[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[InstallDelete]
; При переходе Full -> Public убираем ярлык удалённой помощи.
#if Edition == "Public"
Type: files; Name: "{autoprograms}\{#AppName} Remote Help.lnk"
Type: files; Name: "{userprograms}\{#AppName} Remote Help.lnk"
#endif

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Tasks: desktopicon
#if Edition == "Full"
Name: "{autoprograms}\{#AppName} Remote Help"; Filename: "{app}\{#AppExe}"; Parameters: "--remote-help"; WorkingDir: "{app}"; Comment: "Metamorph — удалённая помощь для ИИ-помощника"
#endif

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{cmd}"; Parameters: "/C taskkill /IM {#AppExe} /F"; Flags: runhidden; RunOnceId: "KillMetamorph"

[UninstallDelete]
Type: filesandordirs; Name: "{app}"