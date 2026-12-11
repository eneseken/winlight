// Spotlight (macOS Tahoe) tarzı arama penceresi: buzlu cam arka plan, büyük arama çubuğu,
// beyaz "hap" içinde satır içi tamamlama, kategori çipleri ve iki satırlı sonuç listesi.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Winlight
{
    sealed class Tema
    {
        public bool Koyu, Saydam;
        public string Secim_, Imza;   // tercih (otomatik/acik/koyu) ve değişikliği anlamak için özet
        public double GolgeOpaklik;
        public Brush Duz, Ton, Parilti, DisCerceve, Cerceve, Yazi, Soluk, Silik, Ayirac, Secim, Ustunde, Vurgu,
            Hap, HapYazi, Cip, CipYazi, CipSecili, CipSeciliYazi, Rozet, RozetYazi, RozetCerceve;
        public Color Menu, MenuCerceve, MenuUstunde, MenuAyirac, MenuYazi;

        public const string Otomatik = "otomatik", Acik = "acik", KoyuSecim = "koyu";

        public static string Tercih()
        {
            string s = (Tercihler.Al("tema", Otomatik) ?? "").ToLowerInvariant();
            return s == Acik || s == KoyuSecim ? s : Otomatik;
        }

        static int Oku(string yol, string ad, int varsayilan)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(yol))
                {
                    object v = k == null ? null : k.GetValue(ad);
                    return v is int ? (int)v : varsayilan;
                }
            }
            catch { return varsayilan; }
        }

        static Color Renk(uint argb)
        {
            return Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
        }

        static Brush F(uint argb)
        {
            var b = new SolidColorBrush(Renk(argb));
            b.Freeze();
            return b;
        }

        // Camın üst kenarındaki hafif parlama (yüksekliğe bağlı değil: hep üstteki ~140 piksel).
        static Brush Parlama(uint ust)
        {
            var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 140), MappingMode = BrushMappingMode.Absolute };
            b.GradientStops.Add(new GradientStop(Renk(ust), 0));
            b.GradientStops.Add(new GradientStop(Renk(ust & 0x00FFFFFF), 1));
            b.Freeze();
            return b;
        }

        // Görünüm: tercih "otomatik" ise Windows'un uygulama moduna (Ayarlar › Renkler) uyar.
        public static Tema Olustur()
        {
            const string kisisel = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
            var t = new Tema();
            t.Secim_ = Tercih();
            if (t.Secim_ == Acik) t.Koyu = false;
            else if (t.Secim_ == KoyuSecim) t.Koyu = true;
            else
            {
                int acik = Oku(kisisel, "AppsUseLightTheme", -1);
                if (acik < 0) acik = Oku(kisisel, "SystemUsesLightTheme", 1);
                t.Koyu = acik == 0;
            }
            t.Saydam = Oku(kisisel, "EnableTransparency", 1) != 0;
            uint vurgu = unchecked((uint)Oku(@"Software\Microsoft\Windows\DWM", "AccentColor", unchecked((int)0xFFD77800)));
            uint r = vurgu & 0xFF, g = (vurgu >> 8) & 0xFF, b = (vurgu >> 16) & 0xFF;
            t.Vurgu = F(0xFF000000 | (r << 16) | (g << 8) | b);
            t.Imza = t.Secim_ + "|" + t.Koyu + "|" + t.Saydam + "|" + vurgu.ToString("X");
            if (t.Koyu)
            {
                // macOS Tahoe koyu Spotlight: koyu füme cam, beyaz yazı, ince açık kenar, beyaz-saydam seçim.
                t.Duz = F(0xFF232325); t.Ton = F(0xC21C1C1F); t.GolgeOpaklik = 0.6;
                t.Parilti = Parlama(0x14FFFFFF);
                t.DisCerceve = F(0x8C000000); t.Cerceve = F(0x29FFFFFF);
                t.Yazi = F(0xF2FFFFFF); t.Soluk = F(0x99FFFFFF); t.Silik = F(0x5CFFFFFF); t.Ayirac = F(0x1AFFFFFF);
                t.Secim = F(0x24FFFFFF); t.Ustunde = F(0x10FFFFFF);
                t.Hap = F(0x33FFFFFF); t.HapYazi = F(0xFFFFFFFF);
                t.Cip = F(0x14FFFFFF); t.CipYazi = F(0xA6FFFFFF); t.CipSecili = F(0x40FFFFFF); t.CipSeciliYazi = F(0xFFFFFFFF);
                t.Rozet = F(0x1AFFFFFF); t.RozetYazi = F(0xD9FFFFFF); t.RozetCerceve = F(0x26FFFFFF);
                t.Menu = Renk(0xF72A2A2D); t.MenuCerceve = Renk(0x33FFFFFF); t.MenuUstunde = Renk(0x24FFFFFF);
                t.MenuAyirac = Renk(0x1FFFFFFF); t.MenuYazi = Renk(0xF2FFFFFF);
            }
            else
            {
                t.Duz = F(0xFFF3F5F7); t.Ton = F(0x94F6F7F9); t.GolgeOpaklik = 0.3;
                t.Parilti = Parlama(0x40FFFFFF);
                t.DisCerceve = F(0x24000000); t.Cerceve = F(0xB3FFFFFF);
                t.Yazi = F(0xE6000000); t.Soluk = F(0x8C000000); t.Silik = F(0x61000000); t.Ayirac = F(0x1A000000);
                t.Secim = F(0x17000000); t.Ustunde = F(0x0A000000);
                t.Hap = F(0xD9FFFFFF); t.HapYazi = F(0xE6000000);
                t.Cip = F(0x99FFFFFF); t.CipYazi = F(0x8C000000); t.CipSecili = F(0xFFFFFFFF); t.CipSeciliYazi = F(0xE6000000);
                t.Rozet = F(0xF2FFFFFF); t.RozetYazi = F(0xBF000000); t.RozetCerceve = F(0x1F000000);
                t.Menu = Renk(0xFAF8F9FB); t.MenuCerceve = Renk(0x29000000); t.MenuUstunde = Renk(0x14000000);
                t.MenuAyirac = Renk(0x1A000000); t.MenuYazi = Renk(0xE6000000);
            }
            return t;
        }
    }

    // Buzlu cam: Windows 10'da DWM bulanıklığının köşeleri yuvarlatılamıyor (pencere bölgesini yok sayıyor).
    // Bu yüzden pencere açılmadan hemen önce arkasındaki ekranı alıp kendimiz bulanıklaştırıyoruz:
    // 4 kat küçült, üç geçişli kutu bulanıklığı (≈ Gauss), renkleri biraz canlandır (macOS "vibrancy").
    static class Buzlu
    {
        const int Pay = 40, Kucult = 4, Yaricap = 5;
        const float Doygunluk = 1.45f;

        // (x, y, w, h): camın ekrandaki yeri (fiziksel piksel). alan: dönen görüntünün cama göre yeri.
        public static BitmapSource Yakala(int x, int y, int w, int h, out Rect alan)
        {
            alan = Rect.Empty;
            int W = (w + 2 * Pay) / Kucult * Kucult, H = (h + 2 * Pay) / Kucult * Kucult;
            if (W <= 0 || H <= 0) return null;
            byte[] px = new byte[W * H * 4];
            IntPtr ekran = Yerel.GetDC(IntPtr.Zero);
            IntPtr dc = Yerel.CreateCompatibleDC(ekran);
            IntPtr bmp = Yerel.CreateCompatibleBitmap(ekran, W, H);
            IntPtr eski = Yerel.SelectObject(dc, bmp);
            try
            {
                if (!Yerel.BitBlt(dc, 0, 0, W, H, ekran, x - Pay, y - Pay, 0x00CC0020 | 0x40000000)) return null;
                Yerel.SelectObject(dc, eski);
                eski = IntPtr.Zero;
                var bi = new BITMAPINFO { biSize = 40, biWidth = W, biHeight = -H, biPlanes = 1, biBitCount = 32 };
                if (Yerel.GetDIBits(ekran, bmp, 0, (uint)H, px, ref bi, 0) == 0) return null;
            }
            finally
            {
                if (eski != IntPtr.Zero) Yerel.SelectObject(dc, eski);
                Yerel.DeleteObject(bmp);
                Yerel.DeleteDC(dc);
                Yerel.ReleaseDC(IntPtr.Zero, ekran);
            }
            return Isle(px, W, H, out alan);
        }

        // Deneme (--gizli): ekran yerine renkli bir sahte duvar kâğıdı. Pencere koordinatlarında (sol üst = pencerenin köşesi).
        public static BitmapSource Duvar(int w, int h)
        {
            var dv = new DrawingVisual();
            using (DrawingContext d = dv.RenderOpen())
            {
                d.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x3A, 0x1C, 0x71), Color.FromRgb(0xFF, 0xAF, 0x7B), 35), null, new Rect(0, 0, w, h));
                d.DrawEllipse(new SolidColorBrush(Color.FromRgb(0x00, 0xC6, 0xFF)), null, new Point(w * 0.18, h * 0.3), 150, 150);
                d.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xFF, 0x4E, 0x50)), null, new Point(w * 0.8, h * 0.7), 170, 170);
                d.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xF9, 0xD4, 0x23)), null, new Rect(w * 0.45, h * 0.05, 140, 90));
                d.DrawRectangle(Brushes.White, null, new Rect(w * 0.1, h * 0.62, 260, 34));
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        // Sahte duvar kâğıdının camın arkasına denk gelen kısmını aynı işlemden geçirir. (cx, cy): camın duvardaki yeri.
        public static BitmapSource Sahte(BitmapSource duvar, int cx, int cy, int w, int h, out Rect alan)
        {
            alan = Rect.Empty;
            int W = (w + 2 * Pay) / Kucult * Kucult, H = (h + 2 * Pay) / Kucult * Kucult;
            byte[] px = new byte[W * H * 4];
            var kirp = new CroppedBitmap(duvar, new Int32Rect(Math.Max(0, cx - Pay), Math.Max(0, cy - Pay),
                Math.Min(W, duvar.PixelWidth - Math.Max(0, cx - Pay)), Math.Min(H, duvar.PixelHeight - Math.Max(0, cy - Pay))));
            kirp.CopyPixels(px, W * 4, 0);
            return Isle(px, W, H, out alan);
        }

        // BGRA pikseller (W x H) → küçült, bulanıklaştır, canlandır.
        static BitmapSource Isle(byte[] px, int W, int H, out Rect alan)
        {
            alan = Rect.Empty;
            int sw = W / Kucult, sh = H / Kucult, n = sw * sh, siyah = 0;
            var R = new int[n]; var G = new int[n]; var B = new int[n];
            for (int j = 0; j < sh; j++)
                for (int i = 0; i < sw; i++)
                {
                    int r = 0, g = 0, b = 0;
                    for (int dy = 0; dy < Kucult; dy++)
                    {
                        int o = ((j * Kucult + dy) * W + i * Kucult) * 4;
                        for (int dx = 0; dx < Kucult; dx++, o += 4) { b += px[o]; g += px[o + 1]; r += px[o + 2]; }
                    }
                    int k = j * sw + i;
                    R[k] = r / (Kucult * Kucult); G[k] = g / (Kucult * Kucult); B[k] = b / (Kucult * Kucult);
                    if (r == 0 && g == 0 && b == 0) siyah++;
                }
            if (siyah > n * 0.85) return null;   // kilit ekranı vb.: yakalama başarısız

            var gecici = new int[n];
            for (int gecis = 0; gecis < 3; gecis++)
            {
                KutuBulanik(R, gecici, sw, sh);
                KutuBulanik(G, gecici, sw, sh);
                KutuBulanik(B, gecici, sw, sh);
            }

            var cikis = new byte[n * 4];
            for (int k = 0; k < n; k++)
            {
                float r = R[k], g = G[k], b = B[k];
                float l = 0.2126f * r + 0.7152f * g + 0.0722f * b;
                cikis[k * 4] = Bayt(l + (b - l) * Doygunluk);
                cikis[k * 4 + 1] = Bayt(l + (g - l) * Doygunluk);
                cikis[k * 4 + 2] = Bayt(l + (r - l) * Doygunluk);
                cikis[k * 4 + 3] = 255;
            }
            BitmapSource sonuc = BitmapSource.Create(sw, sh, 96, 96, PixelFormats.Bgr32, null, cikis, sw * 4);
            sonuc.Freeze();
            alan = new Rect(-Pay, -Pay, W, H);
            return sonuc;
        }

        static byte Bayt(float v) { return v <= 0 ? (byte)0 : v >= 255 ? (byte)255 : (byte)(v + 0.5f); }

        static int Sinir(int i, int n) { return i < 0 ? 0 : i >= n ? n - 1 : i; }

        // Ayrılabilir kutu bulanıklığı (önce yatay, sonra dikey), kayan toplamla; kenarlarda en yakın piksel.
        static void KutuBulanik(int[] k, int[] t, int w, int h)
        {
            const int d = 2 * Yaricap + 1;
            for (int y = 0; y < h; y++)
            {
                int s = y * w, top = 0;
                for (int i = -Yaricap; i <= Yaricap; i++) top += k[s + Sinir(i, w)];
                for (int x = 0; x < w; x++)
                {
                    t[s + x] = top / d;
                    top += k[s + Sinir(x + Yaricap + 1, w)] - k[s + Sinir(x - Yaricap, w)];
                }
            }
            for (int x = 0; x < w; x++)
            {
                int top = 0;
                for (int i = -Yaricap; i <= Yaricap; i++) top += t[Sinir(i, h) * w + x];
                for (int y = 0; y < h; y++)
                {
                    k[y * w + x] = top / d;
                    top += t[Sinir(y + Yaricap + 1, h) * w + x] - t[Sinir(y - Yaricap, h) * w + x];
                }
            }
        }
    }

    sealed class SatirGorsel
    {
        public Border Kutu;
        public TextBlock Sag;
        public Image Ikon;
        public bool Rozetli;
    }

    sealed class AnaPencere : Window
    {
        public const double Genislik = 700, BarYuksek = 62, Yaricap = 24;
        const double CipYuksek = 42, SatirYuksek = 54, DurumYuksek = 30, AltBosluk = 8, YaziBoyu = 24, HapSol = 5;
        const double Kenar = 28, AltKenar = 46;   // gölge için camın çevresindeki saydam pay
        const int GorunurSatir = 7, NormalSinir = 18, FiltreSinir = 40, IkonBoyu = 32;
        const byte FiltreYok = 255;
        static readonly double TamYuksek = BarYuksek + 1 + CipYuksek + GorunurSatir * SatirYuksek + DurumYuksek + AltBosluk;
        const string AyarlarUygulamasi = "shell:AppsFolder\\windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel";
        const string HesapMakinesi = "shell:AppsFolder\\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App";
        static readonly CultureInfo tr = new CultureInfo("tr-TR");

        public bool TestModu;
        IntPtr hwnd;
        Tema tema;
        Brush buzluFirca;          // açılışta yakalanan bulanık arka plan (temadan bağımsız: tema değişince yeniden kullanılır)
        ContextMenu menu;
        int sagTikSatir = -1;
        bool yenidenKuruluyor;
        Border golge, dis, ayrac, tamamlamaHap;
        TextBox kutu;
        TextBlock yerTutucu, tamamlamaYazi, turYazi, durumYazi;
        Canvas ustKatman;
        UniformGrid ciplar;
        ScrollViewer kaydirici;
        StackPanel satirPaneli;

        // Yapay zekâ: arama çubuğunun sağındaki yıldız; basılınca yazılan metin istem olur, sonuçlar modelden gelir.
        Border yildiz;
        System.Windows.Shapes.Path yildizSekli;
        TranslateTransform iskeletKayma;
        bool yzModu, yzYukleniyor;
        volatile int yzNesli;
        const int IskeletSatir = 4;

        List<Sonuc> tumSonuclar = new List<Sonuc>();
        List<Sonuc> liste = new List<Sonuc>();
        readonly List<SatirGorsel> gorseller = new List<SatirGorsel>();
        readonly List<byte> cipTurleri = new List<byte>();
        Dictionary<string, string> kisayollar = new Dictionary<string, string>();
        byte filtre = FiltreYok;
        int secili = -1;
        volatile int aramaNesli;
        volatile int listeNesli;
        double yukseklik = BarYuksek;
        string tamamlamaEki;
        Sonuc enIyi;
        readonly Dictionary<string, string> dostAdlar = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<Sonuc, string> ayirt = new Dictionary<Sonuc, string>();

        public AnaPencere()
        {
            tema = Tema.Olustur();
            Title = "Winlight";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            Width = Genislik + 2 * Kenar;
            Height = TamYuksek + Kenar + AltKenar;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = -30000;
            Top = -30000;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = new FontFamily("Segoe UI");
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            Content = Kur();
            DostAdlariHazirla();
            SourceInitialized += (s, e) => KaynakHazir();
            Deactivated += (s, e) =>
            {
                if (TestModu) return;
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { if (!IsActive) Gizle(); }));
            };
            PreviewKeyDown += TusBasildi;
            // Camın dışına (gölgeye) tıklanırsa kapan; tamamen saydam yerler zaten alttaki pencereye geçer.
            PreviewMouseDown += (s, e) => { if (!TestModu && !dis.IsMouseOver && (menu == null || !menu.IsOpen)) Gizle(); };
            // Sağ tık bir satıra denk gelirse o satırı seç: menüdeki "Aç / Konumu göster" ona uygulanır.
            PreviewMouseRightButtonDown += (s, e) =>
            {
                sagTikSatir = SatirBul(e.OriginalSource as DependencyObject);
                if (sagTikSatir >= 0 && sagTikSatir != secili) Sec(sagTikSatir, false);
            };
        }

        int SatirBul(DependencyObject d)
        {
            while (d != null && d != this)
            {
                var b = d as Border;
                if (b != null && b.Tag is int)
                    for (int i = 0; i < gorseller.Count; i++) if (gorseller[i].Kutu == b) return i;
                d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            }
            return -1;
        }

        void DostAdlariHazirla()
        {
            string ev = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            Ekle(ev, Environment.UserName);
            Ekle(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Masaüstü");
            Ekle(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Belgeler");
            Ekle(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Resimler");
            Ekle(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Videolar");
            Ekle(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "Müzik");
            if (!string.IsNullOrEmpty(ev)) Ekle(Path.Combine(ev, "Downloads"), "İndirilenler");
            Ekle(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AppData\\Local");
            Ekle(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppData\\Roaming");
        }

        void Ekle(string yol, string ad)
        {
            if (!string.IsNullOrEmpty(yol) && !string.IsNullOrEmpty(ad)) dostAdlar[yol.TrimEnd('\\')] = ad;
        }

        // ---------- Görünüm ----------

        // Bütün görünümü o anki temayla kurar (tema değişince yeniden çağrılır).
        UIElement Kur()
        {
            yukseklik = BarYuksek;
            // Gölge ayrı bir katmanda: içeriği değişmediği için efekt yalnızca boy değişince yeniden çizilir.
            golge = new Border
            {
                CornerRadius = new CornerRadius(Yaricap), Background = Brushes.Black, Height = BarYuksek - 2,
                Margin = new Thickness(Kenar + 1, Kenar + 1, Kenar + 1, 0), VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false,
                Effect = new DropShadowEffect { BlurRadius = 38, ShadowDepth = 10, Direction = 270, Color = Colors.Black, Opacity = tema.GolgeOpaklik, RenderingBias = RenderingBias.Performance }
            };
            dis = new Border
            {
                CornerRadius = new CornerRadius(Yaricap), BorderThickness = new Thickness(1), BorderBrush = tema.DisCerceve,
                Background = buzluFirca ?? tema.Duz, Height = BarYuksek, Margin = new Thickness(Kenar, Kenar, Kenar, 0), VerticalAlignment = VerticalAlignment.Top
            };
            var ic = new Border { CornerRadius = new CornerRadius(Yaricap - 1), BorderThickness = new Thickness(1), BorderBrush = tema.Cerceve, Background = tema.Ton };
            dis.Child = ic;
            var katman = new Grid();
            katman.Children.Add(new Border { CornerRadius = new CornerRadius(Yaricap - 2), Background = tema.Parilti, IsHitTestVisible = false });
            var yigin = new StackPanel();
            katman.Children.Add(yigin);
            ic.Child = katman;

            // Arama çubuğu: büyüteç, yazı kutusu; arkasında yer tutucu ve tamamlama hapı.
            var bar = new Grid { Height = BarYuksek - 4 };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            bar.Children.Add(new TextBlock
            {
                Text = "\uE721", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 21, Foreground = tema.Soluk,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 14, 0)
            });
            var yaziAlani = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
            Grid.SetColumn(yaziAlani, 1);
            ustKatman = new Canvas { IsHitTestVisible = false, ClipToBounds = true };
            yerTutucu = new TextBlock { Text = "Winlight'ta Ara", FontSize = YaziBoyu, Foreground = tema.Silik };
            tamamlamaYazi = new TextBlock { FontSize = YaziBoyu, Foreground = tema.HapYazi, VerticalAlignment = VerticalAlignment.Center };
            turYazi = new TextBlock { FontSize = 15, Foreground = tema.Silik, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) };
            var hapIci = new StackPanel { Orientation = Orientation.Horizontal };
            hapIci.Children.Add(tamamlamaYazi);
            hapIci.Children.Add(turYazi);
            tamamlamaHap = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(HapSol, 0, 10, 0), Child = hapIci, Visibility = Visibility.Collapsed };
            ustKatman.Children.Add(yerTutucu);
            ustKatman.Children.Add(tamamlamaHap);
            kutu = new TextBox
            {
                FontSize = YaziBoyu, Foreground = tema.Yazi, CaretBrush = tema.Yazi, Background = Brushes.Transparent,
                BorderThickness = new Thickness(0), Padding = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center,
                SelectionBrush = tema.Vurgu, FocusVisualStyle = null, AcceptsTab = false, AcceptsReturn = false
            };
            kutu.TextChanged += (s, e) => YaziDegisti();
            kutu.SelectionChanged += (s, e) => TamamlamaGuncelle();
            yaziAlani.Children.Add(ustKatman);   // arkada: hap yazının altında kalır
            yaziAlani.Children.Add(kutu);
            bar.Children.Add(yaziAlani);
            yildiz = YildizYap();
            Grid.SetColumn(yildiz, 2);
            bar.Children.Add(yildiz);
            yigin.Children.Add(bar);

            ayrac = new Border { Height = 1, Background = tema.Ayirac, Margin = new Thickness(22, 0, 22, 0), Visibility = Visibility.Collapsed };
            yigin.Children.Add(ayrac);
            ciplar = new UniformGrid { Rows = 1, Height = CipYuksek, HorizontalAlignment = HorizontalAlignment.Center, Visibility = Visibility.Collapsed };
            yigin.Children.Add(ciplar);
            satirPaneli = new StackPanel();
            kaydirici = new ScrollViewer
            {
                Content = satirPaneli, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false, CanContentScroll = false, Margin = new Thickness(10, 6, 10, 0), Height = 0, Visibility = Visibility.Collapsed
            };
            yigin.Children.Add(kaydirici);
            durumYazi = new TextBlock
            {
                Text = "Dosya dizini hazırlanıyor…", FontSize = 12, Foreground = tema.Silik, Height = DurumYuksek,
                Padding = new Thickness(26, 8, 20, 0), Visibility = Visibility.Collapsed
            };
            yigin.Children.Add(durumYazi);

            // Sağ tık menüsü (camın her yerinde; yazı kutusunda kes/kopyala/yapıştır da eklenir).
            menu = MenuYap();
            dis.ContextMenu = menu;
            kutu.ContextMenu = menu;

            var kok = new Grid();
            kok.Children.Add(golge);
            kok.Children.Add(dis);
            return kok;
        }

        // ---------- Görünüm seçimi (açık / koyu / otomatik) ----------

        public void TemaSec(string secim)
        {
            Tercihler.Yaz("tema", secim);
            Gunluk.Yaz("görünüm: " + secim);
            TemayiYenile(true);
        }

        // Tema değiştiyse (tercih ya da otomatikte Windows ayarı) görünümü yeniden kurar; yazı, sonuçlar ve seçim korunur.
        void TemayiYenile(bool zorla)
        {
            Tema yeni = Tema.Olustur();
            if (!zorla && yeni.Imza == tema.Imza) return;
            if (yeni.Saydam != tema.Saydam) buzluFirca = null;
            tema = yeni;
            string metin = kutu.Text;
            int sec = secili;
            bool odakta = kutu.IsKeyboardFocusWithin;
            yenidenKuruluyor = true;
            try
            {
                Content = Kur();
                kutu.Text = metin;
                kutu.CaretIndex = metin.Length;
            }
            finally { yenidenKuruluyor = false; }
            if (yzModu && yzYukleniyor) IskeletGoster();
            else if (metin.Trim().Length > 0 && tumSonuclar.Count > 0)
            {
                CipleriKur();
                ListeyiKur();
                if (sec > 0 && sec < liste.Count) Sec(sec, false);
            }
            else { gorseller.Clear(); liste = new List<Sonuc>(); }
            TamamlamaGuncelle();
            YildizBoya();
            Boyutla();
            if (odakta || IsActive) { kutu.Focus(); Keyboard.Focus(kutu); }
        }

        static string RenkYazi(Color c) { return "#" + c.A.ToString("X2") + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }

        // Menü görünümü XAML ile (yuvarlak köşeli, temaya uygun); öğeler her açılışta yeniden doldurulur.
        ContextMenu MenuYap()
        {
            string x = @"
<ContextMenu xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
             FontFamily='Segoe UI' FontSize='13' HasDropShadow='False' TextOptions.TextFormattingMode='Display' Foreground='YAZI'>
  <ContextMenu.Resources>
    <Style TargetType='MenuItem'>
      <Setter Property='Foreground' Value='YAZI'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='MenuItem'>
            <Border x:Name='b' Background='Transparent' CornerRadius='6' Padding='6,5,18,6' MinWidth='200'>
              <Grid>
                <Grid.ColumnDefinitions><ColumnDefinition Width='24'/><ColumnDefinition/></Grid.ColumnDefinitions>
                <TextBlock x:Name='c' Text='&#xE73E;' FontFamily='Segoe MDL2 Assets' FontSize='12' VerticalAlignment='Center' HorizontalAlignment='Center' Visibility='Hidden'/>
                <ContentPresenter Grid.Column='1' ContentSource='Header' RecognizesAccessKey='True' VerticalAlignment='Center'/>
              </Grid>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='USTUNDE'/></Trigger>
              <Trigger Property='IsChecked' Value='True'><Setter TargetName='c' Property='Visibility' Value='Visible'/></Trigger>
              <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style TargetType='Separator'>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='Separator'><Border Height='1' Margin='10,4,10,4' Background='AYIRAC'/></ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
  </ContextMenu.Resources>
  <ContextMenu.Template>
    <ControlTemplate TargetType='ContextMenu'>
      <Border Margin='4,2,14,16'>
        <Border.Effect><DropShadowEffect BlurRadius='18' ShadowDepth='5' Direction='270' Opacity='GOLGE'/></Border.Effect>
        <Border Background='ZEMIN' BorderBrush='CERCEVE' BorderThickness='1' CornerRadius='10' Padding='5'>
          <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>
        </Border>
      </Border>
    </ControlTemplate>
  </ContextMenu.Template>
</ContextMenu>";
            x = x.Replace("'YAZI'", "'" + RenkYazi(tema.MenuYazi) + "'").Replace("'USTUNDE'", "'" + RenkYazi(tema.MenuUstunde) + "'")
                 .Replace("'AYIRAC'", "'" + RenkYazi(tema.MenuAyirac) + "'").Replace("'ZEMIN'", "'" + RenkYazi(tema.Menu) + "'")
                 .Replace("'CERCEVE'", "'" + RenkYazi(tema.MenuCerceve) + "'")
                 .Replace("'GOLGE'", "'" + (tema.Koyu ? "0.5" : "0.22") + "'");
            var m = (ContextMenu)System.Windows.Markup.XamlReader.Parse(x);
            m.Opened += (s, e) => MenuDoldur(m);
            m.Closed += (s, e) => { sagTikSatir = -1; if (IsVisible) kutu.Focus(); };
            return m;
        }

        void MenuDoldur(ContextMenu m)
        {
            m.Items.Clear();
            bool yazida = m.PlacementTarget == kutu;
            Sonuc s = sagTikSatir >= 0 && sagTikSatir < liste.Count ? liste[sagTikSatir] : null;
            if (yazida)
            {
                m.Items.Add(new MenuItem { Header = "Kes", Command = ApplicationCommands.Cut, CommandTarget = kutu });
                m.Items.Add(new MenuItem { Header = "Kopyala", Command = ApplicationCommands.Copy, CommandTarget = kutu });
                m.Items.Add(new MenuItem { Header = "Yapıştır", Command = ApplicationCommands.Paste, CommandTarget = kutu });
                m.Items.Add(new Separator());
            }
            else if (s != null && s.Tur != Turler.Bilgi)
            {
                m.Items.Add(Oge("Aç", false, () => Ac(s, false)));
                if (s.Yol != null && DosyaMi(s))
                {
                    m.Items.Add(Oge("Dosya konumunu aç", false, () => Ac(s, true)));
                    m.Items.Add(Oge("Yolu kopyala", false, () => { try { Clipboard.SetText(s.Yol); } catch { } Gizle(); }));
                }
                m.Items.Add(new Separator());
            }
            string t = tema.Secim_;
            m.Items.Add(Oge("Açık görünüm", t == Tema.Acik, () => TemaSecSonra(Tema.Acik)));
            m.Items.Add(Oge("Koyu görünüm", t == Tema.KoyuSecim, () => TemaSecSonra(Tema.KoyuSecim)));
            m.Items.Add(Oge("Otomatik (Windows'a uy)", t == Tema.Otomatik, () => TemaSecSonra(Tema.Otomatik)));
        }

        // Menü tıklaması / Enter işlenirken görünüm yeniden kurulmasın: olay bitip menü kapandıktan sonra uygula.
        void TemaSecSonra(string secim)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => TemaSec(secim)));
        }

        static MenuItem Oge(string baslik, bool isaretli, Action is_)
        {
            var m = new MenuItem { Header = baslik, IsChecked = isaretli };
            m.Click += (s, e) => is_();
            return m;
        }

        void KaynakHazir()
        {
            hwnd = new WindowInteropHelper(this).Handle;
            int ex = Yerel.GetWindowLong(hwnd, -20);
            Yerel.SetWindowLong(hwnd, -20, (ex | 0x80) & ~0x40000);   // WS_EX_TOOLWINDOW: görev çubuğu ve Alt+Tab'da görünmez
        }

        double Olcek()
        {
            var src = PresentationSource.FromVisual(this);
            return src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M11 : 1.0;
        }

        // Pencere gizliyken arkasındaki ekranı alıp bulanıklaştırır ve camın zemini yapar.
        void ArkaPlaniHazirla()
        {
            buzluFirca = null;
            if (tema.Saydam)
            {
                try
                {
                    var sw = Stopwatch.StartNew();
                    double o = Olcek();
                    Rect alan;
                    int w = (int)Math.Round(Genislik * o), h = (int)Math.Round(TamYuksek * o);
                    BitmapSource b = EkranDisi
                        ? Buzlu.Sahte(TestDuvari(), (int)Math.Round((Kenar + DuvarPayi) * o), (int)Math.Round((Kenar + DuvarPayi) * o), w, h, out alan)
                        : Buzlu.Yakala((int)Math.Round((Left + Kenar) * o), (int)Math.Round((Top + Kenar) * o), w, h, out alan);
                    if (b != null)
                    {
                        var f = new ImageBrush(b)
                        {
                            Stretch = Stretch.Fill, ViewportUnits = BrushMappingMode.Absolute,
                            Viewport = new Rect(alan.X / o, alan.Y / o, alan.Width / o, alan.Height / o)
                        };
                        RenderOptions.SetBitmapScalingMode(f, BitmapScalingMode.Linear);
                        f.Freeze();
                        buzluFirca = f;
                    }
                    if (TestModu) Gunluk.Yaz("buzlu cam: " + sw.ElapsedMilliseconds + " ms" + (b == null ? " (yakalanamadı)" : ""));
                }
                catch (Exception e) { Gunluk.Yaz("buzlu cam: " + e.Message); }
            }
            dis.Background = buzluFirca ?? tema.Duz;
        }

        // ---- Deneme (--gizli): ekran yerine sahte duvar kâğıdı; pencereyle aynı koordinatlar, her yanda DuvarPayi fazlası ----
        const int DuvarPayi = 40;
        BitmapSource testDuvari;

        BitmapSource TestDuvari()
        {
            if (testDuvari == null) testDuvari = Buzlu.Duvar((int)Width + 2 * DuvarPayi, (int)Height + 2 * DuvarPayi);
            return testDuvari;
        }

        // Pencerenin arkasına denk gelen sahte duvar kâğıdı (içerik görüntüsünün zemini).
        public BitmapSource DuvarArkasi()
        {
            return new CroppedBitmap(TestDuvari(), new Int32Rect(DuvarPayi, DuvarPayi, (int)Width, (int)Height));
        }

        // Menünün görünümünü (açmadan) çizer: ekranda hiçbir şey belirmez.
        public void MenuOnizle(string dosya)
        {
            sagTikSatir = liste.Count > 0 ? 0 : -1;
            var m = MenuYap();   // ContextMenu bir panele konamaz: kök öğe olarak ölçülüp çizilir
            MenuDoldur(m);
            m.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            m.Arrange(new Rect(m.DesiredSize));
            m.UpdateLayout();
            double mw = m.ActualWidth, mh = m.ActualHeight;
            var dv = new DrawingVisual();
            using (DrawingContext d = dv.RenderOpen())
            {
                BitmapSource duvar = DuvarArkasi();
                d.DrawImage(duvar, new Rect(0, 0, duvar.PixelWidth, duvar.PixelHeight));
                d.DrawRectangle(new VisualBrush(m) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, mw, mh), Stretch = Stretch.Fill },
                    null, new Rect(40, 30, mw, mh));
            }
            var rtb = new RenderTargetBitmap(360, 320, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(dosya)) enc.Save(fs);
            sagTikSatir = -1;
        }

        // Ayırıcı, çipler, liste ve durum satırını gösterip gizler; cam yüksekliğini içeriğe uydurur.
        void Boyutla()
        {
            bool iskelet = yzModu && yzYukleniyor;
            bool acik = kutu.Text.Trim().Length > 0 && (liste.Count > 0 || iskelet);
            bool cip = acik && !yzModu && cipTurleri.Count >= 2;
            bool durum = acik && !yzModu && !Dizin.Hazir;
            ayrac.Visibility = acik ? Visibility.Visible : Visibility.Collapsed;
            ciplar.Visibility = cip ? Visibility.Visible : Visibility.Collapsed;
            kaydirici.Visibility = acik ? Visibility.Visible : Visibility.Collapsed;
            durumYazi.Visibility = durum ? Visibility.Visible : Visibility.Collapsed;
            double listeYuk = (iskelet ? IskeletSatir : Math.Min(liste.Count, GorunurSatir)) * SatirYuksek;
            kaydirici.Height = listeYuk;
            kaydirici.Margin = new Thickness(10, cip ? 0 : 6, 10, 0);
            double h = acik ? BarYuksek + 1 + (cip ? CipYuksek : 6) + listeYuk + (durum ? DurumYuksek : 0) + AltBosluk : BarYuksek;
            if (Math.Abs(h - yukseklik) < 0.5) return;
            yukseklik = h;
            dis.Height = h;
            golge.Height = h - 2;
        }

        // ---------- Göster / gizle ----------

        public void OnHazirla()
        {
            new WindowInteropHelper(this).EnsureHandle();
            ShowActivated = false;
            Show();
            Hide();
            ShowActivated = true;
        }

        void KonumAyarla()
        {
            POINT p;
            Yerel.GetCursorPos(out p);
            IntPtr mon = Yerel.MonitorFromPoint(p, 2);
            var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
            if (!Yerel.GetMonitorInfo(mon, ref mi)) return;
            double o = Olcek();
            double sol = mi.rcWork.Left / o, ust = mi.rcWork.Top / o, gen = (mi.rcWork.Right - mi.rcWork.Left) / o, yuk = (mi.rcWork.Bottom - mi.rcWork.Top) / o;
            Left = Math.Round(sol + (gen - Genislik) / 2) - Kenar;
            double t = Math.Round(ust + yuk * 0.2);
            if (t + TamYuksek > ust + yuk - 8) t = Math.Max(ust, ust + yuk - 8 - TamYuksek);
            Top = t - Kenar;
        }

        void OneGetir()
        {
            IntPtr fg = Yerel.GetForegroundWindow();
            uint ft = fg == IntPtr.Zero ? 0 : Yerel.GetWindowThreadProcessId(fg, IntPtr.Zero);
            uint ben = Yerel.GetCurrentThreadId();
            bool bagli = ft != 0 && ft != ben && Yerel.AttachThreadInput(ben, ft, true);
            try
            {
                Yerel.BringWindowToTop(hwnd);
                Yerel.SetForegroundWindow(hwnd);
                Activate();
            }
            finally { if (bagli) Yerel.AttachThreadInput(ben, ft, false); }
        }

        public void Goster()
        {
            KonumAyarla();
            if (!IsVisible)
            {
                TemayiYenile(false);   // "otomatik"te Windows açık/koyu değiştiyse ya da vurgu rengi değiştiyse
                ArkaPlaniHazirla();
                Show();
            }
            OneGetir();
            kutu.Focus();
            Keyboard.Focus(kutu);
            kutu.SelectAll();
            Dizin.Uyandir();
            Uygulamalar.Yenile(false);
            YildizBoya();
            if (kutu.Text.Trim().Length > 0 && !yzModu) AramaBaslat();   // yapay zekâ sonuçları açık kalır
        }

        public bool EkranDisi;   // deneme: pencere ekranın dışında açılır (kullanıcı görmez), yalnızca içerik çizilip kaydedilir

        public void TestGoster(string sorgu)
        {
            TestModu = true;
            KonumAyarla();
            if (EkranDisi) { Left = -32000; Top = -32000; }
            ArkaPlaniHazirla();
            ShowActivated = false;
            Show();
            kutu.Text = sorgu ?? "";
            kutu.CaretIndex = kutu.Text.Length;
        }

        public void Gizle()
        {
            if (IsVisible) Hide();
        }

        public void AcKapa()
        {
            if (IsVisible && IsActive) Gizle();
            else Goster();
        }

        // ---------- Arama ----------

        void YaziDegisti()
        {
            if (yenidenKuruluyor) return;   // tema değişirken yazı geri konuyor: arama yeniden başlamasın
            if (yzModu) YzKapat();          // istem değişti: normal aramaya dön
            YildizBoya();
            if (kutu.Text.Trim().Length == 0)
            {
                aramaNesli++;
                listeNesli++;
                tumSonuclar = new List<Sonuc>();
                liste = new List<Sonuc>();
                gorseller.Clear();
                satirPaneli.Children.Clear();
                cipTurleri.Clear();
                ciplar.Children.Clear();
                filtre = FiltreYok;
                secili = -1;
                enIyi = null;
                TamamlamaGuncelle();
                Boyutla();
                return;
            }
            TamamlamaGuncelle();
            AramaBaslat();
        }

        void AramaBaslat()
        {
            int nesil = ++aramaNesli;
            string q = kutu.Text;
            Task.Factory.StartNew(() =>
            {
                List<Sonuc> l = null;
                try { l = Arama.Ara(q, () => nesil != aramaNesli); }
                catch (Exception e) { Gunluk.Yaz("arama hatası: " + e); }
                if (l == null) return;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (nesil != aramaNesli || yzModu) return;
                    SonuclariGoster(l);
                }));
            });
        }

        static byte Grup(Sonuc s)
        {
            return s.Tur == Turler.Konum ? (s.Dizin ? Turler.Klasor : Turler.Diger) : s.Tur;
        }

        static int Kota(byte g)
        {
            if (g == Turler.Uygulama) return 4;
            if (g == Turler.Hesap) return 1;
            if (g == Turler.Ayar || g == Turler.Diger) return 3;
            return 4;
        }

        static bool DosyaMi(Sonuc s)
        {
            return s.Tur != Turler.Uygulama && s.Tur != Turler.Ayar && s.Tur != Turler.Hesap && s.Tur != Turler.Web && s.Tur != Turler.Bilgi;
        }

        static string CipAdi(byte g)
        {
            switch (g)
            {
                case Turler.Ayar: return "Ayarlar";
                case Turler.Pdf: return "PDF";
                case Turler.Gelistirici: return "Kod";
                default: return Turler.Baslik(g);
            }
        }

        // Aynı dosya iki kaynaktan (dizin, izleyici, geçmiş) gelebilir: ilkini tut.
        static List<Sonuc> Tekille(List<Sonuc> l)
        {
            var r = new List<Sonuc>(l.Count);
            var gorulen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Sonuc s in l)
            {
                if (s.Yol != null && s.Tur != Turler.Uygulama && !gorulen.Add(s.Yol)) continue;
                r.Add(s);
            }
            return r;
        }

        // Puan sırasıyla tek liste; filtre yokken her türden en fazla birkaç tane (çeşitlilik), web araması en sonda.
        static List<Sonuc> Duzle(List<Sonuc> l, byte filtre)
        {
            var r = new List<Sonuc>();
            var sayac = new Dictionary<byte, int>();
            Sonuc web = null;
            int sinir = filtre == FiltreYok ? NormalSinir : FiltreSinir;
            foreach (Sonuc s in l)
            {
                if (s.Tur == Turler.Web) { web = s; continue; }
                byte g = Grup(s);
                if (filtre != FiltreYok)
                {
                    if (g != filtre) continue;
                }
                else
                {
                    int n;
                    sayac.TryGetValue(g, out n);
                    if (n >= Kota(g)) continue;
                    sayac[g] = n + 1;
                }
                r.Add(s);
                if (r.Count >= sinir) break;
            }
            if (web != null && filtre == FiltreYok) r.Add(web);
            return r;
        }

        void SonuclariGoster(List<Sonuc> l)
        {
            tumSonuclar = Tekille(l);
            cipTurleri.Clear();
            foreach (Sonuc s in tumSonuclar)
            {
                if (s.Tur == Turler.Web || s.Tur == Turler.Hesap) continue;
                byte g = Grup(s);
                if (!cipTurleri.Contains(g)) { cipTurleri.Add(g); if (cipTurleri.Count == 4) break; }
            }
            if (filtre != FiltreYok && !cipTurleri.Contains(filtre)) filtre = FiltreYok;
            CipleriKur();
            ListeyiKur();
        }

        void CipleriKur()
        {
            ciplar.Children.Clear();
            ciplar.Columns = Math.Max(1, cipTurleri.Count);
            ciplar.Width = Math.Max(1, cipTurleri.Count) * 166;
            for (int i = 0; i < cipTurleri.Count; i++)
            {
                var b = new Border
                {
                    Height = 28, CornerRadius = new CornerRadius(14), Margin = new Thickness(5, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center,
                    Tag = i, Cursor = Cursors.Hand,
                    Child = new TextBlock
                    {
                        Text = CipAdi(cipTurleri[i]), FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(10, 0, 10, 1)
                    }
                };
                b.MouseLeftButtonDown += (o, e) => { CipSec((int)((Border)o).Tag); e.Handled = true; kutu.Focus(); };
                ciplar.Children.Add(b);
            }
            CipBoya();
        }

        void CipBoya()
        {
            for (int i = 0; i < ciplar.Children.Count && i < cipTurleri.Count; i++)
            {
                var b = (Border)ciplar.Children[i];
                bool sec = cipTurleri[i] == filtre;
                b.Background = sec ? tema.CipSecili : tema.Cip;
                ((TextBlock)b.Child).Foreground = sec ? tema.CipSeciliYazi : tema.CipYazi;
            }
        }

        // Çipe basınca liste yalnızca o türü (daha çok sonuçla) gösterir; ikinci basış ya da Esc filtreyi kaldırır.
        void CipSec(int i)
        {
            if (i < 0 || i >= cipTurleri.Count) return;
            filtre = filtre == cipTurleri[i] ? FiltreYok : cipTurleri[i];
            CipBoya();
            ListeyiKur();
        }

        void ListeyiKur()
        {
            IskeletDurdur();
            liste = yzModu ? new List<Sonuc>(tumSonuclar) : Duzle(tumSonuclar, filtre);   // yapay zekânın sırası korunur
            AyirtEdiciHazirla();
            kisayollar = Kullanim.Kisayollar();
            listeNesli++;
            Ikonlar.Nesil++;
            satirPaneli.Children.Clear();
            gorseller.Clear();
            secili = -1;
            for (int i = 0; i < liste.Count; i++)
            {
                SatirGorsel g = SatirYap(liste[i], i);
                satirPaneli.Children.Add(g.Kutu);
                gorseller.Add(g);
            }
            enIyi = null;
            kaydirici.ScrollToTop();
            Sec(liste.Count > 0 ? 0 : -1, false);
            TamamlamaGuncelle();
            TarihleriYukle();
            Boyutla();
        }

        // ---------- Satırlar ----------

        SatirGorsel SatirYap(Sonuc s, int index)
        {
            var g = new SatirGorsel();
            var izgara = new Grid();
            izgara.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            izgara.ColumnDefinitions.Add(new ColumnDefinition());
            izgara.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Ikon = new Image { Width = IkonBoyu, Height = IkonBoyu, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
            RenderOptions.SetBitmapScalingMode(g.Ikon, BitmapScalingMode.HighQuality);
            izgara.Children.Add(g.Ikon);

            var yazilar = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 12, 1) };
            yazilar.Children.Add(new TextBlock { Text = s.Ad, FontSize = 15, Foreground = tema.Yazi, TextTrimming = TextTrimming.CharacterEllipsis });
            string alt = AltMetin(s);
            if (!string.IsNullOrEmpty(alt))
                yazilar.Children.Add(new TextBlock { Text = alt, FontSize = 12.5, Foreground = tema.Soluk, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0) });
            Grid.SetColumn(yazilar, 1);
            izgara.Children.Add(yazilar);

            var sag = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            g.Sag = new TextBlock { FontSize = 12.5, Foreground = tema.Silik, VerticalAlignment = VerticalAlignment.Center };
            sag.Children.Add(g.Sag);
            string kisa;
            if (s.Anahtar != null && kisayollar.TryGetValue(s.Anahtar, out kisa))
            {
                g.Rozetli = true;
                sag.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(6), Background = tema.Rozet, BorderBrush = tema.RozetCerceve, BorderThickness = new Thickness(1),
                    Padding = new Thickness(7, 1, 7, 2), VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = kisa, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = tema.RozetYazi }
                });
            }
            Grid.SetColumn(sag, 2);
            izgara.Children.Add(sag);

            g.Kutu = new Border { Height = SatirYuksek, CornerRadius = new CornerRadius(12), Background = Brushes.Transparent, Child = izgara, Tag = index };
            if (s.Yol != null) g.Kutu.ToolTip = s.Arguman == null ? s.Yol : s.Yol + " " + s.Arguman;
            g.Kutu.MouseLeftButtonDown += SatirTiklandi;
            g.Kutu.MouseEnter += (o, e) => { if ((int)((Border)o).Tag != secili) ((Border)o).Background = tema.Ustunde; };
            g.Kutu.MouseLeave += (o, e) => { if ((int)((Border)o).Tag != secili) ((Border)o).Background = Brushes.Transparent; };
            IkonYukle(g.Ikon, s, IkonBoyu);
            return g;
        }

        void Boya(SatirGorsel g, bool sec)
        {
            g.Kutu.Background = sec ? tema.Secim : g.Kutu.IsMouseOver ? tema.Ustunde : Brushes.Transparent;
        }

        string AltMetin(Sonuc s)
        {
            if (s.Yer != null) return s.Yer;   // yapay zekânın söylediği yer: "Ayarlar › Kişiselleştirme › Arka plan"
            switch (s.Tur)
            {
                case Turler.Uygulama: return "Uygulama";
                case Turler.Ayar:
                    if (!Komutlar.Mi(s.Kimlik)) return "Ayarlar";
                    return Komutlar.Tema(s.Kimlik) == tema.Secim_ ? "Winlight görünümü  ·  Kullanılıyor" : "Winlight görünümü";
                case Turler.Hesap: return s.Kimlik + "  ·  Hesap Makinesi";
                case Turler.Web: return "Google";
            }
            string tur = s.Dizin ? "Klasör" : Turler.Tekil(s.Tur == Turler.Konum ? Turler.Diger : s.Tur);
            string konum;
            if (!ayirt.TryGetValue(s, out konum)) konum = s.Yol == null ? null : KonumMetni(UstKlasor(s.Yol));
            return string.IsNullOrEmpty(konum) ? tur : tur + "  ·  " + konum;
        }

        static string UstKlasor(string yol)
        {
            string y = yol.TrimEnd('\\');
            int i = y.LastIndexOf('\\');
            return i <= 0 ? null : y.Substring(0, i);
        }

        // "C:\Users\<kullanıcı>\Desktop\a\b" → "Masaüstü › a › b"; uzun yollar "C: › … › usr › bin" gibi kısaltılır.
        string KonumMetni(string ust)
        {
            if (string.IsNullOrEmpty(ust)) return null;
            string[] p = ust.TrimEnd('\\').Split('\\');
            int kok = 0;
            string kokAd = p[0];
            for (int i = p.Length - 1; i >= 0; i--)
            {
                string dost;
                if (dostAdlar.TryGetValue(string.Join("\\", p, 0, i + 1), out dost)) { kok = i; kokAd = dost; break; }
            }
            int kalan = p.Length - 1 - kok;
            if (kalan <= 0) return kokAd;
            if (kalan <= 3) return kokAd + " › " + string.Join(" › ", p, kok + 1, kalan);
            return kokAd + " › … › " + p[p.Length - 2] + " › " + p[p.Length - 1];
        }

        // Aynı ad ve aynı konum yazısıyla görünen satırlara, onları ayıran klasörü yazar
        // ("rapor · projeA › docs" ile "rapor · projeB › docs" gibi).
        void AyirtEdiciHazirla()
        {
            ayirt.Clear();
            var esler = new Dictionary<string, List<Sonuc>>(StringComparer.OrdinalIgnoreCase);
            foreach (Sonuc s in liste)
            {
                if (s.Yol == null || !DosyaMi(s)) continue;
                string anahtar = s.Ad + "\u0001" + KonumMetni(UstKlasor(s.Yol));
                List<Sonuc> gl;
                if (!esler.TryGetValue(anahtar, out gl)) { gl = new List<Sonuc>(); esler[anahtar] = gl; }
                if (!gl.Contains(s)) gl.Add(s);
            }
            foreach (List<Sonuc> gl in esler.Values)
            {
                if (gl.Count < 2) continue;
                var parcalar = new List<string[]>();
                foreach (Sonuc s in gl) parcalar.Add((UstKlasor(s.Yol) ?? "").Split('\\'));
                for (int i = 0; i < gl.Count; i++)
                {
                    string[] p = parcalar[i];
                    int k = 1;
                    for (; k <= p.Length; k++)
                    {
                        bool tek = true;
                        for (int j = 0; j < gl.Count && tek; j++)
                            if (j != i && SonuAyni(p, parcalar[j], k)) tek = false;
                        if (tek) break;
                    }
                    if (k > p.Length) continue;
                    string ayiran = DostParca(p, p.Length - k);
                    if (k == 1) ayirt[gl[i]] = string.Join("\\", p);
                    else if (k <= 3) ayirt[gl[i]] = ayiran + " › " + string.Join(" › ", p, p.Length - k + 1, k - 1);
                    else ayirt[gl[i]] = ayiran + " › … › " + p[p.Length - 1];
                }
            }
        }

        static bool SonuAyni(string[] a, string[] b, int k)
        {
            if (a.Length < k || b.Length < k) return false;
            for (int t = 1; t <= k; t++)
                if (!string.Equals(a[a.Length - t], b[b.Length - t], StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        string DostParca(string[] p, int i)
        {
            string dost;
            if (dostAdlar.TryGetValue(string.Join("\\", p, 0, i + 1), out dost)) return dost;
            return p[i];
        }

        // Sağdaki tarih (değiştirilme): disk erişimi arka planda, yalnızca görünen liste için.
        void TarihleriYukle()
        {
            int nesil = listeNesli;
            var hedef = new List<SatirGorsel>();
            var yol = new List<string>();
            var dizin = new List<bool>();
            for (int i = 0; i < liste.Count; i++)
            {
                Sonuc s = liste[i];
                if (gorseller[i].Rozetli || s.Yol == null || s.Yer != null || !DosyaMi(s)) continue;
                hedef.Add(gorseller[i]);
                yol.Add(s.Yol);
                dizin.Add(s.Dizin);
            }
            if (hedef.Count == 0) return;
            Arkaplan.Calistir(() =>
            {
                var metin = new string[yol.Count];
                for (int i = 0; i < yol.Count; i++)
                {
                    if (nesil != listeNesli) return;
                    try { metin[i] = KisaTarih(dizin[i] ? Directory.GetLastWriteTime(yol[i]) : File.GetLastWriteTime(yol[i])); }
                    catch { metin[i] = ""; }
                }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (nesil != listeNesli) return;
                    for (int i = 0; i < hedef.Count; i++) hedef[i].Sag.Text = metin[i];
                }));
            });
        }

        static string KisaTarih(DateTime t)
        {
            if (t.Year < 1980) return "";
            DateTime bugun = DateTime.Today;
            if (t.Date == bugun) return t.ToString("HH:mm", tr);
            if (t.Date == bugun.AddDays(-1)) return "Dün";
            if (t.Date > bugun.AddDays(-7) && t.Date < bugun) return tr.DateTimeFormat.GetDayName(t.DayOfWeek);
            if (t.Year == bugun.Year) return t.ToString("d MMM", tr);
            return t.ToString("d MMM yyyy", tr);
        }

        void IkonBilgisi(Sonuc s, int boyut, out string anahtar, out string ayristirma)
        {
            anahtar = null;
            ayristirma = null;
            switch (s.Tur)
            {
                case Turler.Uygulama:
                    anahtar = "a" + boyut + ":" + s.Kimlik;
                    ayristirma = "shell:AppsFolder\\" + s.Kimlik;
                    return;
                case Turler.Ayar:
                    anahtar = "ayar" + boyut;
                    ayristirma = AyarlarUygulamasi;
                    return;
                case Turler.Hesap:
                    anahtar = "hesap" + boyut;
                    ayristirma = HesapMakinesi;
                    return;
                case Turler.Web:
                    string t = Ikonlar.VarsayilanTarayici();
                    if (t == null) return;
                    anahtar = "y" + boyut + ":" + t.ToLowerInvariant();
                    ayristirma = t;
                    return;
            }
            if (s.Yol == null) return;
            string uz = Path.GetExtension(s.Yol).ToLowerInvariant();
            if (s.Dizin || uz == ".exe" || uz == ".lnk" || uz == ".ico" || uz == ".url" || uz == ".msc" || uz == ".cpl" || uz == ".scr" || uz == ".appref-ms" || uz.Length == 0)
                anahtar = "y" + boyut + ":" + s.Yol.ToLowerInvariant();
            else
                anahtar = "u" + boyut + ":" + uz;
            ayristirma = s.Yol;
        }

        static readonly Dictionary<string, ImageSource> komutIkonlari = new Dictionary<string, ImageSource>();

        // Winlight komutlarının simgesi: macOS kısayol simgeleri gibi renkli yuvarlak kare üstünde beyaz işaret (güneş / ay / yarım daire).
        static ImageSource KomutIkonu(string secim, int boyut)
        {
            string anahtar = secim + boyut;
            ImageSource hazir;
            if (komutIkonlari.TryGetValue(anahtar, out hazir)) return hazir;
            Color ust, alt;
            string glif;
            if (secim == Tema.KoyuSecim) { ust = Color.FromRgb(0x5B, 0x5F, 0xA8); alt = Color.FromRgb(0x23, 0x25, 0x4A); glif = ""; }
            else if (secim == Tema.Acik) { ust = Color.FromRgb(0xFF, 0xCC, 0x40); alt = Color.FromRgb(0xFF, 0x8F, 0x0A); glif = ""; }
            else { ust = Color.FromRgb(0x9A, 0xA6, 0xB8); alt = Color.FromRgb(0x4B, 0x56, 0x6A); glif = null; }
            var g = new DrawingGroup();
            using (DrawingContext d = g.Open())
            {
                d.DrawRoundedRectangle(new LinearGradientBrush(ust, alt, 90), null, new Rect(0, 0, boyut, boyut), boyut * 0.24, boyut * 0.24);
                if (glif != null)
                {
                    var yazi = new FormattedText(glif, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe MDL2 Assets"),
                        boyut * 0.55, Brushes.White, 1.0);
                    d.DrawText(yazi, new Point((boyut - yazi.Width) / 2, (boyut - yazi.Height) / 2));
                }
                else
                {
                    // Otomatik: yarısı dolu daire (macOS'taki "Otomatik" görünüm simgesi gibi).
                    double c = boyut / 2.0, r = boyut * 0.27;
                    var yarim = new PathGeometry();
                    var f = new PathFigure { StartPoint = new Point(c, c - r), IsClosed = true, IsFilled = true };
                    f.Segments.Add(new ArcSegment(new Point(c, c + r), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true));
                    yarim.Figures.Add(f);
                    d.DrawGeometry(Brushes.White, null, yarim);
                    d.DrawEllipse(null, new Pen(Brushes.White, boyut * 0.06), new Point(c, c), r, r);
                }
            }
            g.Freeze();
            var img = new DrawingImage(g);
            img.Freeze();
            komutIkonlari[anahtar] = img;
            return img;
        }

        void IkonYukle(Image img, Sonuc s, int boyut)
        {
            if (s.Tur == Turler.Ayar && Komutlar.Mi(s.Kimlik)) { img.Source = KomutIkonu(Komutlar.Tema(s.Kimlik), boyut); return; }
            if (s.Tur == Turler.Bilgi) { img.Source = YzIkonu(boyut); return; }
            string anahtar, ayristirma;
            try { IkonBilgisi(s, boyut, out anahtar, out ayristirma); }
            catch { return; }
            if (anahtar == null) return;
            ImageSource hazir = Ikonlar.Hazir(anahtar);
            if (hazir != null) { img.Source = hazir; return; }
            Ikonlar.Iste(anahtar, ayristirma, boyut, Ikonlar.SadeceSimge, src => img.Source = src);
        }

        // ---------- Seçim ----------

        void Sec(int i, bool kaydir)
        {
            if (secili >= 0 && secili < gorseller.Count) { int eski = secili; secili = -1; Boya(gorseller[eski], false); }
            secili = i;
            if (i < 0 || i >= gorseller.Count) return;
            Boya(gorseller[i], true);
            if (kaydir)
            {
                if (i == 0) kaydirici.ScrollToTop();
                else gorseller[i].Kutu.BringIntoView();
            }
            enIyi = liste[i];   // satır içi tamamlama seçili satırı izler
            TamamlamaGuncelle();
        }

        void SecimTasi(int d)
        {
            if (liste.Count == 0) return;
            int j = Math.Max(0, Math.Min(liste.Count - 1, (secili < 0 ? 0 : secili) + d));
            if (j != secili) Sec(j, true);
        }

        Sonuc SeciliSonuc()
        {
            return secili >= 0 && secili < liste.Count ? liste[secili] : null;
        }

        void SatirTiklandi(object sender, MouseButtonEventArgs e)
        {
            int i = (int)((Border)sender).Tag;
            if (i != secili) Sec(i, false);
            if (e.ClickCount >= 2) Ac(SeciliSonuc(), false);
            e.Handled = true;
            kutu.Focus();
        }

        // ---------- Satır içi tamamlama: yazılanın devamı beyaz bir hapın içinde, yanında türü ----------

        void TamamlamaGuncelle()
        {
            string t = kutu.Text;
            yerTutucu.Visibility = t.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            tamamlamaEki = null;
            bool goster = false;
            if (!yzModu && t.Trim().Length > 0 && enIyi != null && kutu.SelectionLength == 0 && kutu.CaretIndex == t.Length && enIyi.Tur != Turler.Web)
            {
                string ad = enIyi.Tur == Turler.Hesap ? null : enIyi.Ad;
                if (ad != null && ad.Length > t.Length && Katla.Metin(ad).StartsWith(Katla.Metin(t), StringComparison.Ordinal))
                    tamamlamaEki = ad.Substring(t.Length);
                string tur = enIyi.Tur == Turler.Hesap ? "= " + enIyi.Ad
                    : Komutlar.Mi(enIyi.Kimlik) ? "Winlight" : Turler.Tekil(enIyi.Dizin ? Turler.Klasor : enIyi.Tur);
                tamamlamaYazi.Text = tamamlamaEki ?? "";
                turYazi.Text = (tamamlamaEki != null ? "  —  " : "    —  ") + tur;
                goster = true;
            }
            tamamlamaHap.Background = tamamlamaEki != null ? tema.Hap : Brushes.Transparent;
            tamamlamaHap.Visibility = goster ? Visibility.Visible : Visibility.Collapsed;
            Yerlestir();
        }

        void Yerlestir()
        {
            try
            {
                kutu.UpdateLayout();
                Rect r0 = kutu.GetRectFromCharacterIndex(0);
                if (r0.IsEmpty) return;
                Point p0 = kutu.TranslatePoint(r0.TopLeft, ustKatman);
                Canvas.SetLeft(yerTutucu, p0.X);
                Canvas.SetTop(yerTutucu, p0.Y);
                int n = kutu.Text.Length;
                Rect rn = n == 0 ? r0 : kutu.GetRectFromCharacterIndex(n - 1, true);
                Point pn = kutu.TranslatePoint(rn.TopLeft, ustKatman);
                Canvas.SetLeft(tamamlamaHap, pn.X - HapSol);
                Canvas.SetTop(tamamlamaHap, pn.Y);
            }
            catch { }
        }

        void TamamlamayiKabulEt()
        {
            if (tamamlamaEki == null) return;
            kutu.Text = kutu.Text + tamamlamaEki;
            kutu.CaretIndex = kutu.Text.Length;
        }

        // ---------- Yapay zekâ: yıldız düğmesi, iskelet yükleme, sonuçlar ----------

        // 24'lük kutuda büyük ve küçük dört köşeli parıltı (yapay zekâ yıldızı).
        const string YildizVerisi =
            "M11,4 C11.6,9.2 14.8,12.4 20,13 C14.8,13.6 11.6,16.8 11,22 C10.4,16.8 7.2,13.6 2,13 C7.2,12.4 10.4,9.2 11,4 Z " +
            "M19.5,1.5 C19.7,3.3 20.7,4.3 22.5,4.5 C20.7,4.7 19.7,5.7 19.5,7.5 C19.3,5.7 18.3,4.7 16.5,4.5 C18.3,4.3 19.3,3.3 19.5,1.5 Z";

        static readonly Brush yzFircasi = YzFircasiYap();

        static Brush YzFircasiYap()
        {
            var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            b.GradientStops.Add(new GradientStop(Color.FromRgb(0x4C, 0x8D, 0xF6), 0));
            b.GradientStops.Add(new GradientStop(Color.FromRgb(0x9B, 0x72, 0xCB), 0.55));
            b.GradientStops.Add(new GradientStop(Color.FromRgb(0xE8, 0x61, 0x8C), 1));
            b.Freeze();
            return b;
        }

        Border YildizYap()
        {
            yildizSekli = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(YildizVerisi), Stretch = Stretch.Uniform, Width = 21, Height = 21, Fill = tema.Soluk,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1)
            };
            var b = new Border
            {
                Width = 38, Height = 38, CornerRadius = new CornerRadius(12), Background = Brushes.Transparent, Child = yildizSekli,
                Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 1, 0, 0), Visibility = Visibility.Collapsed, ToolTip = "Yapay zekâyla ara  (Shift+Enter)"
            };
            b.MouseEnter += (s, e) => { Yapay.Isit(); YildizBoya(); };
            b.MouseLeave += (s, e) => YildizBoya();
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; YzBaslat(); kutu.Focus(); };
            return b;
        }

        // Yazı varken görünür; yapay zekâ açıkken ya da fare üstündeyken renkli, yüklenirken nabız gibi atar.
        void YildizBoya()
        {
            if (yildiz == null) return;
            yildiz.Visibility = kutu.Text.Trim().Length > 0 && Yapay.Hazir ? Visibility.Visible : Visibility.Collapsed;
            bool ustunde = yildiz.IsMouseOver;
            yildizSekli.Fill = yzModu || ustunde ? yzFircasi : tema.Soluk;
            yildiz.Background = ustunde ? tema.Ustunde : Brushes.Transparent;
            var st = (ScaleTransform)yildizSekli.RenderTransform;
            if (yzModu && yzYukleniyor)
            {
                if (!st.HasAnimatedProperties)
                {
                    var a = new DoubleAnimation(1, 0.76, TimeSpan.FromMilliseconds(520))
                    {
                        AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                    };
                    st.BeginAnimation(ScaleTransform.ScaleXProperty, a);
                    st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
                }
            }
            else if (st.HasAnimatedProperties)
            {
                st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            }
        }

        // Yazılanı istem olarak gönderir; cevap gelene kadar iskelet satırlar gösterilir.
        void YzBaslat()
        {
            string istem = kutu.Text.Trim();
            if (istem.Length == 0 || !Yapay.Hazir) return;
            int nesil = ++yzNesli;
            aramaNesli++;   // yoldaki normal arama sonucu bu listenin üstüne yazmasın
            yzModu = true;
            yzYukleniyor = true;
            filtre = FiltreYok;
            cipTurleri.Clear();
            ciplar.Children.Clear();
            IskeletGoster();
            YildizBoya();
            Task.Factory.StartNew(() =>
            {
                List<Sonuc> l = null;
                string hata = null;
                try { l = Yapay.Ara(istem, () => nesil != yzNesli); }
                catch (YzHatasi e) { hata = e.Message; }
                catch (Exception e) { hata = "Beklenmeyen bir hata oldu"; Gunluk.Yaz("yapay zekâ: " + e); }
                if (nesil != yzNesli || (l == null && hata == null)) return;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (nesil != yzNesli || !yzModu) return;
                    yzYukleniyor = false;
                    YzSonuclariGoster(l, hata, istem);
                }));
            });
        }

        void YzKapat()
        {
            yzModu = false;
            yzYukleniyor = false;
            yzNesli++;
            IskeletDurdur();
            YildizBoya();
        }

        static Sonuc Bilgi(string baslik, string alt)
        {
            return new Sonuc { Tur = Turler.Bilgi, Ad = baslik, Yer = alt };
        }

        void YzSonuclariGoster(List<Sonuc> l, string hata, string istem)
        {
            List<Sonuc> r = hata != null ? new List<Sonuc> { Bilgi("Yapay zekâya ulaşılamadı", hata) } : (l ?? new List<Sonuc>());
            if (r.Count == 0) r.Add(Bilgi("Uygun bir sonuç bulunamadı", "Başka sözcüklerle sormayı deneyin"));
            r.Add(Arama.WebAramasi(istem));
            tumSonuclar = r;
            ListeyiKur();
            YildizBoya();
        }

        // Yüklenirken: simge ve iki yazı çubuğu biçiminde satırlar, üstlerinden soldan sağa bir parıltı geçer.
        void IskeletGoster()
        {
            IskeletDurdur();
            listeNesli++;
            liste = new List<Sonuc>();
            gorseller.Clear();
            satirPaneli.Children.Clear();
            secili = -1;
            enIyi = null;
            Color taban = tema.Koyu ? Color.FromArgb(0x1E, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x13, 0, 0, 0);
            Color parlak = tema.Koyu ? Color.FromArgb(0x3C, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x06, 0, 0, 0);
            var f = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 0), EndPoint = new Point(220, 0) };
            f.GradientStops.Add(new GradientStop(taban, 0));
            f.GradientStops.Add(new GradientStop(parlak, 0.5));
            f.GradientStops.Add(new GradientStop(taban, 1));
            iskeletKayma = new TranslateTransform(-240, 0);
            f.Transform = iskeletKayma;
            double[] oran = { 0.56, 0.4, 0.66, 0.47 };
            for (int i = 0; i < IskeletSatir; i++) satirPaneli.Children.Add(IskeletSatiri(f, oran[i % oran.Length]));
            iskeletKayma.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(-240, 620, TimeSpan.FromMilliseconds(1500)) { RepeatBehavior = RepeatBehavior.Forever });
            kaydirici.ScrollToTop();
            TamamlamaGuncelle();
            Boyutla();
        }

        UIElement IskeletSatiri(Brush f, double oran)
        {
            const double tam = 520;
            var izgara = new Grid { Height = SatirYuksek };
            izgara.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            izgara.ColumnDefinitions.Add(new ColumnDefinition());
            izgara.Children.Add(new Border
            {
                Width = IkonBoyu - 2, Height = IkonBoyu - 2, CornerRadius = new CornerRadius(8), Background = f, Margin = new Thickness(4, 0, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            });
            var yazilar = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 12, 1) };
            yazilar.Children.Add(new Border { Height = 12, Width = tam * oran, CornerRadius = new CornerRadius(6), Background = f, HorizontalAlignment = HorizontalAlignment.Left });
            yazilar.Children.Add(new Border
            {
                Height = 9, Width = tam * oran * 0.6, CornerRadius = new CornerRadius(4.5), Background = f,
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 7, 0, 0)
            });
            Grid.SetColumn(yazilar, 1);
            izgara.Children.Add(yazilar);
            return izgara;
        }

        void IskeletDurdur()
        {
            if (iskeletKayma == null) return;
            iskeletKayma.BeginAnimation(TranslateTransform.XProperty, null);
            iskeletKayma = null;
        }

        // Bilgi satırlarının simgesi: renkli yuvarlak kare üstünde beyaz yıldız.
        static ImageSource YzIkonu(int boyut)
        {
            string anahtar = "yz" + boyut;
            ImageSource hazir;
            if (komutIkonlari.TryGetValue(anahtar, out hazir)) return hazir;
            var g = new DrawingGroup();
            using (DrawingContext d = g.Open())
            {
                d.DrawRoundedRectangle(yzFircasi, null, new Rect(0, 0, boyut, boyut), boyut * 0.24, boyut * 0.24);
                double o = boyut * 0.6 / 24;
                d.PushTransform(new TranslateTransform(boyut / 2.0 - 12.25 * o, boyut / 2.0 - 11.75 * o));
                d.PushTransform(new ScaleTransform(o, o));
                d.DrawGeometry(Brushes.White, null, Geometry.Parse(YildizVerisi));
                d.Pop();
                d.Pop();
            }
            g.Freeze();
            var img = new DrawingImage(g);
            img.Freeze();
            komutIkonlari[anahtar] = img;
            return img;
        }

        // Denemeler (--yz / --iskelet): ekranda bir şey belirmeden.
        public void YzTesti() { YzBaslat(); }
        public bool YzBekliyor { get { return yzModu && yzYukleniyor; } }
        public void IskeletOnizle()
        {
            yzModu = true;
            yzYukleniyor = true;
            aramaNesli++;
            IskeletGoster();
            YildizBoya();
        }

        // ---------- Klavye ve açma ----------

        void TusBasildi(object sender, KeyEventArgs e)
        {
            Key k = e.Key == Key.System ? e.SystemKey : e.Key;
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0, shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            if (ctrl && !shift && ((k >= Key.D1 && k <= Key.D4) || (k >= Key.NumPad1 && k <= Key.NumPad4)))
            {
                CipSec(k >= Key.NumPad1 ? k - Key.NumPad1 : k - Key.D1);
                e.Handled = true;
                return;
            }
            switch (k)
            {
                case Key.Escape:
                    if (yzModu) { YzKapat(); AramaBaslat(); }   // yapay zekâdan çık, yazılanın normal sonuçlarına dön
                    else if (filtre != FiltreYok) { filtre = FiltreYok; CipBoya(); ListeyiKur(); }
                    else if (kutu.Text.Length > 0) kutu.Clear();
                    else Gizle();
                    e.Handled = true;
                    break;
                case Key.Down: SecimTasi(1); e.Handled = true; break;
                case Key.Up: SecimTasi(-1); e.Handled = true; break;
                case Key.PageDown: SecimTasi(GorunurSatir); e.Handled = true; break;
                case Key.PageUp: SecimTasi(-GorunurSatir); e.Handled = true; break;
                case Key.Enter:
                    if (shift && !ctrl) YzBaslat();   // Shift+Enter: yıldızla aynı
                    else Ac(SeciliSonuc(), ctrl);
                    e.Handled = true;
                    break;
                case Key.Tab: TamamlamayiKabulEt(); e.Handled = true; break;
                case Key.Right:
                    if (tamamlamaEki != null && kutu.SelectionLength == 0 && kutu.CaretIndex == kutu.Text.Length) { TamamlamayiKabulEt(); e.Handled = true; }
                    break;
                case Key.C:
                    if (ctrl && shift) { YoluKopyala(); e.Handled = true; }
                    break;
            }
        }

        void YoluKopyala()
        {
            Sonuc s = SeciliSonuc();
            if (s == null) return;
            string metin = s.Yol ?? s.Deger ?? s.Kimlik;
            if (string.IsNullOrEmpty(metin)) return;
            try { Clipboard.SetText(metin); } catch { }
            Gizle();
        }

        void Ac(Sonuc s, bool klasorde)
        {
            if (s == null || s.Tur == Turler.Bilgi) return;
            try
            {
                switch (s.Tur)
                {
                    case Turler.Hesap:
                        try { Clipboard.SetText(s.Deger); } catch { }
                        break;
                    case Turler.Web:
                    case Turler.Ayar:
                        if (Komutlar.Mi(s.Kimlik))
                        {
                            // Winlight'ın kendi komutu (görünüm): pencere açık kalır, yeni görünüm hemen görülür.
                            Kullanim.Ac(s, kutu.Text);
                            KomutCalistir(s.Kimlik);
                            return;
                        }
                        Baslat(s.Kimlik, null);
                        break;
                    case Turler.Uygulama:
                        Process.Start("explorer.exe", "shell:AppsFolder\\" + s.Kimlik);
                        break;
                    default:
                        if (klasorde) Process.Start("explorer.exe", "/select,\"" + s.Yol + "\"");
                        else if (s.Dizin) Process.Start("explorer.exe", "\"" + s.Yol + "\"");
                        else Baslat(s.Yol, UstKlasor(s.Yol), s.Arguman);
                        break;
                }
                Kullanim.Ac(s, kutu.Text);
            }
            catch (Exception e) { Gunluk.Yaz("açılamadı: " + (s.Yol ?? s.Kimlik) + " — " + e.Message); }
            Gizle();
        }

        void KomutCalistir(string kimlik)
        {
            string secim = Komutlar.Tema(kimlik);
            if (secim != null) TemaSecSonra(secim);
        }

        static void Baslat(string hedef, string klasor, string arguman = null)
        {
            var psi = new ProcessStartInfo(hedef) { UseShellExecute = true };
            if (!string.IsNullOrEmpty(arguman)) psi.Arguments = arguman;
            if (!string.IsNullOrEmpty(klasor)) psi.WorkingDirectory = klasor + (klasor.EndsWith(":") ? "\\" : "");
            Process.Start(psi);
        }

        // ---------- Test: ekran görüntüsü ----------

        public Int32Rect EkranAlani()
        {
            double o = Olcek();
            return new Int32Rect((int)Math.Round((Left + Kenar) * o), (int)Math.Round((Top + Kenar) * o), (int)Math.Round(Genislik * o), (int)Math.Round(yukseklik * o));
        }

        public void SecimiTasi(int d) { SecimTasi(d); }

        public Rect Konum()
        {
            KonumAyarla();
            return new Rect(Left + Kenar, Top + Kenar, Genislik, TamYuksek);
        }
    }
}
