; Guitar Teacher installer (lot 15), compiled by tools\package.ps1 with Inno Setup 6.
; Per-user install, no administrator rights: the app and its data belong to the user who installs it.

#ifndef AppVersion
  #define AppVersion "0.17.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\dist\publish"
#endif
#ifndef OutputDir
  #define OutputDir "..\dist"
#endif

[Setup]
AppId={{6B1C3F0E-2D8A-4C55-9E61-7A4F2B9C0D13}
AppName=Guitar Teacher
AppVersion={#AppVersion}
AppVerName=Guitar Teacher {#AppVersion}
DefaultDirName={localappdata}\Programs\Guitar Teacher
DefaultGroupName=Guitar Teacher
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Windows 10 version 2004 or later (the app targets Windows SDK 10.0.19041).
MinVersion=10.0.19041
OutputDir={#OutputDir}
OutputBaseFilename=GuitarTeacher-Setup-{#AppVersion}
SetupIconFile=..\app\App\Assets\GuitarTeacher.ico
UninstallDisplayIcon={app}\GuitarTeacher.App.exe
UninstallDisplayName=Guitar Teacher
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "desktopicon"; Description: "Créer une icône sur le Bureau"; GroupDescription: "Raccourcis :"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Guitar Teacher"; Filename: "{app}\GuitarTeacher.App.exe"
Name: "{autoprograms}\Guitar Teacher - brancher Claude Desktop"; Filename: "{app}\Brancher Claude Desktop.txt"
Name: "{autodesktop}\Guitar Teacher"; Filename: "{app}\GuitarTeacher.App.exe"; Tasks: desktopicon

[UninstallDelete]
Type: files; Name: "{app}\Brancher Claude Desktop.txt"

[Run]
Filename: "{app}\GuitarTeacher.App.exe"; Description: "Lancer Guitar Teacher"; Flags: nowait postinstall skipifsilent

[Code]
// Lot 16: the Claude Desktop configuration, with this computer's path to the app already written in.
procedure CurStepChanged(CurStep: TSetupStep);
var
  Exe: String;
  Lines: TArrayOfString;
begin
  if CurStep <> ssPostInstall then
    exit;
  Exe := ExpandConstant('{app}\GuitarTeacher.App.exe');
  StringChangeEx(Exe, '\', '\\', True);
  SetArrayLength(Lines, 22);
  Lines[0] := 'BRANCHER CLAUDE DESKTOP À GUITAR TEACHER';
  Lines[1] := '';
  Lines[2] := 'Claude lit alors les partitions PDF et les range dans la bibliothèque (mode opératoire, chapitre 9).';
  Lines[3] := '';
  Lines[4] := '1. Dans Claude Desktop : menu Paramètres, puis Développeur, puis « Modifier la config ».';
  Lines[5] := '   Le fichier claude_desktop_config.json s''ouvre.';
  Lines[6] := '2. S''il est vide ou ne contient que { }, le remplacer par tout le bloc ci-dessous.';
  Lines[7] := '   S''il contient déjà du texte, ajouter la partie "mcpServers" juste après la première accolade {,';
  Lines[8] := '   suivie d''une virgule (ou demander de l''aide à Claude en lui collant le fichier).';
  Lines[9] := '3. Enregistrer, puis quitter complètement Claude Desktop (icône près de l''horloge, Quitter) et le relancer.';
  Lines[10] := '';
  Lines[11] := '{';
  Lines[12] := '  "mcpServers": {';
  Lines[13] := '    "guitar-teacher": {';
  Lines[14] := '      "command": "' + Exe + '",';
  Lines[15] := '      "args": ["--mcp-stdio"]';
  Lines[16] := '    }';
  Lines[17] := '  }';
  Lines[18] := '}';
  Lines[19] := '';
  Lines[20] := 'Si Guitar Teacher n''est pas ouvert, Claude l''ouvre au premier usage.';
  Lines[21] := '';
  SaveStringsToUTF8File(ExpandConstant('{app}\Brancher Claude Desktop.txt'), Lines, False);
end;
