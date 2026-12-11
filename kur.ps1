# Winlight kurulumu: derler, uygulamayı %LOCALAPPDATA%\Winlight'a kopyalar, başlangıca ekler ve başlatır;
# dizin hizmetini kurar (yalnızca ilk kez / Servis.cs değiştiğinde Windows izin ister).
# -HizmetYok: hizmet adımını atla (izin penceresi çıkmaz; Winlight daha yavaş klasör taramasıyla çalışır).
param([switch]$HizmetYok)
$ErrorActionPreference = 'Stop'
$kaynak = $PSScriptRoot
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
$derleme = Join-Path $kaynak 'build'
New-Item -ItemType Directory -Force $derleme | Out-Null

Write-Host 'Derleniyor...'
& $csc /nologo /target:exe /optimize+ /codepage:65001 "/out:$derleme\WinlightServis.exe" "$kaynak\Servis.cs"
if ($LASTEXITCODE -ne 0) { throw 'Hizmet derlenemedi' }
$wpf = @("/r:$fw\WPF\PresentationCore.dll", "/r:$fw\WPF\PresentationFramework.dll", "/r:$fw\WPF\WindowsBase.dll", "/r:$fw\System.Xaml.dll")
# Gemini anahtarı: Anahtar.cs (kişisel, git'e girmez) yoksa boş örnek derlenir; yapay zekâ yıldızı o zaman görünmez.
$anahtarDosyasi = if (Test-Path (Join-Path $kaynak 'Anahtar.cs')) { 'Anahtar.cs' } else { 'Anahtar.ornek.cs' }
$dosyalar = 'Yerel.cs', 'Dizin.cs', 'Kaynak.cs', 'Arama.cs', 'Yapay.cs', $anahtarDosyasi, 'Ikon.cs', 'Pencere.cs', 'Kisayol.cs', 'Program.cs' | ForEach-Object { Join-Path $kaynak $_ }
& $csc /nologo /target:winexe /unsafe /optimize+ /codepage:65001 "/out:$derleme\Winlight.exe" $wpf $dosyalar
if ($LASTEXITCODE -ne 0) { throw 'Uygulama derlenemedi' }

$uygulamaKlasoru = Join-Path $env:LOCALAPPDATA 'Winlight'
New-Item -ItemType Directory -Force $uygulamaKlasoru | Out-Null
$baslangic = [Environment]::GetFolderPath('Startup')

# Çalışan kopyayı nazikçe kapatır (kapanırken dizini kaydeder); 5 sn içinde kapanmazsa durdurur. Yalnızca bu yoldaki exe.
function Stop-WinlightApp([string]$exe) {
    if (-not (Test-Path $exe)) { return }
    Start-Process $exe -ArgumentList '--kapat' -Wait
    $ad = [IO.Path]::GetFileNameWithoutExtension($exe)
    for ($i = 0; $i -lt 50 -and (Get-Process $ad -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }); $i++) {
        [System.Threading.Thread]::Sleep(100)
    }
    Get-Process $ad -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Stop-Process -Force
}

# ---- Uygulama (kullanıcı) ----
$exe = Join-Path $uygulamaKlasoru 'Winlight.exe'
Stop-WinlightApp $exe
Copy-Item "$derleme\Winlight.exe" $exe -Force

$ws = New-Object -ComObject WScript.Shell
$k = $ws.CreateShortcut((Join-Path $baslangic 'Winlight.lnk'))
$k.TargetPath = $exe
$k.WorkingDirectory = $uygulamaKlasoru
$k.Description = 'Winlight: Win+Space ile Spotlight tarzı arama'
$k.Save()

Start-Process $exe
Write-Host 'Winlight çalışıyor. Win+Space ile açın; Esc ile kapanır.'

# ---- Dizin hizmeti (yönetici) ----
# Derleyici her seferinde farklı bayt üretir (zaman damgası); bu yüzden karşılaştırma Servis.cs'nin özetiyle yapılır,
# izin penceresi yalnızca hizmetin kaynağı değiştiğinde çıkar. Uygulama bu sırada çalışmaya devam eder,
# hizmet hazır olunca kendiliğinden bağlanır.
$hizmetKlasoru = Join-Path $env:ProgramFiles 'Winlight'
$kuruluHizmet = Join-Path $hizmetKlasoru 'WinlightServis.exe'
$ozetDosyasi = Join-Path $uygulamaKlasoru 'servis-kaynak.sha'
$kaynakOzet = (Get-FileHash (Join-Path $kaynak 'Servis.cs')).Hash
$hizmet = Get-Service WinlightIndeks -ErrorAction SilentlyContinue
$gerekli = $true
if ($hizmet -and (Test-Path $kuruluHizmet) -and (Test-Path $ozetDosyasi) -and ((Get-Content $ozetDosyasi -Raw).Trim() -eq $kaynakOzet)) {
    $gerekli = $false
    if ($hizmet.Status -ne 'Running') { try { Start-Service WinlightIndeks } catch { $gerekli = $true } }
}
if ($gerekli -and $HizmetYok) {
    Write-Host 'Dizin hizmeti adımı atlandı.'
}
elseif ($gerekli) {
    Write-Host 'Dizin hizmeti kuruluyor: Windows izin penceresinde "Evet" deyin.'
    try {
        $p = Start-Process powershell.exe -Verb RunAs -Wait -PassThru -ArgumentList @(
            '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$kaynak\servis-kur.ps1`"", '-Kaynak', "`"$derleme\WinlightServis.exe`"")
        if ($p.ExitCode -ne 0) { Write-Warning "Hizmet kurulamadı (çıkış kodu $($p.ExitCode))." }
        else { Set-Content -Path $ozetDosyasi -Value $kaynakOzet -Encoding ASCII; Write-Host 'Dizin hizmeti çalışıyor.' }
    } catch {
        Write-Warning 'İzin verilmedi: Winlight hizmet olmadan (daha yavaş klasör taramasıyla) çalışacak.'
    }
}
Write-Host 'Kuruldu.'
