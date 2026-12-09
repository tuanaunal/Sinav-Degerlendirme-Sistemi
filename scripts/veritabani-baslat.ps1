# Yerel PostgreSQL 16 sunucusunu başlatır (bilgisayar yeniden başladıktan sonra çalıştırın).
# Not: Türkçe Windows yerel ayarında kurulum sihirbazının initdb adımı hata verdiği için
# veri klasörü "C" yerel ayarıyla kullanıcı klasöründe oluşturulmuştur.
# Veri klasörü paketli bir uygulamanın (ör. Claude masaüstü) içinden oluşturulduysa Windows onu
# %LOCALAPPDATA%\Packages\<paket>\LocalCache\Local altına yönlendirir; masaüstü kısayolu oradan da bulur.
$pgBin = "C:\Program Files\PostgreSQL\16\bin"

$adaylar = @(Join-Path $env:LOCALAPPDATA "PostgreSQL\16")
$adaylar += Get-ChildItem (Join-Path $env:LOCALAPPDATA "Packages") -Directory -ErrorAction SilentlyContinue |
    ForEach-Object { Join-Path $_.FullName "LocalCache\Local\PostgreSQL\16" }
$kok = $adaylar | Where-Object { Test-Path (Join-Path $_ "data\PG_VERSION") } | Select-Object -First 1
if (-not $kok) {
    Write-Host "PostgreSQL veri klasörü bulunamadı. Aranan yerler:" -ForegroundColor Red
    $adaylar | ForEach-Object { Write-Host "  $_\data" }
    exit 1
}
$veri = Join-Path $kok "data"
$log = Join-Path $kok "postgres.log"

$eski = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
& "$pgBin\pg_ctl.exe" -D $veri status *> $null
$durum = $LASTEXITCODE
$ErrorActionPreference = $eski
if ($durum -eq 0) {
    Write-Host "PostgreSQL zaten çalışıyor."
    exit 0
}

# -Wait kullanılmaz: Windows PowerShell alt süreçleri de bekler, sunucu açık kaldıkça komut hiç bitmez
Start-Process -FilePath "$pgBin\pg_ctl.exe" -ArgumentList @("-D", "`"$veri`"", "-l", "`"$log`"", "start") -WindowStyle Hidden
for ($i = 0; $i -lt 60; $i++) {
    if (Get-NetTCPConnection -LocalPort 5432 -State Listen -ErrorAction SilentlyContinue) {
        Write-Host "PostgreSQL başlatıldı (port 5432)."
        exit 0
    }
    Start-Sleep -Milliseconds 500
}
Write-Host "PostgreSQL 30 saniyede başlamadı; günlük: $log" -ForegroundColor Red
exit 1
