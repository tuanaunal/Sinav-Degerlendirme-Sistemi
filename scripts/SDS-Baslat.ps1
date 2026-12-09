# SDS - Sınav Değerlendirme Sistemi'ni tek tıkla başlatır: veritabanı, API ve arayüz çalıştırılır,
# hazır olunca sistem uygulama penceresinde açılır. Masaüstündeki "SDS - Sınav Değerlendirme Sistemi" kısayolu bunu çalıştırır.
# Zaten çalışan bölümler yeniden başlatılmaz; ikinci kez çalıştırmak yalnızca pencereyi açar.
$ErrorActionPreference = 'Stop'
$kok = Split-Path -Parent $PSScriptRoot
$adres = 'http://localhost:5173/giris'
$host.UI.RawUI.WindowTitle = 'SDS - Sınav Değerlendirme Sistemi'
# Sorun olursa ayrıntı için: yerel\sds-baslat.log (git'e eklenmez)
New-Item -ItemType Directory -Force (Join-Path $kok 'yerel') | Out-Null
try { Start-Transcript -Path (Join-Path $kok 'yerel\sds-baslat.log') -Force | Out-Null } catch { }

function Yaz($metin, $renk = 'Gray') { Write-Host "  $metin" -ForegroundColor $renk }
function PortAcik($port) {
    # Vite yalnızca IPv6 (::1) üzerinde dinleyebilir; iki adres de denenir
    foreach ($ip in '127.0.0.1', '::1') {
        try { $c = New-Object Net.Sockets.TcpClient($ip, $port); $c.Close(); return $true } catch { }
    }
    return $false
}
function Bekle($ad, $kontrol, $sure) {
    $bitis = (Get-Date).AddSeconds($sure)
    while ((Get-Date) -lt $bitis) {
        if (& $kontrol) { Yaz "$ad hazır." 'Green'; return }
        Start-Sleep -Milliseconds 800
    }
    throw "$ad $sure saniyede başlamadı. Ayrıntı için küçültülmüş '$ad' penceresine bakın."
}

Write-Host ''
Write-Host '  SELÇUK ÜNİVERSİTESİ · SINAV DEĞERLENDİRME SİSTEMİ' -ForegroundColor Yellow
Write-Host '  ------------------------------------------------' -ForegroundColor DarkGray

try {
    # 1. Veritabanı
    Yaz 'Veritabanı (PostgreSQL) başlatılıyor...'
    $ErrorActionPreference = 'Continue'
    $vt = & (Join-Path $PSScriptRoot 'veritabani-baslat.ps1') 6>&1 | Out-String
    $vtKod = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    if ($vtKod -ne 0 -and -not (PortAcik 5432)) { throw "Veritabanı başlatılamadı. $($vt.Trim())" }
    Bekle 'Veritabanı' { PortAcik 5432 } 30

    # 2. API (ASP.NET Core, port 5080)
    if (PortAcik 5080) { Yaz 'API zaten çalışıyor.' 'Green' }
    else {
        Yaz 'API başlatılıyor (ilk açılış 20-40 saniye sürebilir)...'
        Start-Process -FilePath 'cmd.exe' -ArgumentList '/c', 'title SDS API & dotnet run --project backend\Sds.Api' -WorkingDirectory $kok -WindowStyle Minimized
        Bekle 'API' {
            try { (Invoke-WebRequest -UseBasicParsing -Uri 'http://localhost:5080/api/saglik' -TimeoutSec 3).StatusCode -eq 200 } catch { $false }
        } 180
    }

    # 3. Arayüz (Vite, port 5173)
    if (PortAcik 5173) { Yaz 'Arayüz zaten çalışıyor.' 'Green' }
    else {
        Yaz 'Arayüz başlatılıyor...'
        Start-Process -FilePath 'cmd.exe' -ArgumentList '/c', 'title SDS Arayuz & npm --prefix frontend run dev' -WorkingDirectory $kok -WindowStyle Minimized
        Bekle 'Arayüz' { PortAcik 5173 } 90
    }

    # 4. Uygulama penceresi: Edge veya Chrome "uygulama" kipinde (adres çubuğu olmadan), yoksa varsayılan tarayıcı
    $edge = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
    $chrome = @("$env:ProgramFiles\Google\Chrome\Application\chrome.exe", "${env:ProgramFiles(x86)}\Google\Chrome\Application\chrome.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
    $tarayici = if ($edge) { $edge } elseif ($chrome) { $chrome } else { $null }
    if ($tarayici) { Start-Process -FilePath $tarayici -ArgumentList "--app=$adres", '--start-maximized' }
    else { Start-Process $adres }

    Write-Host ''
    Yaz 'Sistem açıldı. Bu pencere 5 saniye sonra kapanır.' 'Green'
    Yaz 'Sistemi kapatmak için masaüstündeki "SDS - Durdur" kısayolunu kullanın.' 'DarkGray'
    Start-Sleep -Seconds 5
}
catch {
    Write-Host ''
    Yaz "HATA: $($_.Exception.Message)" 'Red'
    Yaz 'Pencereyi kapatmak için bir tuşa basın.'
    try { [void][Console]::ReadKey($true) } catch { Start-Sleep -Seconds 30 }
    exit 1
}
