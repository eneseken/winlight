# Yönetici olarak çalışır (kur.ps1 başlatır): WinlightServis'i Program Files'a kopyalar, Windows hizmeti olarak kurar.
param([Parameter(Mandatory = $true)][string]$Kaynak)
$ErrorActionPreference = 'Stop'
$ad = 'WinlightIndeks'
$klasor = Join-Path $env:ProgramFiles 'Winlight'
$hedef = Join-Path $klasor 'WinlightServis.exe'
try {
    $hizmet = Get-Service $ad -ErrorAction SilentlyContinue
    if ($hizmet -and $hizmet.Status -ne 'Stopped') {
        Stop-Service $ad -Force
        $hizmet.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(20))
    }
    New-Item -ItemType Directory -Force $klasor | Out-Null
    Copy-Item $Kaynak $hedef -Force
    if (-not $hizmet) {
        New-Service -Name $ad -BinaryPathName ('"' + $hedef + '"') -DisplayName 'Winlight Dizin Hizmeti' `
            -Description 'Winlight araması için NTFS dosya tablosunu ve değişiklik günlüğünü okur (yalnızca dosya adları).' `
            -StartupType Automatic | Out-Null
        & sc.exe failure $ad reset= 86400 actions= restart/5000/restart/10000/restart/60000 | Out-Null
    }
    Start-Service $ad
    & $hedef --test 2>&1 | Out-File (Join-Path $klasor 'test.txt') -Encoding utf8
    exit 0
}
catch {
    $hataDosyasi = if (Test-Path $klasor) { Join-Path $klasor 'kurulum-hata.txt' } else { Join-Path $env:TEMP 'Winlight-kurulum-hata.txt' }
    ($_ | Out-String) | Out-File $hataDosyasi -Encoding utf8
    exit 1
}
