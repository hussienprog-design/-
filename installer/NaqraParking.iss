; =====================================================================
;  ملف التثبيت لنظام مواقف لشركة نقرة (Inno Setup 6)
;
;  لا تشغّل هذا الملف مباشرة: شغّل build-setup.ps1 فهو ينشر البرنامج
;  ثم يبني منه ملفاً واحداً: installer\Output\NaqraParking-Setup.exe
;
;  ما يفعله ملف التثبيت عند العميل:
;    1) ينسخ البرنامج إلى Program Files\NaqraParking
;    2) يكتشف SQL Server المثبت على الجهاز ويكتب connection.txt
;    3) يضع اختصاراً على سطح المكتب وفي قائمة ابدأ
;    4) يضيف "إلغاء التثبيت" في إعدادات ويندوز
;  قاعدة البيانات نفسها ينشئها البرنامج تلقائياً عند أول تشغيل.
; =====================================================================

#define AppName      "نظام مواقف لشركة نقرة"
#define AppExe       "NaqraParking.exe"
#define AppCompany   "شركة نقرة"
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
; مجلد البرنامج بعد النشر (يمرره build-setup.ps1)
#ifndef PublishDir
  #define PublishDir "..\publish\NaqraParking"
#endif

[Setup]
; معرّف ثابت: لا تغيّره، حتى تُحدَّث النسخة القديمة بدل تثبيت نسخة ثانية
AppId={{4F2CC386-2708-4D78-87FC-DE21735A0BDD}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppCompany}
AppCopyright=© شركة نقرة - جميع الحقوق محفوظة
DefaultDirName={autopf}\NaqraParking
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
OutputDir=Output
OutputBaseFilename=NaqraParking-Setup-{#AppVersion}
SetupIconFile=..\src\ParkingSystem.App\Resources\app.ico
WizardStyle=modern
WizardImageFile=wizard-large.bmp
WizardSmallImageFile=wizard-small.bmp
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
; يغلق البرنامج إذا كان مفتوحاً أثناء التحديث
CloseApplications=yes
ShowLanguageDialog=no

[Languages]
#if FileExists(CompilerPath + "Languages\Arabic.isl")
Name: "ar"; MessagesFile: "compiler:Languages\Arabic.isl"
#endif
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
SqlTitle=قاعدة البيانات
SqlDesc=اسم SQL Server الذي سيعمل عليه النظام
SqlFound=تم العثور على SQL Server على هذا الجهاز. اترك الاسم كما هو إلا إذا كنت تعرف غيره.
SqlMissing=تنبيه: لم يُعثر على SQL Server على هذا الجهاز.%nثبّت SQL Server Express (اختر Basic) قبل تشغيل النظام، ويمكنك إكمال هذا التثبيت الآن.
SqlLabel=اسم الخادم:
DesktopIcon=اختصار على سطح المكتب
RunApp=تشغيل النظام الآن

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"

[Files]
; كل ملفات البرنامج المنشورة، ما عدا connection.txt فهو يُكتب من صفحة قاعدة البيانات
Source: "{#PublishDir}\*"; DestDir: "{app}"; Excludes: "connection.txt,*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\connection.txt"

[Code]
var
  SqlPage: TInputQueryWizardPage;

{ يبحث في سجل ويندوز عن نسخ SQL Server المثبتة }
function DetectSqlServer(): String;
var
  Dummy: String;
begin
  Result := '';
  if RegQueryStringValue(HKLM64, 'SOFTWARE\Microsoft\Microsoft SQL Server\Instance Names\SQL', 'SQLEXPRESS', Dummy) then
    Result := 'localhost\SQLEXPRESS'
  else if RegQueryStringValue(HKLM64, 'SOFTWARE\Microsoft\Microsoft SQL Server\Instance Names\SQL', 'MSSQLSERVER', Dummy) then
    Result := 'localhost';
end;

procedure InitializeWizard();
var
  Found: String;
begin
  Found := DetectSqlServer();
  if Found <> '' then
    SqlPage := CreateInputQueryPage(wpSelectTasks, CustomMessage('SqlTitle'), CustomMessage('SqlDesc'), CustomMessage('SqlFound'))
  else
    SqlPage := CreateInputQueryPage(wpSelectTasks, CustomMessage('SqlTitle'), CustomMessage('SqlDesc'), CustomMessage('SqlMissing'));
  SqlPage.Add(CustomMessage('SqlLabel'), False);
  if Found <> '' then
    SqlPage.Values[0] := Found
  else
    SqlPage.Values[0] := 'localhost\SQLEXPRESS';
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = SqlPage.ID) and (Trim(SqlPage.Values[0]) = '') then
  begin
    MsgBox(CustomMessage('SqlLabel'), mbError, MB_OK);
    Result := False;
  end;
end;

{ بعد نسخ الملفات: يكتب connection.txt بجانب البرنامج }
procedure CurStepChanged(CurStep: TSetupStep);
var
  Lines: TArrayOfString;
begin
  if CurStep = ssPostInstall then
  begin
    SetArrayLength(Lines, 3);
    Lines[0] := '# Database connection (written by setup). Change Server= if SQL Server is on another name.';
    Lines[1] := '#';
    Lines[2] := 'Server=' + Trim(SqlPage.Values[0]) +
                ';Database=ParkingDB;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=60';
    SaveStringsToUTF8File(ExpandConstant('{app}\connection.txt'), Lines, False);
  end;
end;
