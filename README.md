# Winlight

Windows için macOS Spotlight tarzı arama. **Win + Space** ile açılır ve dosyaları, Everything'in yöntemiyle, siz yazarken bulur.

*Spotlight-style search for Windows (Win + Space) with an Everything-style NTFS index. The app and this page are in Turkish.*

![Koyu görünüm](docs/koyu.png)

![Açık görünüm](docs/acik.png)

## Neler var

- **Anında dosya ve klasör araması:** Dizin, NTFS ana dosya tablosundan (MFT) kurulur ve değişiklik günlüğüyle (USN Journal) güncel kalır.
- **Uygulamalar ve Windows ayarları** aynı listede çıkar.
- **Hesap makinesi:** `128*4+12` yazın. Enter'a basınca sonuç panoya kopyalanır.
- **Yol:** `C:\Windows` gibi var olan bir yol yazarsanız en üstte çıkar.
- **Web'de ara:** Listenin sonunda her zaman bir Google araması satırı vardır.
- **Öğrenir:** Sık açtıklarınız sonraki aramalarda öne çıkar.
- **Buzlu cam:** Panel, arkasındaki ekranı bulanıklaştırır. Açık, koyu ve otomatik görünüm seçilebilir.

## Kurulum

Gerekenler: Windows 10 veya 11 (64 bit) ve NTFS sürücü. Gereken .NET Framework Windows'ta zaten var, başka bir şey indirmeniz gerekmez. Windows 10'da denendi.

1. Depoyu indirin (**Code → Download ZIP**) ve bir klasöre çıkarın.
2. `Kur.cmd`'ye çift tıklayın.

`Kur.cmd` kodu Windows'un kendi C# derleyicisiyle derler. Winlight'ı `%LOCALAPPDATA%\Winlight` klasörüne kopyalar ve oturum açılınca başlaması için Başlangıç klasörüne kısayol ekler. Sonra dizin hizmetini kurar; bunun için Windows bir kez yönetici izni ister.

Yönetici izni vermeden de kurabilirsiniz. Bu durumda Winlight sürücüleri kendisi tarar, bu da daha yavaştır:

```
powershell -ExecutionPolicy Bypass -File kur.ps1 -HizmetYok
```

Kaldırmak için `Kaldir.cmd`'ye çift tıklayın.

## Kullanım

| Tuş | Ne yapar |
|---|---|
| Win + Space | Açar / kapatır |
| ↑ ↓, PageUp, PageDown | Sonuçlarda gezer |
| Enter | Seçileni açar |
| Ctrl + Enter | Dosyayı bulunduğu klasörde gösterir |
| Tab veya → | Önerilen tamamlamayı alır |
| Ctrl + 1…4 | Sonuçları türe göre süzer (Uygulamalar, Klasörler, Belgeler…) |
| Ctrl + Shift + C | Seçili sonucun yolunu kopyalar |
| Esc | Önce süzgeci kaldırır, sonra yazıyı siler, sonra paneli kapatır |

Bir dosyaya sağ tıklayınca *Aç*, *Dosya konumunu aç* ve *Yolu kopyala* seçenekleri çıkar.

Winlight, Win + Space'in klavye dilini değiştirme işini devralır. Dil değiştirmek için Alt + Shift'i kullanabilirsiniz.

### Görünüm

![Sağ tık menüsü](docs/menu.png)

Açık, koyu ya da otomatik görünüm seçilebilir; otomatik, Windows'un uygulama temasına uyar. Seçmek için panele sağ tıklayın ya da arama kutusuna `koyu`, `açık` veya `otomatik` yazın.

## Nasıl çalışır

- **Dizin hizmeti (`WinlightIndeks`):** LocalSystem olarak çalışan küçük bir Windows hizmetidir.
  - NTFS sürücülerin MFT'sini `FSCTL_ENUM_USN_DATA` ile okur, sonra USN günlüğünden (`FSCTL_READ_USN_JOURNAL`) yalnızca değişiklikleri alır.
  - Uygulamaya `\\.\pipe\WinlightServis` kanalı üzerinden yalnızca dosya kayıtlarını (ad, üst klasör, öznitelik) verir.
  - Dosya içeriği okumaz ve diske bir şey yazmaz. Kanala yalnızca bilgisayarda oturum açmış kullanıcılar bağlanabilir.
- **Uygulama (`Winlight.exe`):** Dizini bellekte tutar ve `%LOCALAPPDATA%\Winlight` altına kaydeder.
  - Sonraki açılışta dizin kayıttan yüklenir; 800 bin kayıtlık bir dizin yaklaşık 35 ms sürer. Aradaki değişiklikler USN günlüğünden tamamlanır.
  - Bellek kullanımı dosya sayısına bağlıdır; 800 bin kayıtta 150 MB civarındadır.
- **Hizmet yoksa:** Sabit sürücüler klasör klasör taranır ve değişiklikler izlenir.
- **Arayüz:** Kodla kurulmuş WPF. Buzlu cam etkisi için panelin arkasındaki ekran görüntüsü küçültülür ve bulanıklaştırılır.

## Gizlilik

Winlight internete bağlanmaz. Tek istisna, "web'de ara" satırını seçtiğinizde varsayılan tarayıcınızda açılan Google aramasıdır. Ayarlar, kullanım geçmişi, günlük ve dizin yalnızca `%LOCALAPPDATA%\Winlight` klasöründe durur.

## Derleme

Kod C# 5 ile yazıldı. Windows'taki .NET Framework 4 derleyicisiyle (`csc.exe`) derlenir; Visual Studio gerekmez. Derleme komutları `kur.ps1` içindedir, çıktı `build\` klasörüne gider.

| Dosya | İçerik |
|---|---|
| `Servis.cs` | Dizin hizmeti |
| `Dizin.cs` | Bellekteki dizin, diske kaydetme ve yükleme |
| `Kaynak.cs` | Hizmet bağlantısı, klasör taraması, değişiklik izleme |
| `Arama.cs` | Eşleştirme, sıralama, hesap makinesi |
| `Pencere.cs` | Arayüz, görünümler, buzlu cam |
| `Ikon.cs`, `Kisayol.cs`, `Yerel.cs`, `Program.cs` | Simgeler, Win + Space, Windows API çağrıları, giriş noktası |

Bu sayfadaki görüntüler ekran dışında, sahte bir duvar kâğıdı üzerinde çizildi. Aşağıdaki komut paneli `koyu.icerik.png` dosyasına, sağ tık menüsünü de `koyu.menu.png` dosyasına çizer:

```
build\Winlight.exe --ekran=koyu.png --gizli --tema=koyu --sorgu=koyu --menu
```
