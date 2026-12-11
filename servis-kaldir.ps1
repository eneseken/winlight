# Yönetici olarak çalışır (kaldir.ps1 başlatır): Winlight dizin hizmetini durdurur, siler ve dosyalarını kaldırır.
$ad = 'WinlightIndeks'
$hizmet = Get-Service $ad -ErrorAction SilentlyContinue
if ($hizmet) {
    if ($hizmet.Status -ne 'Stopped') {
        Stop-Service $ad -Force -ErrorAction SilentlyContinue
        try { $hizmet.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(20)) } catch { }
    }
    & sc.exe delete $ad | Out-Null
}
Remove-Item (Join-Path $env:ProgramFiles 'Winlight') -Recurse -Force -ErrorAction SilentlyContinue
