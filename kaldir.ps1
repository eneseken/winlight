# Winlight'ı kaldırır: uygulamayı kapatır, başlangıçtan çıkarır, dosyalarını siler; dizin hizmetini (yönetici izniyle) kaldırır.
$kaynak = $PSScriptRoot
$uygulamaKlasoru = Join-Path $env:LOCALAPPDATA 'Winlight'
$exe = Join-Path $uygulamaKlasoru 'Winlight.exe'
if (Test-Path $exe) {
    Start-Process $exe -ArgumentList '--kapat' -Wait
    for ($i = 0; $i -lt 50 -and (Get-Process Winlight -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }); $i++) {
        [System.Threading.Thread]::Sleep(100)
    }
    Get-Process Winlight -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Stop-Process -Force
}
Remove-Item (Join-Path ([Environment]::GetFolderPath('Startup')) 'Winlight.lnk') -Force -ErrorAction SilentlyContinue
Remove-Item $uygulamaKlasoru -Recurse -Force -ErrorAction SilentlyContinue

if (Get-Service WinlightIndeks -ErrorAction SilentlyContinue) {
    Write-Host 'Dizin hizmeti kaldırılıyor: Windows izin penceresinde "Evet" deyin.'
    try {
        Start-Process powershell.exe -Verb RunAs -Wait -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$kaynak\servis-kaldir.ps1`"")
    } catch { Write-Warning 'İzin verilmedi; hizmet yerinde kaldı.' }
}
Write-Host 'Winlight kaldırıldı.'
