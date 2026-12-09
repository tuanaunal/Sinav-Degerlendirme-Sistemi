# Masaüstüne "SDS - Sınav Değerlendirme Sistemi" (başlat) ve "SDS - Durdur" kısayollarını oluşturur.
# Bir kez çalıştırmak yeterlidir:  powershell -ExecutionPolicy Bypass -File scripts\kisayol-olustur.ps1
$scripts = $PSScriptRoot
$masaustu = [Environment]::GetFolderPath('Desktop')
$kabuk = New-Object -ComObject WScript.Shell
$ps = "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"

foreach ($k in @(
    @{ Ad = 'SDS - Sınav Değerlendirme Sistemi'; Betik = 'SDS-Baslat.ps1'; Aciklama = 'Selçuk Üniversitesi Sınav Değerlendirme Sistemini başlatır ve açar' },
    @{ Ad = 'SDS - Durdur'; Betik = 'SDS-Durdur.ps1'; Aciklama = 'Sınav Değerlendirme Sistemini kapatır' }
)) {
    $l = $kabuk.CreateShortcut((Join-Path $masaustu "$($k.Ad).lnk"))
    $l.TargetPath = $ps
    $l.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $scripts $k.Betik)`""
    $l.WorkingDirectory = Split-Path -Parent $scripts
    $l.IconLocation = (Join-Path $scripts 'sds.ico')
    $l.Description = $k.Aciklama
    $l.Save()
    Write-Host "Oluşturuldu: $($k.Ad)"
}
