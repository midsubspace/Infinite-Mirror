[Setup]
AppId=InfiniteMirror.midsubspace
AppName=Infinite Mirror
AppVersion=0.1.1.5
AppVerName=Infinite Mirror v0.1.1 Build 5
AppPublisher=midsubspace
AppPublisherURL=https://github.com/midsubspace/Infinite-Mirror
DefaultDirName={autopf}\Infinite Mirror
DefaultGroupName=Infinite Mirror
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=release
OutputBaseFilename=Infinite-Mirror-Setup-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=src\InfiniteMirror\InfiniteMirror.ico
UninstallDisplayIcon={app}\InfiniteMirror.exe,0
CloseApplications=yes
[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"; Flags: unchecked
[Files]
Source: "dist\InfiniteMirror\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\Infinite Mirror"; Filename: "{app}\InfiniteMirror.exe"; IconFilename: "{app}\InfiniteMirror.exe"; IconIndex: 0
Name: "{autodesktop}\Infinite Mirror"; Filename: "{app}\InfiniteMirror.exe"; IconFilename: "{app}\InfiniteMirror.exe"; IconIndex: 0; Tasks: desktopicon
[Run]
Filename: "{app}\InfiniteMirror.exe"; Description: "Launch Infinite Mirror"; Flags: nowait postinstall skipifsilent
