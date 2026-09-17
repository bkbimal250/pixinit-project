#define AppName "PIXINIT SSD Utility"
#define AppVersion "1.0.0"
#define AppPublisher "PIXINIT"
#define AppExeName "PIXINIT.SsdUtility.exe"
#ifndef SourceDir
  #define SourceDir "..\artifacts\publish\PIXINIT.SsdUtility\win-x64"
#endif
#ifndef TargetRuntime
  #define TargetRuntime "win-x64"
#endif
#if TargetRuntime == "win-arm64"
  #define TargetArchitectures "arm64compatible"
#else
  #define TargetArchitectures "x64compatible"
#endif

[Setup]
AppId={{53B92DBE-0908-4A6C-8B9A-70DCD8DB3BA6}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL=https://pixinit.com/
AppSupportURL=https://pixinit.com/
DefaultDirName={autopf}\PIXINIT\SSD Utility
DefaultGroupName=PIXINIT
DisableProgramGroupPage=yes
LicenseFile=..\PIXINIT.SsdUtility\Legal\PIXINIT-Terms-v1.0.txt
OutputDir=..\artifacts\installer
OutputBaseFilename=PIXINIT-SSD-Utility-Setup-{#AppVersion}-{#TargetRuntime}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed={#TargetArchitectures}
ArchitecturesInstallIn64BitMode={#TargetArchitectures}
PrivilegesRequired=admin
UninstallDisplayName={#AppName}
UninstallFilesDir={app}
VersionInfoVersion={#AppVersion}
VersionInfoCompany={#AppPublisher}
VersionInfoDescription=SSD Health, Performance and QC Platform
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVersion}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
WelcomeLabel1=Welcome to [name]
WelcomeLabel2=SSD Health, Performance and QC Platform%nl%This setup will install [name/ver] on your computer.
FinishedLabelNoIcons=[name] has been installed successfully.
FinishedLabel=[name] has been installed successfully.

[Tasks]
Name: "desktopicon"; Description: "Create Desktop Shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\PIXINIT SSD Utility"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"
Name: "{group}\Uninstall PIXINIT SSD Utility"; Filename: "{uninstallexe}"
Name: "{commondesktop}\PIXINIT SSD Utility"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Launch PIXINIT SSD Utility"; Flags: nowait postinstall skipifsilent
