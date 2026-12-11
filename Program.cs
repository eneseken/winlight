// Winlight: Win+Space ile açılan, Spotlight tarzı, Everything mantığıyla çalışan dosya/uygulama araması.
//   Winlight.exe                  normal çalışma (tek kopya; ikinci açılış pencereyi gösterir)
//   --kapat                       çalışan kopyayı kapatır
//   --sorgu=a|b --cikti=dosya     motor testi: dizini kurar, sorguları arar, sonuçları yazar (--yz: sorgular yapay zekâya istem olur)
//   --durum --cikti=dosya         dizin durumu
//   --ekran=dosya.png [--sorgu=x] [--gizli] [--tema=acik|koyu] [--yz | --iskelet]
//                                 pencereyi etkinleştirmeden gösterip görüntüsünü alır (--gizli: ekran dışında, kullanıcı görmez;
//                                 --yz: yapay zekâ sonuçlarını bekler; --iskelet: yükleniyor görünümü)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: System.Reflection.AssemblyTitle("Winlight")]
[assembly: System.Reflection.AssemblyProduct("Winlight")]

namespace Winlight
{
    // Kullanıcı tercihleri (ayarlar.txt, "anahtar=değer" satırları). Şimdilik yalnızca görünüm: otomatik | acik | koyu.
    static class Tercihler
    {
        static readonly object kilit = new object();
        static Dictionary<string, string> degerler;

        static string Dosya { get { return Path.Combine(Program.VeriKlasoru, "ayarlar.txt"); } }

        static void Yukle()
        {
            if (degerler != null) return;
            degerler = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(Dosya)) return;
                foreach (string satir in File.ReadAllLines(Dosya, Encoding.UTF8))
                {
                    int e = satir.IndexOf('=');
                    if (e > 0) degerler[satir.Substring(0, e).Trim()] = satir.Substring(e + 1).Trim();
                }
            }
            catch (Exception ex) { Gunluk.Yaz("ayarlar okunamadı: " + ex.Message); }
        }

        public static string Al(string anahtar, string varsayilan)
        {
            lock (kilit)
            {
                Yukle();
                string d;
                return degerler.TryGetValue(anahtar, out d) && d.Length > 0 ? d : varsayilan;
            }
        }

        public static bool YalnizcaBellek;   // denemelerde kullanıcının ayar dosyasına dokunma

        public static void Yaz(string anahtar, string deger)
        {
            lock (kilit)
            {
                Yukle();
                degerler[anahtar] = deger;
                if (YalnizcaBellek) return;
                try
                {
                    var sb = new StringBuilder();
                    foreach (KeyValuePair<string, string> kv in degerler) sb.Append(kv.Key).Append('=').Append(kv.Value).Append("\r\n");
                    File.WriteAllText(Dosya, sb.ToString(), new UTF8Encoding(false));
                }
                catch (Exception ex) { Gunluk.Yaz("ayarlar yazılamadı: " + ex.Message); }
            }
        }

        // Denemelerde (--tema=...) dosyaya yazmadan geçici seçim.
        public static void Gecici(string anahtar, string deger)
        {
            lock (kilit) { Yukle(); degerler[anahtar] = deger; }
        }
    }

    static class Gunluk
    {
        static readonly object kilit = new object();

        public static void Yaz(string s)
        {
            lock (kilit)
            {
                try
                {
                    string f = Path.Combine(Program.VeriKlasoru, "gunluk.txt");
                    var fi = new FileInfo(f);
                    if (fi.Exists && fi.Length > 512 * 1024) File.Delete(f);
                    File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + Environment.NewLine, Encoding.UTF8);
                }
                catch { }
            }
        }
    }

    static class Program
    {
        public static readonly string VeriKlasoru = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Winlight");

        static Dictionary<string, string> Argumanlar(string[] args)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string a in args)
            {
                if (!a.StartsWith("--")) continue;
                int e = a.IndexOf('=');
                if (e < 0) d[a.Substring(2)] = "";
                else d[a.Substring(2, e - 2)] = a.Substring(e + 1);
            }
            return d;
        }

        [STAThread]
        static int Main(string[] args)
        {
            Directory.CreateDirectory(VeriKlasoru);
            var a = Argumanlar(args);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Gunluk.Yaz("beklenmeyen hata: " + e.ExceptionObject);
            try
            {
                if (a.ContainsKey("kapat")) { Sinyal("Local\\Winlight_Cikis"); return 0; }
                if (a.ContainsKey("ekran")) return EkranTesti(a);
                if (a.ContainsKey("sorgu") || a.ContainsKey("durum")) return MotorTesti(a);
                return Calis();
            }
            catch (Exception e)
            {
                Gunluk.Yaz("başlatılamadı: " + e);
                return 1;
            }
        }

        static void Sinyal(string ad)
        {
            EventWaitHandle h;
            if (EventWaitHandle.TryOpenExisting(ad, out h)) using (h) h.Set();
        }

        static void Dinle(string ad, Action is_)
        {
            var h = new EventWaitHandle(false, EventResetMode.AutoReset, ad);
            var t = new Thread(() => { while (true) { h.WaitOne(); is_(); } });
            t.IsBackground = true;
            t.Start();
        }

        static int Calis()
        {
            bool yeni;
            var tek = new Mutex(true, "Local\\Winlight_Tek", out yeni);
            if (!yeni) { Sinyal("Local\\Winlight_Goster"); return 0; }

            Gunluk.Yaz("başladı");
            Kullanim.Yukle();
            Dizin.Baslat();
            Uygulamalar.Yenile(true);

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += (s, e) => { Gunluk.Yaz("arayüz hatası: " + e.Exception); e.Handled = true; };
            Dispatcher d = app.Dispatcher;
            Ikonlar.Baslat(d);
            Arkaplan.Baslat();
            var pencere = new AnaPencere();
            pencere.OnHazirla();
            Kisayol.Baslat(() => d.BeginInvoke(new Action(pencere.AcKapa)));
            Dinle("Local\\Winlight_Goster", () => d.BeginInvoke(new Action(pencere.Goster)));
            Dinle("Local\\Winlight_Cikis", () => d.BeginInvoke(new Action(() => app.Shutdown())));
            app.SessionEnding += (s, e) => { try { Dizin.KapanirkenKaydet(); } catch { } };   // oturum kapanırken / kapatılırken
            app.Run();
            Kisayol.Durdur();
            try { Dizin.KapanirkenKaydet(); } catch (Exception e) { Gunluk.Yaz("kapanış kaydı: " + e.Message); }
            Gunluk.Yaz("kapandı");
            GC.KeepAlive(tek);
            return 0;
        }

        static bool Bekle(Func<bool> kosul, int ms)
        {
            var sw = Stopwatch.StartNew();
            while (!kosul()) { if (sw.ElapsedMilliseconds > ms) return false; Thread.Sleep(100); }
            return true;
        }

        static int MotorTesti(Dictionary<string, string> a)
        {
            Dizin.KayitYok = true;
            string cikti;
            if (!a.TryGetValue("cikti", out cikti) || cikti.Length == 0) cikti = Path.Combine(VeriKlasoru, "test.txt");
            var sb = new StringBuilder();
            var sw = Stopwatch.StartNew();
            Dizin.Baslat();
            Uygulamalar.Yenile(true);
            bool hazir = Bekle(() => Dizin.Hazir, 240000);
            long hazirMs = sw.ElapsedMilliseconds;
            Bekle(() => Uygulamalar.Yuklendi, 15000);
            sb.AppendLine("hizmet: " + (Dizin.HizmetVar ? "bağlı" : "yok") + ", hazır: " + hazir + " (" + hazirMs + " ms), durum: " + Dizin.Durum);
            long toplam = 0;
            foreach (Birim b in Dizin.Birimler)
            {
                long bellek = (long)b.Kayit.Length * 24 + (long)b.Havuz.Length * 2;
                sb.AppendLine(b.Harf + ": " + b.HamSayi + " kayıt okundu, " + b.Sayi + " dizinde, kaynak " + (b.HizmettenGeldi ? "MFT" : "klasör tarama") +
                    ", ~" + (bellek >> 20) + " MB, günlük " + b.GunlukKimligi.ToString("X") + " usn " + b.SonrakiUsn);
                toplam += b.Sayi;
            }
            sb.AppendLine("uygulama: " + Uygulamalar.Liste.Length + ", toplam kayıt: " + toplam + ", işlem belleği: " + (Process.GetCurrentProcess().WorkingSet64 >> 20) + " MB");
            string sorgular;
            bool yz = a.ContainsKey("yz");
            if (a.TryGetValue("sorgu", out sorgular))
            {
                foreach (string q in sorgular.Split('|'))
                {
                    if (q.Trim().Length == 0) continue;
                    if (yz) { YzMotorTesti(q, sb); continue; }
                    Arama.Ara(q, () => false);   // ısınma
                    var s2 = Stopwatch.StartNew();
                    List<Sonuc> l = Arama.Ara(q, () => false);
                    long ms = s2.ElapsedMilliseconds;
                    sb.AppendLine();
                    sb.AppendLine("== " + q + "  (" + ms + " ms, " + l.Count + " sonuç)");
                    for (int i = 0; i < l.Count && i < 14; i++)
                    {
                        Sonuc s = l[i];
                        sb.AppendLine(string.Format("  {0,7:0.0}  {1,-14} {2}   {3}", s.Puan, Turler.Tekil(s.Dizin ? Turler.Klasor : s.Tur), s.Ad, s.Yol ?? s.Kimlik ?? ""));
                    }
                }
            }
            File.WriteAllText(cikti, sb.ToString(), new UTF8Encoding(true));
            return 0;
        }

        // Yapay zekâ: modelin döndürdüğü öğeler ve bunların bu bilgisayardaki karşılıkları.
        static void YzMotorTesti(string q, StringBuilder sb)
        {
            sb.AppendLine();
            var sw = Stopwatch.StartNew();
            try
            {
                List<YzOge> ogeler = Yapay.Sor(q);
                long agMs = sw.ElapsedMilliseconds;
                List<Sonuc> l = Yapay.Coz(ogeler, () => false);
                sb.AppendLine("== " + q + "  (model " + agMs + " ms, toplam " + sw.ElapsedMilliseconds + " ms)");
                foreach (YzOge o in ogeler)
                    sb.AppendLine("   öğe  [" + o.Tur + "] " + o.Ad + "  |  " + o.Yer + "  |  " + o.Hedef + "  " +
                        string.Join(",", o.Aramalar ?? new string[0]) + "  " + string.Join(",", o.Uzantilar ?? new string[0]));
                foreach (Sonuc s in l)
                    sb.AppendLine("   →  " + Turler.Tekil(s.Dizin ? Turler.Klasor : s.Tur) + "  " + s.Ad + "  |  " + (s.Yer ?? "(gerçek konum)") +
                        "  |  " + (s.Yol ?? s.Kimlik) + (s.Arguman != null ? " " + s.Arguman : ""));
            }
            catch (Exception e) { sb.AppendLine("== " + q + "  HATA: " + e.Message); }
        }

        // Pencereyi etkinleştirmeden (odak çalmadan) kısa süre gösterip görüntüsünü alır: buzlu cam etkisini denetlemek için.
        static int EkranTesti(Dictionary<string, string> a)
        {
            Dizin.KayitYok = true;
            string dosya = a["ekran"];
            string sorgu;
            a.TryGetValue("sorgu", out sorgu);
            Dizin.Baslat();
            Uygulamalar.Yenile(true);
            if (!string.IsNullOrEmpty(sorgu)) { Bekle(() => Dizin.Hazir, 240000); Bekle(() => Uygulamalar.Yuklendi, 15000); }
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Ikonlar.Baslat(app.Dispatcher);
            Arkaplan.Baslat();
            Tercihler.YalnizcaBellek = true;
            string tema, gecis;
            if (a.TryGetValue("tema", out tema) && tema.Length > 0) Tercihler.Gecici("tema", tema);
            a.TryGetValue("gecis", out gecis);   // deneme: pencere açıkken görünümü değiştir (canlı yeniden kurulum)
            var p = new AnaPencere();
            p.EkranDisi = a.ContainsKey("gizli");
            if (p.EkranDisi) { p.Left = -32000; p.Top = -32000; }   // ön hazırlıktaki anlık gösterim de ekran dışında olsun
            p.OnHazirla();
            int asagi = 0;
            string s;
            if (a.TryGetValue("asagi", out s)) int.TryParse(s, out asagi);
            bool zeminli = a.ContainsKey("zemin");
            Window zemin = null;
            var zaman = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            int adim = 0;
            bool yz = a.ContainsKey("yz"), iskelet = a.ContainsKey("iskelet");
            zaman.Tick += (o, e) =>
            {
                adim++;
                if (adim == 1 && zeminli) { Rect r = p.Konum(); zemin = ZeminYap(r); zemin.Show(); }
                else if (adim == 2) p.TestGoster(sorgu);
                else if (adim == 3 && yz) p.YzTesti();
                else if (adim == 3 && iskelet) p.IskeletOnizle();
                else if (adim == 5 && asagi > 0) p.SecimiTasi(asagi);
                else if (adim == 6 && !string.IsNullOrEmpty(gecis)) p.TemaSec(gecis);
                else if (adim >= 8)
                {
                    if (yz && p.YzBekliyor && adim < 80) return;   // yapay zekâ yanıtını bekle (en çok ~30 sn)
                    try
                    {
                        Int32Rect r = p.EkranAlani();
                        if (zeminli) r = new Int32Rect(r.X - 30, r.Y - 30, r.Width + 60, r.Height + 60);
                        Kaydet(r, dosya);
                    }
                    catch (Exception ex) { Gunluk.Yaz("ekran testi: " + ex); }
                    try { IcerikKaydet(p, Path.ChangeExtension(dosya, ".icerik.png")); }
                    catch (Exception ex) { Gunluk.Yaz("içerik testi: " + ex); }
                    if (a.ContainsKey("menu"))
                    {
                        try { p.MenuOnizle(Path.ChangeExtension(dosya, ".menu.png")); }
                        catch (Exception ex) { Gunluk.Yaz("menü testi: " + ex); }
                    }
                    p.Gizle();
                    if (zemin != null) zemin.Close();
                    zaman.Stop();
                    app.Shutdown();
                }
            };
            zaman.Start();
            app.Run();
            return 0;
        }

        // Buzlu cam etkisini görmek için arkaya renkli bir deneme zemini (etkinleştirilmeden gösterilir).
        static Window ZeminYap(Rect r)
        {
            var g = new System.Windows.Controls.Grid
            {
                Background = new System.Windows.Media.LinearGradientBrush(System.Windows.Media.Color.FromRgb(0xFF, 0x6A, 0x2A),
                    System.Windows.Media.Color.FromRgb(0x24, 0x6B, 0xFF), 25)
            };
            var y = new System.Windows.Controls.TextBlock
            {
                Text = "WINLIGHT  ●  ▲  ■\nDENEME ZEMİNİ 0123456789\nabcçdefgğhıijklmnoöprsştuüvyz",
                FontSize = 46, FontWeight = FontWeights.Bold, Foreground = System.Windows.Media.Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center
            };
            g.Children.Add(new System.Windows.Shapes.Ellipse { Width = 260, Height = 260, Fill = System.Windows.Media.Brushes.Yellow, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(40, 30, 0, 0) });
            g.Children.Add(new System.Windows.Shapes.Rectangle { Width = 300, Height = 160, Fill = System.Windows.Media.Brushes.LimeGreen, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 40, 30) });
            g.Children.Add(y);
            return new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Topmost = true,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = r.Left - 60, Top = r.Top - 60, Width = r.Width + 120, Height = r.Height + 120, Content = g
            };
        }

        // Pencere içeriğini (DWM olmadan) koyu bir zemin üzerine çizer: yerleşimi ayrıca denetlemek için.
        static void IcerikKaydet(Window p, string dosya)
        {
            var el = (FrameworkElement)p.Content;
            int w = (int)Math.Ceiling(el.ActualWidth), h = (int)Math.Ceiling(el.ActualHeight);
            var dv = new System.Windows.Media.DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var ap = p as AnaPencere;
                if (ap != null && ap.EkranDisi) dc.DrawImage(ap.DuvarArkasi(), new Rect(0, 0, w, h));   // camın arkasındaki sahte duvar kâğıdı
                else dc.DrawRectangle(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x2B, 0x2D, 0x33)), null, new Rect(0, 0, w, h));
                // Viewbox mutlak: görsel, içeriğin sınırlarına göre gerilmeden 1:1 çizilir (kısa listede de doğru oran).
                dc.DrawRectangle(new System.Windows.Media.VisualBrush(el)
                {
                    ViewboxUnits = System.Windows.Media.BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, w, h), Stretch = System.Windows.Media.Stretch.Fill
                }, null, new Rect(0, 0, w, h));
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(dosya)) enc.Save(fs);
            Gunluk.Yaz("içerik: " + w + "x" + h + ", görünür=" + p.IsVisible + ", konum=" + p.Left + "," + p.Top);
        }

        static void Kaydet(Int32Rect r, string dosya)
        {
            IntPtr ekran = Yerel.GetDC(IntPtr.Zero);
            IntPtr dc = Yerel.CreateCompatibleDC(ekran);
            IntPtr bmp = Yerel.CreateCompatibleBitmap(ekran, r.Width, r.Height);
            IntPtr eski = Yerel.SelectObject(dc, bmp);
            try
            {
                Yerel.BitBlt(dc, 0, 0, r.Width, r.Height, ekran, r.X, r.Y, 0x00CC0020 | 0x40000000);
                Yerel.SelectObject(dc, eski);
                BitmapSource bs = Imaging.CreateBitmapSourceFromHBitmap(bmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bs));
                using (var fs = File.Create(dosya)) enc.Save(fs);
            }
            finally
            {
                Yerel.DeleteObject(bmp);
                Yerel.DeleteDC(dc);
                Yerel.ReleaseDC(IntPtr.Zero, ekran);
            }
        }
    }
}
