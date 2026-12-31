; 天气提醒 Inno Setup 安装脚本（每用户安装，无需管理员权限）
; 1.1.1：中文名由「天气哨兵」改为「天气提醒」；沿用同一 AppId 和默认目录，直接覆盖升级；
;        安装前会让正在运行的旧实例优雅退出，并清理旧名称的快捷方式。

#define MyAppName "天气提醒"
#define MyAppVersion "1.1.1"
#define MyAppExeName "WeatherAlert.exe"
#define MyAppPublisher "WeatherAlert"
#define MyAppId "B7E1C3A4-5F2D-4C9A-9D2E-7A6F1B8C4D10"

[Setup]
AppId={{{#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppComments=轻量天气监控与主动提醒（托盘常驻）
VersionInfoVersion=1.1.1.0
VersionInfoDescription={#MyAppName} 安装程序
VersionInfoProductName={#MyAppName}
VersionInfoCompany={#MyAppPublisher}
DefaultDirName={autopf}\WeatherAlert
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
DisableWelcomePage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=WeatherAlert-Setup-{#MyAppVersion}
SetupIconFile=..\assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=no

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Tasks]
Name: "autostart"; Description: "开机自动启动（登录后在托盘运行）"; GroupDescription: "附加任务："
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加任务："; Flags: unchecked

[InstallDelete]
; 清理旧名称（1.1.0 及更早）遗留的快捷方式
Type: filesandordirs; Name: "{userprograms}\天气哨兵"
Type: files; Name: "{autodesktop}\天气哨兵.lnk"

[Files]
Source: "..\dist\WeatherAlert.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "使用说明.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\卸载 {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "WeatherAlert"; ValueData: """{app}\{#MyAppExeName}"" --tray"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#MyAppExeName}"; Parameters: "--tray"; Description: "立即启动 {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\{#MyAppExeName}"; Parameters: "--exit"; Flags: runhidden; RunOnceId: "StopRunningApp"

[Code]
function InitializeSetup(): Boolean;
var
  InstallDir, ExePath, SubKey: String;
  ResultCode: Integer;
begin
  Result := True;

  // 覆盖升级：如果旧版本正在运行，先调用它的 --exit 让它优雅退出（1.0.0 起均支持）
  SubKey := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{' + '{#MyAppId}' + '}_is1';
  if RegQueryStringValue(HKCU, SubKey, 'InstallLocation', InstallDir) then
  begin
    ExePath := AddBackslash(InstallDir) + 'WeatherAlert.exe';
    if FileExists(ExePath) then
    begin
      Exec(ExePath, '--exit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      Sleep(1500);
    end;
  end;

  // 兜底：若仍有残留进程（例如安装目录被手动移动过），强制结束，保证文件可以被覆盖
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM WeatherAlert.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(300);
end;
