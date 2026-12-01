; StableProjectorz full Windows installer (Inno Setup 6)
; Installs player + Forge Neo + classic Forge (with models/venv) under Program Files.
; Post-install rewrites machine-local venv paths and wires Neo to the classic models/venv
; so first launch does not need a separate environment bootstrap.
;
; Build: scripts\build_full_installer.ps1
; Payload size is typically ~200+ GB — not publishable as a single GitHub Release asset.

#define MyAppName "StableProjectorz"
#define MyAppVersion "2.4.5"
#define MyAppPublisher "StableProjectorz Contributors"
#define MyAppExeName "StableProjectorz.exe"
#define MyAppURL "https://github.com/TheChrisHatfield/StableProjectorz"

#ifndef SpzRepoRoot
  #define SpzRepoRoot ".."
#endif

[Setup]
AppId={{A7C3E9F1-4B2D-4E8A-9F01-STABLEPROJECTORZ}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
LicenseFile={#SpzRepoRoot}\LICENSE
OutputDir={#SpzRepoRoot}\dist\installer
OutputBaseFilename=StableProjectorz-Win64-Setup
SetupIconFile=
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
MinVersion=10.0
DiskSpanning=yes
DiskSliceSize=2100000000
InfoBeforeFile={#SpzRepoRoot}\installer\INSTALL_INFO.txt
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; --- Unity IL2CPP player (exclude local WebUI / DoNotShip / logs) ---
Source: "{#SpzRepoRoot}\Build_IL2CPP\StableProjectorz.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SpzRepoRoot}\Build_IL2CPP\UnityPlayer.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SpzRepoRoot}\Build_IL2CPP\GameAssembly.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SpzRepoRoot}\Build_IL2CPP\baselib.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SpzRepoRoot}\Build_IL2CPP\UnityCrashHandler64.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SpzRepoRoot}\Build_IL2CPP\D3D12\*"; DestDir: "{app}\D3D12"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#SpzRepoRoot}\Build_IL2CPP\StableProjectorz_Data\*"; DestDir: "{app}\StableProjectorz_Data"; Flags: ignoreversion recursesubdirs createallsubdirs

; --- Forge Neo (repo-root clean tree; .git excluded via Excludes) ---
Source: "{#SpzRepoRoot}\sd-webui-forge-neo\*"; DestDir: "{app}\sd-webui-forge-neo"; Excludes: ".git,.github,__pycache__,*.pyc,venv,.venv"; Flags: ignoreversion recursesubdirs createallsubdirs

; --- Classic Forge as present under Build_IL2CPP (models + system python + venv) ---
Source: "{#SpzRepoRoot}\Build_IL2CPP\stable-diffusion-webui-forge\*"; DestDir: "{app}\stable-diffusion-webui-forge"; Excludes: "webui\.git,webui\tmp\*,webui\cache\*"; Flags: ignoreversion recursesubdirs createallsubdirs

; Post-install helpers
Source: "{#SpzRepoRoot}\installer\postinstall\Finalize-SpzInstall.ps1"; DestDir: "{app}\installer"; Flags: ignoreversion
Source: "{#SpzRepoRoot}\installer\postinstall\neo-webui-user.bat"; DestDir: "{app}\installer"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "powershell.exe"; \
  Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\installer\Finalize-SpzInstall.ps1"" -InstallRoot ""{app}"""; \
  StatusMsg: "Finalizing Forge Neo / classic Forge paths for this machine..."; \
  Flags: runhidden waituntilterminated
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = wpSelectDir then
  begin
    if Pos(' ', WizardDirValue) > 0 then
    begin
      MsgBox('Please choose an install path without spaces (Forge / Python are happier that way).', mbError, MB_OK);
      Result := False;
    end;
  end;
end;
