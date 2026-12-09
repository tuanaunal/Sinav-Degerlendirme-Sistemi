# SDS'nin API (5080) ve arayüz (5173) süreçlerini kapatır. Veritabanı açık kalır (bir sonraki açılış hızlı olur).
$host.UI.RawUI.WindowTitle = 'SDS - Durdur'
foreach ($port in 5080, 5173) {
    $surecler = Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue | Select-Object -ExpandProperty OwningProcess -Unique
    foreach ($id in $surecler) {
        try {
            # Süreç ağacıyla birlikte (dotnet run / npm altındaki süreçler) kapatılır
            & taskkill.exe /PID $id /T /F | Out-Null
            Write-Host "  Port $port kapatıldı." -ForegroundColor Green
        } catch { }
    }
}
Write-Host '  SDS durduruldu.' -ForegroundColor Yellow
Start-Sleep -Seconds 2
