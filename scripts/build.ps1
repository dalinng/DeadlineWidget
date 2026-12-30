$ErrorActionPreference = 'Stop'

$scriptsDir = $PSScriptRoot
$root       = Split-Path -Parent $scriptsDir
$fw         = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$csc        = Join-Path $fw 'csc.exe'

if (-not (Test-Path $csc)) {
    throw "Khong tim thay C# compiler tai $csc"
}

$outExe = Join-Path $root 'DeadlineWidget.exe'
$oldExe = Join-Path $root 'DeadlineWidget.old.exe'
if (Test-Path $oldExe) { Remove-Item $oldExe -Force -ErrorAction SilentlyContinue }
$tmpOut = Join-Path $root 'DeadlineWidget.new.exe'
$srcDir = Join-Path $root 'src'
$srcFiles = Get-ChildItem -Path $srcDir -Filter '*.cs' -Recurse | Sort-Object FullName | ForEach-Object { $_.FullName }

if ($srcFiles.Count -eq 0) {
    throw "Khong tim thay file .cs nao trong $srcDir"
}

$refs = @(
    (Join-Path $fw 'WPF\PresentationFramework.dll'),
    (Join-Path $fw 'WPF\PresentationCore.dll'),
    (Join-Path $fw 'WPF\WindowsBase.dll'),
    (Join-Path $fw 'System.Xaml.dll'),
    (Join-Path $fw 'System.Windows.Forms.dll'),
    (Join-Path $fw 'System.Drawing.dll'),
    (Join-Path $fw 'System.Core.dll'),
    (Join-Path $fw 'System.dll')
)

$icoFile = Join-Path $root 'assets\app.ico'
$cscArgs = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    '/platform:anycpu',
    '/utf8output',
    "/out:$tmpOut"
)
if (Test-Path $icoFile) { $cscArgs += "/win32icon:$icoFile" }
foreach ($r in $refs) { $cscArgs += "/r:$r" }
foreach ($f in $srcFiles) { $cscArgs += $f }

Write-Host ("Dang bien dich {0} file nguon -> DeadlineWidget.exe..." -f $srcFiles.Count) -ForegroundColor Cyan
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    throw "Bien dich that bai (exit code $LASTEXITCODE)."
}

if (Test-Path $outExe) {
    try {
        Remove-Item $outExe -Force -ErrorAction Stop
    } catch {
        # Running exe on Windows can be safely renamed aside so the new build takes its place cleanly
        Move-Item $outExe $oldExe -Force
    }
}
Move-Item $tmpOut $outExe -Force

$fi = Get-Item $outExe
Write-Host ("Build thanh cong: {0} ({1:N1} KB)" -f $fi.FullName, ($fi.Length / 1KB)) -ForegroundColor Green
if (Get-Process -Name 'DeadlineWidget' -ErrorAction SilentlyContinue) {
    Write-Host 'App dang chay ban cu. Hay thoat (chuot phai icon khay > Thoat) roi mo lai de dung ban moi.' -ForegroundColor Yellow
}
