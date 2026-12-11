// Dizinin kaynakları: WinlightServis (MFT + USN günlüğü), hizmet yoksa klasör taraması; uygulama listesi; ayarlar.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace Winlight
{
    sealed class ServisIstemcisi : IDisposable
    {
        readonly NamedPipeClientStream boru;
        readonly BinaryReader r;
        readonly BinaryWriter w;

        ServisIstemcisi(NamedPipeClientStream b)
        {
            boru = b;
            r = new BinaryReader(b);
            w = new BinaryWriter(b);
        }

        public static ServisIstemcisi Baglan(int ms)
        {
            NamedPipeClientStream b = null;
            try
            {
                b = new NamedPipeClientStream(".", "WinlightServis", PipeAccessRights.ReadData | PipeAccessRights.WriteData,
                    PipeOptions.None, TokenImpersonationLevel.Anonymous, HandleInheritability.None);
                b.Connect(ms);
                return new ServisIstemcisi(b);
            }
            catch (Exception)
            {
                if (b != null) b.Dispose();
                return null;
            }
        }

        public List<char> Birimler()
        {
            w.Write((byte)1);
            w.Flush();
            int n = r.ReadInt32();
            var l = new List<char>();
            for (int i = 0; i < n; i++) l.Add((char)r.ReadByte());
            return l;
        }

        public int Tara(char harf, out ulong kimlik, out long ilk, out long sonraki, Action<byte[], int> parca)
        {
            kimlik = 0; ilk = 0; sonraki = 0;
            w.Write((byte)2);
            w.Write((byte)harf);
            w.Flush();
            int durum = r.ReadInt32();
            if (durum != 0) return durum;
            kimlik = r.ReadUInt64();
            ilk = r.ReadInt64();
            sonraki = r.ReadInt64();
            byte[] buf = new byte[1 << 18];
            while (true)
            {
                int uz = r.ReadInt32();
                if (uz == 0) return 0;
                if (uz < 0) return r.ReadInt32();
                if (uz > buf.Length) buf = new byte[uz];
                TamOku(buf, uz);
                parca(buf, uz);
            }
        }

        public int Oku(char harf, long bas, ulong kimlik, byte[] buf, out int uz)
        {
            uz = 0;
            w.Write((byte)3);
            w.Write((byte)harf);
            w.Write(bas);
            w.Write(kimlik);
            w.Flush();
            int durum = r.ReadInt32();
            if (durum != 0) return durum;
            uz = r.ReadInt32();
            if (uz < 0 || uz > buf.Length) throw new IOException("geçersiz uzunluk");
            TamOku(buf, uz);
            return 0;
        }

        void TamOku(byte[] buf, int uz)
        {
            int o = 0;
            while (o < uz)
            {
                int k = boru.Read(buf, o, uz - o);
                if (k <= 0) throw new EndOfStreamException();
                o += k;
            }
        }

        public void Dispose()
        {
            try { boru.Dispose(); } catch { }
        }
    }

    // Dizini kuran ve güncel tutan arka plan iş parçacığı.
    static class Dizin
    {
        public static readonly ReaderWriterLockSlim Kilit = new ReaderWriterLockSlim(LockRecursionPolicy.NoRecursion);
        public static volatile Birim[] Birimler = new Birim[0];
        public static volatile string Durum = "Başlıyor";
        public static volatile bool Hazir, HizmetVar;
        static readonly AutoResetEvent uyandir = new AutoResetEvent(false);

        public static void Baslat()
        {
            var t = new Thread(Dongu);
            t.IsBackground = true;
            t.Name = "dizin";
            t.Start();
        }

        public static void Uyandir() { uyandir.Set(); }

        // ---- Diske kayıt: açılışta saniyenin altında hazır olmak için (Everything'in veritabanı gibi) ----

        static string KayitDosyasi(char harf) { return Path.Combine(Program.VeriKlasoru, "dizin-" + harf + ".bin"); }

        static void KayitlariYukle()
        {
            var liste = new List<Birim>();
            try
            {
                foreach (string f in Directory.GetFiles(Program.VeriKlasoru, "dizin-?.bin"))
                {
                    char harf = char.ToUpperInvariant(Path.GetFileNameWithoutExtension(f)[6]);
                    var sw = Stopwatch.StartNew();
                    try
                    {
                        Birim b;
                        using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16))
                            b = Birim.Yukle(fs, harf, KullaniciKlasoru(harf));
                        if (b == null) { Gunluk.Yaz(harf + ": kayıtlı dizin geçersiz, yok sayıldı"); continue; }
                        liste.Add(b);
                        Gunluk.Yaz(harf + ": dizin kayıttan yüklendi, " + b.Sayi + " kayıt, " + sw.ElapsedMilliseconds + " ms");
                    }
                    catch (Exception e) { Gunluk.Yaz(harf + ": kayıtlı dizin okunamadı: " + e.Message); }
                }
            }
            catch (Exception e) { Gunluk.Yaz("kayıtlı dizinler aranamadı: " + e.Message); }
            if (liste.Count == 0) return;
            Yayimla(liste.ToArray());
            Durum = "Hazır (kayıttan; değişiklikler okunuyor)";
        }

        // Yalnızca dizin iş parçacığı yazdığı için orada kilitsiz çağrılabilir; başka iş parçacığından okuma kilidiyle.
        public static bool KayitYok;   // denemeler (--ekran, --sorgu) çalışan uygulamanın dizin dosyasına yazmasın

        static void BirimKaydet(Birim b)
        {
            if (KayitYok) return;
            lock (kayitKilidi)   // kapanıştaki kayıt ile dönemsel kayıt aynı geçici dosyaya yazmasın
            {
                string f = KayitDosyasi(b.Harf), gecici = f + ".yeni";
                var sw = Stopwatch.StartNew();
                try
                {
                    using (var fs = new FileStream(gecici, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
                    {
                        b.Kaydet(fs);
                        fs.Flush(true);   // yer değiştirmeden önce gerçekten diske: elektrik kesilirse yarım dosya kalmasın
                    }
                    if (File.Exists(f)) File.Replace(gecici, f, null);
                    else File.Move(gecici, f);
                    Gunluk.Yaz(b.Harf + ": dizin kaydedildi (" + (new FileInfo(f).Length >> 20) + " MB, " + sw.ElapsedMilliseconds + " ms)");
                }
                catch (Exception e)
                {
                    Gunluk.Yaz(b.Harf + ": dizin kaydedilemedi: " + e.Message);
                    try { File.Delete(gecici); } catch { }
                }
            }
        }

        static readonly object kayitKilidi = new object();

        static void HepsiniKaydet()
        {
            foreach (Birim b in Birimler) BirimKaydet(b);
        }

        // Uygulama kapanırken: dizin iş parçacığı o an değişiklik uyguluyor olabilir, okuma kilidiyle kaydet.
        public static void KapanirkenKaydet()
        {
            if (!Hazir || !kayitBekliyor) return;
            if (!Kilit.TryEnterReadLock(3000)) return;
            try { HepsiniKaydet(); kayitBekliyor = false; }
            finally { Kilit.ExitReadLock(); }
        }

        static volatile bool kayitBekliyor;

        static bool HizmetKurulu()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\WinlightIndeks"))
                    return k != null;
            }
            catch { return true; }
        }

        public static string KullaniciKlasoru(char harf)
        {
            string ev = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (string.IsNullOrEmpty(ev) || char.ToUpperInvariant(ev[0]) != harf) return null;
            string ust = Path.GetFileName(Path.GetDirectoryName(ev) ?? "");
            return string.Equals(ust, "Users", StringComparison.OrdinalIgnoreCase) ? Path.GetFileName(ev) : null;
        }

        static void Yayimla(Birim[] yeni)
        {
            Kilit.EnterWriteLock();
            try { Birimler = yeni; Hazir = true; }
            finally { Kilit.ExitWriteLock(); }
        }

        static void Degistir(Birim eski, Birim yeni)
        {
            Kilit.EnterWriteLock();
            try
            {
                var l = new List<Birim>(Birimler);
                int i = l.IndexOf(eski);
                if (i >= 0) l[i] = yeni; else l.Add(yeni);
                Birimler = l.ToArray();
            }
            finally { Kilit.ExitWriteLock(); }
        }

        static void Dongu()
        {
            int basarisiz = 0;
            DateTime sonKlasorTaramasi = DateTime.MinValue;
            KayitlariYukle();
            while (true)
            {
                try
                {
                    using (ServisIstemcisi s = ServisIstemcisi.Baglan(1500))
                    {
                        if (s != null)
                        {
                            basarisiz = 0;
                            HizmetVar = true;
                            HizmetleCalis(s);
                        }
                    }
                }
                catch (Exception e) { Gunluk.Yaz("hizmet bağlantısı koptu: " + e.Message); }
                HizmetVar = false;
                // Hizmet açılışta geç başlayabilir ya da yeniden başlıyor olabilir: yarım dakika sık dene,
                // sonra klasör taramasına geç (eldeki dizin bu arada kullanılmaya devam eder).
                if (++basarisiz <= 12 && HizmetKurulu()) { if (!Hazir) Durum = "Dizin hizmeti bekleniyor"; Thread.Sleep(2500); continue; }
                bool hizmetten = false;
                foreach (Birim b in Birimler) if (b.HizmettenGeldi) hizmetten = true;
                TimeSpan gecen = DateTime.UtcNow - sonKlasorTaramasi;
                if (!Hazir || hizmetten || gecen > TimeSpan.FromMinutes(60) || (Izleyici.Tasti && gecen > TimeSpan.FromMinutes(10)))
                {
                    KlasorTara();
                    sonKlasorTaramasi = DateTime.UtcNow;
                }
                Thread.Sleep(30000);
            }
        }

        static void HizmetleCalis(ServisIstemcisi s)
        {
            List<char> harfler = s.Birimler();
            Izleyici.Durdur();
            byte[] buf = new byte[(1 << 16) + 4096];
            var eski = Birimler;
            var liste = new List<Birim>();
            var tamTaramaZamani = new Dictionary<char, DateTime>();
            foreach (char h in harfler)
            {
                Birim mevcut = null;
                foreach (Birim b in eski) if (b.Harf == h && b.HizmettenGeldi) mevcut = b;
                int uz;
                if (mevcut != null && s.Oku(h, mevcut.SonrakiUsn, mevcut.GunlukKimligi, buf, out uz) == 0)
                {
                    liste.Add(mevcut);   // günlük hâlâ geçerli: yalnızca aradaki değişiklikler aşağıda okunur
                    tamTaramaZamani[h] = DateTime.UtcNow;
                }
                else
                {
                    Birim yeni = TamTara(s, h);
                    if (yeni != null) { liste.Add(yeni); tamTaramaZamani[h] = DateTime.UtcNow; BirimKaydet(yeni); }
                }
            }
            Yayimla(liste.ToArray());
            Durum = "Hazır";
            DateTime sonKayit = DateTime.UtcNow, sonBosaltma = DateTime.MinValue;
            bool yetisiyor = true, sikistirildi = false;

            while (true)
            {
                if (!yetisiyor) uyandir.WaitOne(1000);
                yetisiyor = false;
                foreach (Birim b in Birimler)
                {
                    if (!b.HizmettenGeldi) continue;
                    bool yeniden = false;
                    for (int tur = 0; tur < 256; tur++)
                    {
                        int uz;
                        int d = s.Oku(b.Harf, b.SonrakiUsn, b.GunlukKimligi, buf, out uz);
                        if (d != 0) { Gunluk.Yaz(b.Harf + ": değişiklik günlüğü okunamadı (" + d + "), yeniden taranacak"); yeniden = true; break; }
                        if (uz <= 8) break;
                        Kilit.EnterWriteLock();
                        try { b.GunlukParcasiUygula(buf, uz); }
                        finally { Kilit.ExitWriteLock(); }
                        kayitBekliyor = true;
                        if (tur == 255) yetisiyor = true;   // birikmiş değişiklik çok: beklemeden devam et
                    }
                    if (!yeniden && b.SinifKirli && (DateTime.UtcNow - b.KirlenmeZamani).TotalSeconds > 2)
                    {
                        Kilit.EnterWriteLock();
                        try { b.SiniflariHesapla(); b.Sikistir(); }
                        finally { Kilit.ExitWriteLock(); }
                        sikistirildi = true;
                    }
                    DateTime son;
                    tamTaramaZamani.TryGetValue(b.Harf, out son);
                    if (yeniden || (b.YenidenTara && DateTime.UtcNow - son > TimeSpan.FromMinutes(2)) || b.Silinen > b.Sayi / 5 + 50000
                        || DateTime.UtcNow - son > TimeSpan.FromHours(12))
                    {
                        Birim yeni = TamTara(s, b.Harf);
                        tamTaramaZamani[b.Harf] = DateTime.UtcNow;
                        if (yeni != null) { Degistir(b, yeni); BirimKaydet(yeni); }
                        break;   // Birimler değişti
                    }
                }
                // Sıkıştırma dizilerin hepsini yeniden ayırır: eskilerin belleği (~50 MB) işletim sistemine geri verilsin.
                if (sikistirildi && !yetisiyor && DateTime.UtcNow - sonBosaltma > TimeSpan.FromMinutes(5))
                {
                    Bosalt();
                    sikistirildi = false;
                    sonBosaltma = DateTime.UtcNow;
                }
                // Asıl kayıt kapanışta; bu yalnızca çökme / elektrik kesintisine karşı (diske gereksiz yazmamak için seyrek).
                if (kayitBekliyor && !yetisiyor && DateTime.UtcNow - sonKayit > TimeSpan.FromMinutes(60))
                {
                    HepsiniKaydet();   // dizin iş parçacığı tek yazar: kilit gerekmez
                    kayitBekliyor = false;
                    sonKayit = DateTime.UtcNow;
                }
            }
        }

        static Birim TamTara(ServisIstemcisi s, char harf)
        {
            var sw = Stopwatch.StartNew();
            Durum = harf + ": dizin hazırlanıyor";
            var b = new Birim(harf, KullaniciKlasoru(harf), 1 << 20);
            ulong kimlik;
            long ilk, sonraki;
            int d = s.Tara(harf, out kimlik, out ilk, out sonraki, (buf, uz) => b.TaramaParcasiEkle(buf, uz));
            if (d != 0) { Gunluk.Yaz(harf + ": taranamadı (" + d + ")"); return null; }
            long taramaMs = sw.ElapsedMilliseconds;
            b.GunlukKimligi = kimlik;
            b.IlkUsn = ilk;
            b.SonrakiUsn = sonraki;
            b.HizmettenGeldi = true;
            b.SiniflariHesapla();
            b.Sikistir();
            Bosalt();
            Gunluk.Yaz(harf + ": " + b.HamSayi + " kayıt okundu (" + taramaMs + " ms), " + b.Sayi + " tanesi dizinde, toplam " + sw.ElapsedMilliseconds + " ms");
            return b;
        }

        [DllImport("kernel32.dll")] static extern bool SetThreadPriority(IntPtr thread, int oncelik);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();

        static void KlasorTara()
        {
            DateTime bas = DateTime.UtcNow;
            Izleyici.Tasti = false;
            Izleyici.Baslat();
            var liste = new List<Birim>();
            SetThreadPriority(GetCurrentThread(), 0x00010000);   // arka plan kipi: disk ve işlemciyi düşük öncelikle kullan
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    try { if (d.DriveType != DriveType.Fixed || !d.IsReady) continue; }
                    catch { continue; }
                    char h = char.ToUpperInvariant(d.Name[0]);
                    Durum = h + ": klasörler taranıyor";
                    var sw = Stopwatch.StartNew();
                    Birim b = KlasorTarayici.Tara(h, KullaniciKlasoru(h));
                    Gunluk.Yaz(h + ": klasör taraması " + b.Sayi + " kayıt, " + sw.ElapsedMilliseconds + " ms (hizmet yok)");
                    liste.Add(b);
                    if (!Hazir) Yayimla(liste.ToArray());
                }
            }
            finally { SetThreadPriority(GetCurrentThread(), 0x00020000); }
            Yayimla(liste.ToArray());
            Izleyici.Buda(bas);
            Bosalt();
            HepsiniKaydet();   // bir dahaki açılışta tarama bitene kadar bu kullanılır
            Durum = "Hazır (klasör taraması + izleme)";
        }

        // Tarama sırasında büyüyüp bırakılan büyük diziler (LOH) sıkıştırılmazsa bellek işletim sistemine dönmez.
        static void Bosalt()
        {
            System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect();
        }
    }

    // Hizmet kurulu değilse: klasörleri tek tek dolaşarak dizin kurar (daha yavaş, değişiklik izleme yok).
    static class KlasorTarayici
    {
        sealed class Is { public string Yol; public uint Kayit; public byte Sinif, Derin; }

        public static unsafe Birim Tara(char harf, string kullanici)
        {
            var b = new Birim(harf, kullanici, 1 << 18);
            long simdi = DateTime.UtcNow.ToFileTimeUtc();
            b.IlkUsn = simdi - TimeSpan.FromDays(30).Ticks;
            b.SonrakiUsn = simdi;
            uint sonraki = 16;
            var yigin = new Stack<Is>();
            yigin.Push(new Is { Yol = harf + ":\\", Kayit = Birim.KokKayit, Sinif = Bolge.Kok });
            while (yigin.Count > 0)
            {
                Is ust = yigin.Pop();
                WIN32_FIND_DATA v;
                IntPtr h = Yerel.FindFirstFileEx(@"\\?\" + ust.Yol + "*", 1, out v, 0, IntPtr.Zero, 2);
                if (h == new IntPtr(-1)) continue;
                try
                {
                    do
                    {
                        string ad = v.cFileName;
                        if (ad == "." || ad == "..") continue;
                        uint attr = v.dwFileAttributes;
                        bool dizin = (attr & 0x10) != 0, gs = (attr & 6) == 6;
                        byte s;
                        if (!dizin && ust.Sinif != Bolge.Kok && ust.Sinif != Bolge.Kullanicilar) s = gs ? Bolge.Disla : ust.Sinif;
                        else s = Kurallar.Kural(ust.Sinif, ad, gs, dizin, kullanici);
                        if (s == Bolge.Disla) continue;
                        long yazma = ((long)v.ftLastWriteHigh << 32) | v.ftLastWriteLow;
                        int idx;
                        fixed (char* p = ad) idx = b.Ekle(sonraki, ust.Kayit, p, ad.Length, attr, yazma);
                        b.Sinif[idx] = s;
                        byte derin = (byte)Math.Min(255, ust.Derin + 1);
                        b.Derin[idx] = derin;
                        if (dizin && (attr & 0x400) == 0) yigin.Push(new Is { Yol = ust.Yol + ad + "\\", Kayit = sonraki, Sinif = s, Derin = derin });
                        sonraki++;
                    } while (Yerel.FindNextFile(h, out v));
                }
                finally { Yerel.FindClose(h); }
            }
            b.HamSayi = b.Sayi;
            return b;
        }
    }

    // Hizmet yokken: klasör taramasından sonraki değişiklikleri izler (Everything'in klasör izleme kipi gibi, ReadDirectoryChangesW).
    // Yeni/yeniden adlandırılan öğeler küçük bir ek listede, silinenler ayrı bir kümede tutulur; sonraki tam taramada budanır.
    static class Izleyici
    {
        public sealed class Ek
        {
            public string Yol, Ad;
            public bool Dizin;
            public byte Sinif, Tur, Derin;
            public DateTime Zaman;
        }

        static readonly List<FileSystemWatcher> izleyiciler = new List<FileSystemWatcher>();
        static readonly Dictionary<string, Ek> eklenen = new Dictionary<string, Ek>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, DateTime> silinen = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        static readonly object kilit = new object();
        public static volatile bool Calisiyor, Tasti;

        public static void Baslat()
        {
            lock (kilit)
            {
                if (Calisiyor) return;
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                        var w = new FileSystemWatcher(d.RootDirectory.FullName)
                        {
                            IncludeSubdirectories = true,
                            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName,
                            InternalBufferSize = 64 * 1024
                        };
                        w.Created += (s, e) => Olustu(e.FullPath);
                        w.Deleted += (s, e) => Silindi(e.FullPath);
                        w.Renamed += (s, e) => { Silindi(e.OldFullPath); Olustu(e.FullPath); };
                        w.Error += (s, e) => { Tasti = true; };
                        w.EnableRaisingEvents = true;
                        izleyiciler.Add(w);
                    }
                    catch (Exception e) { Gunluk.Yaz("izleyici kurulamadı (" + d.Name + "): " + e.Message); }
                }
                Calisiyor = izleyiciler.Count > 0;
            }
        }

        public static void Durdur()
        {
            lock (kilit)
            {
                foreach (FileSystemWatcher w in izleyiciler) { try { w.Dispose(); } catch { } }
                izleyiciler.Clear();
                eklenen.Clear();
                silinen.Clear();
                Calisiyor = false;
            }
        }

        // Tam tarama 'bas' anında başladıysa ondan önceki değişiklikler artık taramanın içinde.
        public static void Buda(DateTime bas)
        {
            lock (kilit)
            {
                var eskiEk = new List<string>();
                foreach (KeyValuePair<string, Ek> kv in eklenen) if (kv.Value.Zaman < bas) eskiEk.Add(kv.Key);
                foreach (string k in eskiEk) eklenen.Remove(k);
                var eskiSil = new List<string>();
                foreach (KeyValuePair<string, DateTime> kv in silinen) if (kv.Value < bas) eskiSil.Add(kv.Key);
                foreach (string k in eskiSil) silinen.Remove(k);
            }
        }

        // Üst klasörlerin bölgesi (yalnızca yol metninden; diske dokunmaz).
        static byte UstBolgesi(string yol, out int derin, out string kullanici)
        {
            derin = 0;
            kullanici = Dizin.KullaniciKlasoru(char.ToUpperInvariant(yol[0]));
            string[] p = yol.Substring(3).Split('\\');
            byte s = Bolge.Kok;
            for (int i = 0; i < p.Length - 1; i++)
            {
                s = Kurallar.Kural(s, p[i], false, true, kullanici);
                derin++;
                if (s == Bolge.Disla) break;
            }
            return s;
        }

        static void Olustu(string yol)
        {
            try
            {
                if (yol.Length < 4) return;
                int derin;
                string kullanici;
                byte ust = UstBolgesi(yol, out derin, out kullanici);
                if (ust == Bolge.Disla) return;
                bool dizin = Directory.Exists(yol);
                if (!dizin && !File.Exists(yol)) return;
                FileAttributes a = File.GetAttributes(yol);
                bool gs = (a & (FileAttributes.Hidden | FileAttributes.System)) == (FileAttributes.Hidden | FileAttributes.System);
                string ad = Path.GetFileName(yol);
                byte s = Kurallar.Kural(ust, ad, gs, dizin, kullanici);
                if (s == Bolge.Disla) return;
                var e = new Ek
                {
                    Yol = yol, Ad = ad, Dizin = dizin, Sinif = s, Tur = dizin ? Turler.Klasor : Turler.Bul(ad),
                    Derin = (byte)Math.Min(255, derin + 1), Zaman = DateTime.UtcNow
                };
                lock (kilit)
                {
                    eklenen[yol] = e;
                    silinen.Remove(yol);
                    if (eklenen.Count > 50000) { eklenen.Clear(); Tasti = true; }
                }
            }
            catch { }
        }

        static void Silindi(string yol)
        {
            if (yol.Length < 4) return;
            int derin;
            string kullanici;
            if (UstBolgesi(yol, out derin, out kullanici) == Bolge.Disla) return;
            lock (kilit)
            {
                eklenen.Remove(yol);
                silinen[yol] = DateTime.UtcNow;
                if (silinen.Count > 50000) { silinen.Clear(); Tasti = true; }
            }
        }

        static bool SilinmisMi(string yol, Dictionary<string, DateTime> sil)
        {
            string y = yol;
            while (y.Length > 3)
            {
                if (sil.ContainsKey(y)) return true;
                int i = y.LastIndexOf('\\');
                if (i < 3) break;
                y = y.Substring(0, i);
            }
            return false;
        }

        // Arama sonuçlarına izleyicinin bildiklerini işler.
        public static void Uygula(Sorgu q, List<Sonuc> l)
        {
            if (!Calisiyor) return;
            List<Ek> ekler;
            Dictionary<string, DateTime> sil = null;
            lock (kilit)
            {
                ekler = new List<Ek>(eklenen.Values);
                if (silinen.Count > 0) sil = new Dictionary<string, DateTime>(silinen, StringComparer.OrdinalIgnoreCase);
            }
            if (sil != null) l.RemoveAll(s => s.Yol != null && s.Tur != Turler.Konum && SilinmisMi(s.Yol, sil));
            var mevcut = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Sonuc s in l) if (s.Yol != null) mevcut.Add(s.Yol);
            foreach (Ek e in ekler)
            {
                if (mevcut.Contains(e.Yol)) continue;
                float p = Arama.YaziEslesme(e.Ad, q);
                if (p < 0) continue;
                l.Add(new Sonuc
                {
                    Tur = e.Tur == Turler.Cop ? Turler.Diger : e.Tur, Ad = e.Ad, Yol = e.Yol, Dizin = e.Dizin,
                    Puan = p + Arama.KonumPuani(e.Sinif, e.Tur, e.Derin) + 14, Anahtar = "f:" + e.Yol.ToLowerInvariant()
                });
            }
        }
    }

    sealed class Uygulama
    {
        public string Ad, Kimlik;
        public bool Ikincil;
    }

    // Başlat menüsündeki uygulamalar (shell:AppsFolder: masaüstü ve mağaza uygulamaları birlikte).
    static class Uygulamalar
    {
        public static volatile Uygulama[] Liste = new Uygulama[0];
        public static volatile bool Yuklendi;
        static DateTime son = DateTime.MinValue;
        static int calisiyor;

        public static void Yenile(bool zorla)
        {
            if (!zorla && (DateTime.UtcNow - son).TotalMinutes < 5) return;
            if (Interlocked.Exchange(ref calisiyor, 1) == 1) return;
            son = DateTime.UtcNow;
            var t = new Thread(() =>
            {
                try { Liste = Listele(); Yuklendi = true; }
                catch (Exception e) { Gunluk.Yaz("uygulama listesi alınamadı: " + e.Message); }
                finally { calisiyor = 0; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Name = "uygulamalar";
            t.Start();
        }

        static Uygulama[] Listele()
        {
            Type tip = Type.GetTypeFromProgID("Shell.Application");
            object kabuk = Activator.CreateInstance(tip);
            try
            {
                dynamic k = kabuk;
                dynamic klasor = k.NameSpace("shell:::{4234d49b-0245-4df3-b780-3893943456e1}");
                var l = new List<Uygulama>();
                var gorulen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (dynamic oge in klasor.Items())
                {
                    string ad = oge.Name;
                    string yol = oge.Path;
                    if (string.IsNullOrEmpty(ad) || string.IsNullOrEmpty(yol)) continue;
                    if (!gorulen.Add(ad + "|" + yol)) continue;
                    l.Add(new Uygulama { Ad = ad, Kimlik = yol, Ikincil = Ikincil(ad, yol) });
                }
                return l.ToArray();
            }
            finally { Marshal.ReleaseComObject(kabuk); }
        }

        static readonly string[] ikincilSozcukler = { "uninstall", "kaldır", "kaldir", "readme", "website", "web site", "help", "yardım",
            "documentation", "release notes", "license", "lisans", "manual", "kılavuz", "changelog", "what's new" };
        static readonly string[] ikincilUzantilar = { ".url", ".chm", ".txt", ".htm", ".html", ".pdf", ".rtf", ".hlp", ".ini", ".log" };

        static bool Ikincil(string ad, string yol)
        {
            string a = ad.ToLowerInvariant(), y = yol.ToLowerInvariant();
            foreach (string s in ikincilSozcukler) if (a.Contains(s)) return true;
            foreach (string s in ikincilUzantilar) if (y.EndsWith(s)) return true;
            return false;
        }
    }

    sealed class Ayar
    {
        public string Ad, Uri;
        public string[] Sozcukler;
    }

    // Winlight'ın kendi komutları (macOS Spotlight'taki eylemler gibi): "koyu" yazıp Enter → koyu görünüm.
    static class Komutlar
    {
        const string Onek = "winlight:tema=";

        public static readonly Ayar[] Liste =
        {
            new Ayar { Ad = "Koyu Görünüm", Uri = Onek + "koyu",
                Sozcukler = new[] { "Koyu Görünüm", "koyu mod", "koyu tema", "karanlık mod", "siyah mod", "gece modu", "dark mode", "tema", "görünüm", "winlight" } },
            new Ayar { Ad = "Açık Görünüm", Uri = Onek + "acik",
                Sozcukler = new[] { "Açık Görünüm", "açık mod", "açık tema", "beyaz mod", "aydınlık mod", "light mode", "tema", "görünüm", "winlight" } },
            new Ayar { Ad = "Otomatik Görünüm", Uri = Onek + "otomatik",
                Sozcukler = new[] { "Otomatik Görünüm", "otomatik tema", "otomatik mod", "auto mode", "windows teması", "tema", "görünüm", "winlight" } },
        };

        public static bool Mi(string kimlik) { return kimlik != null && kimlik.StartsWith(Onek, StringComparison.Ordinal); }

        public static string Tema(string kimlik) { return Mi(kimlik) ? kimlik.Substring(Onek.Length) : null; }
    }

    // Windows ayar sayfaları (Spotlight'taki Sistem Ayarları gibi).
    static class Ayarlar
    {
        public static readonly Ayar[] Liste = Olustur();

        static Ayar[] Olustur()
        {
            var l = new List<Ayar>();
            E(l, "Ekran", "ms-settings:display", "display", "çözünürlük", "parlaklık", "monitör", "gece ışığı");
            E(l, "Ses", "ms-settings:sound", "sound", "hoparlör", "mikrofon", "audio");
            E(l, "Bluetooth ve cihazlar", "ms-settings:bluetooth", "bluetooth", "kulaklık", "cihaz");
            E(l, "Wi-Fi", "ms-settings:network-wifi", "wifi", "kablosuz", "internet");
            E(l, "Ağ ve İnternet", "ms-settings:network", "network", "ethernet", "vpn", "proxy");
            E(l, "Windows Update", "ms-settings:windowsupdate", "güncelleme", "update");
            E(l, "Uygulamalar ve özellikler", "ms-settings:appsfeatures", "programlar", "kaldır", "uninstall", "apps");
            E(l, "Varsayılan uygulamalar", "ms-settings:defaultapps", "default apps", "tarayıcı");
            E(l, "Başlangıç uygulamaları", "ms-settings:startupapps", "startup", "açılış");
            E(l, "Arka plan", "ms-settings:personalization-background", "duvar kağıdı", "wallpaper", "kişiselleştirme");
            E(l, "Renkler", "ms-settings:colors", "koyu mod", "dark mode", "tema", "vurgu rengi");
            E(l, "Görev çubuğu", "ms-settings:taskbar", "taskbar");
            E(l, "Bildirimler", "ms-settings:notifications", "notifications");
            E(l, "Odak yardımı", "ms-settings:quiethours", "rahatsız etmeyin", "focus");
            E(l, "Güç ve uyku", "ms-settings:powersleep", "power", "uyku", "pil", "battery", "enerji");
            E(l, "Depolama", "ms-settings:storagesense", "storage", "disk", "temizleme");
            E(l, "Fare", "ms-settings:mousetouchpad", "mouse", "imleç", "dokunmatik yüzey");
            E(l, "Klavye ve yazma", "ms-settings:typing", "keyboard", "klavye");
            E(l, "Dil ve bölge", "ms-settings:regionlanguage", "language", "bölge", "region");
            E(l, "Tarih ve saat", "ms-settings:dateandtime", "saat", "tarih", "time");
            E(l, "Hesap bilgileri", "ms-settings:yourinfo", "hesap", "account");
            E(l, "Oturum açma seçenekleri", "ms-settings:signinoptions", "parola", "şifre", "pin", "password");
            E(l, "Gizlilik", "ms-settings:privacy", "privacy", "izinler", "kamera", "konum");
            E(l, "Yazıcılar ve tarayıcılar", "ms-settings:printers", "printer", "yazıcı");
            E(l, "Hakkında", "ms-settings:about", "about", "bilgisayar adı", "sistem bilgisi");
            E(l, "Erişilebilirlik", "ms-settings:easeofaccess", "erişim kolaylığı", "accessibility", "büyüteç");
            E(l, "Oyun modu", "ms-settings:gaming-gamemode", "game mode", "oyun");
            E(l, "Pano", "ms-settings:clipboard", "clipboard", "kopyala");
            E(l, "Yansıtma", "ms-settings:project", "projeksiyon", "ikinci ekran");
            E(l, "Kurtarma", "ms-settings:recovery", "recovery", "sıfırla", "reset");
            return l.ToArray();
        }

        static void E(List<Ayar> l, string ad, string uri, params string[] sozcukler)
        {
            var s = new List<string> { ad };
            s.AddRange(sozcukler);
            l.Add(new Ayar { Ad = ad, Uri = uri, Sozcukler = s.ToArray() });
        }
    }
}
