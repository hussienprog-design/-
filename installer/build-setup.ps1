# =====================================================================
#  يبني ملف التثبيت NaqraParking-Setup.exe بخطوة واحدة
#
#  التشغيل (من مجلد المشروع):
#      powershell -ExecutionPolicy Bypass -File installer\build-setup.ps1
#
#  الخطوات:
#    1) يتأكد أن المفتاح العام للاشتراكات موجود
#    2) ينشر البرنامج كاملاً مع .NET (لا يحتاج العميل تثبيت .NET)
#    3) يتأكد أن المفتاح الخاص private.key ليس ضمن الملفات
#    4) يثبّت Inno Setup إذا لم يكن مثبتاً (مجاني)
#    5) يبني ملف التثبيت في installer\Output
# =====================================================================
$ErrorActionPreference = 'Stop'
$root       = Split-Path -Parent $PSScriptRoot
$appProject = Join-Path $root 'src\ParkingSystem.App\ParkingSystem.App.csproj'
$publishDir = Join-Path $root 'publish\NaqraParking'
$publicKey  = Join-Path $root 'src\ParkingSystem.Core\license-public.key'

function Step($text) { Write-Host ""; Write-Host "==> $text" -ForegroundColor Cyan }

# 1) المفتاح العام: بدونه لا يقبل البرنامج أي مفتاح اشتراك
Step 'التحقق من المفتاح العام للاشتراكات'
if (-not (Test-Path $publicKey)) {
    throw "الملف غير موجود: $publicKey`nافتح برنامج إدارة الاشتراكات > مفاتيح التوقيع > حفظ المفتاح العام في المشروع."
}

# رقم الإصدار من ملف المشروع
[xml]$csproj = Get-Content $appProject -Encoding UTF8
$version = ($csproj.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
if (-not $version) { $version = '1.0.0' }
Write-Host "الإصدار: $version"

# 2) النشر
Step 'نشر البرنامج (Release, win-x64, self-contained)'
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
dotnet publish $appProject -c Release -r win-x64 --self-contained true -o $publishDir
if ($LASTEXITCODE -ne 0) { throw 'فشل النشر' }

# 3) أمان: المفتاح الخاص لا يخرج أبداً مع البرنامج
Step 'التأكد من عدم وجود المفتاح الخاص'
$leak = Get-ChildItem $publishDir -Recurse -Include 'private.key','naqra-private*.key'
if ($leak) { throw "تم إيقاف البناء: يوجد مفتاح خاص داخل ملفات البرنامج: $($leak.FullName)" }
Write-Host 'سليم: لا يوجد private.key'

# 4) Inno Setup
Step 'البحث عن Inno Setup'
function Find-Iscc {
    $paths = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    )
    return $paths | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
}
$iscc = Find-Iscc
if (-not $iscc) {
    Write-Host 'غير مثبت، جارٍ تثبيته عبر winget...'
    winget install --id JRSoftware.InnoSetup -e --silent --accept-package-agreements --accept-source-agreements
    $iscc = Find-Iscc
}
if (-not $iscc) { throw 'لم يُعثر على Inno Setup. نزّله من https://jrsoftware.org/isdl.php ثم أعد التشغيل.' }
Write-Host "تم: $iscc"

# 5) البناء
Step 'بناء ملف التثبيت'
& $iscc "/DPublishDir=$publishDir" "/DAppVersion=$version" (Join-Path $PSScriptRoot 'NaqraParking.iss')
if ($LASTEXITCODE -ne 0) { throw 'فشل بناء ملف التثبيت' }

$setup = Join-Path $PSScriptRoot "Output\NaqraParking-Setup-$version.exe"
$sizeMb = [math]::Round((Get-Item $setup).Length / 1MB, 1)
Write-Host ""
Write-Host "تم بنجاح: $setup ($sizeMb MB)" -ForegroundColor Green
