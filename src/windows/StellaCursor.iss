; SPDX-FileCopyrightText: 2026 hpopeky
; SPDX-License-Identifier: MIT
#define Version "0.75"
[Setup]
AppId={{1CB70E4D-59F0-4E29-AFA9-E5468B9C35DB}
AppName=Stella Cursor
AppMutex=Local\StellaCursorV014
SetupIconFile=..\branding\Stella.ico
VersionInfoCompany=Hpopeky
VersionInfoDescription=Stella Cursor Setup
VersionInfoCopyright=© Hpopeky · Character rights belong to their respective owners
AppVersion={#Version}
AppPublisher=Hpopeky
AppPublisherURL=https://hpopeky.pages.dev/stella-cursor/
AppUpdatesURL=https://github.com/dyd976/stella-cursor-releases/releases/latest
VersionInfoVersion={#Version}.0
DefaultDirName={localappdata}\Programs\Stella Cursor
PrivilegesRequired=lowest
MinVersion=10.0
DisableProgramGroupPage=yes
DisableWelcomePage=no
OutputBaseFilename=StellaCursor-v{#Version}-Windows-Setup
UninstallDisplayIcon={app}\StellaCursor.exe
Compression=none
WizardStyle=modern
SetupLogging=no
CloseApplications=no
RestartApplications=no
ShowLanguageDialog=yes
LanguageDetectionMethod=uilanguage
UsePreviousLanguage=no
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
[CustomMessages]
english.DeletePreferences=Delete your Stella Cursor preferences and hidden app list too?
korean.DeletePreferences=Stella Cursor 설정과 숨김 앱 목록도 삭제할까요?
japanese.DeletePreferences=Stella Cursor の設定と非表示アプリの一覧も削除しますか？
english.DeleteFailed=Could not remove the preferences file.
korean.DeleteFailed=설정 파일을 삭제하지 못했습니다.
japanese.DeleteFailed=設定ファイルを削除できませんでした。
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
[Files]
Source: "{#Payload}\StellaUpdate.exe"; DestDir: "{app}\Updates\{#Version}"; Flags: ignoreversion
Source: "{#Payload}\StellaCursor.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\README.txt"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{userprograms}\Stella Cursor"; Filename: "{app}\StellaCursor.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\Stella Cursor"; Filename: "{app}\StellaCursor.exe"; WorkingDir: "{app}"; Tasks: desktopicon
[Run]
Filename: "{app}\StellaCursor.exe"; Description: "{cm:LaunchProgram,Stella Cursor}"; Flags: nowait postinstall skipifsilent; Check: CanStart
[Code]
function CanStart: Boolean;
begin
  Result := not CheckForMutexes('Local\StellaCursorV014');
end;

const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command, Prefs: String;
begin
  if CurUninstallStep = usUninstall then
    if RegQueryStringValue(HKCU, RunKey, 'StellaCursor', Command) then
      if CompareText(Command, ExpandConstant('"{app}\StellaCursor.exe" --startup')) = 0 then
        RegDeleteValue(HKCU, RunKey, 'StellaCursor');
  if CurUninstallStep = usPostUninstall then begin
    Prefs := ExpandConstant('{localappdata}\StellaCursor\settings.json');
    if FileExists(Prefs) and (not UninstallSilent) then
      if MsgBox(CustomMessage('DeletePreferences'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        if not DeleteFile(Prefs) then
          MsgBox(CustomMessage('DeleteFailed'), mbInformation, MB_OK);
  end;
end;
