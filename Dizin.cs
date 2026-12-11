// Dosya dizini: NTFS ana dosya tablosundan (MFT) gelen kayıtları bellekte tutar.
// Everything ile aynı yöntem: her kayıt = ad + üst klasör numarası; tam yol, üst zincirinden kurulur.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Winlight
{
    // Büyük/küçük harf ve Türkçe karakter farkını yok sayan karşılaştırma tablosu (Ş→s, ı→i, Ü→u…).
    static class Katla
    {
        public static readonly char[] T = Olustur();

        static char[] Olustur()
        {
            var t = new char[65536];
            for (int i = 0; i < 65536; i++)
            {
                char c = (char)i, r;
                if (i < 128) r = (c >= 'A' && c <= 'Z') ? (char)(c + 32) : c;
                else if (i >= 0xD800 && i <= 0xDFFF) r = c;
                else
                {
                    r = char.ToLowerInvariant(c);
                    if (i < 0x3000)
                    {
                        try
                        {
                            string d = c.ToString().Normalize(NormalizationForm.FormD);
                            if (d.Length > 1 && char.IsLetter(d[0])) r = char.ToLowerInvariant(d[0]);
                        }
                        catch { }
                    }
                }
                t[i] = r;
            }
            t[0x0131] = 'i';   // ı
            t[0x0130] = 'i';   // İ
            return t;
        }

        public static string Metin(string s)
        {
            if (s == null) return "";
            var a = new char[s.Length];
            for (int i = 0; i < a.Length; i++) a[i] = T[s[i]];
            return new string(a);
        }
    }

    // Dosya türleri (uzantıya göre) ve sonuç kategorileri.
    static class Turler
    {
        public const byte Diger = 0, Klasor = 1, Belge = 2, Pdf = 3, Tablo = 4, Sunum = 5, Resim = 6, Film = 7, Muzik = 8,
            Gelistirici = 9, Arsiv = 10, Program = 11, Cop = 12;
        public const byte Uygulama = 20, Ayar = 21, Hesap = 22, Web = 23, Konum = 24, Bilgi = 25;   // Bilgi: yapay zekâ durum satırı

        static readonly Dictionary<ulong, byte> uzantilar = new Dictionary<ulong, byte>();

        static Turler()
        {
            Ekle(Belge, "doc docx odt rtf txt md pages tex wps");
            Ekle(Pdf, "pdf");
            Ekle(Tablo, "xls xlsx xlsm csv ods numbers tsv");
            Ekle(Sunum, "ppt pptx pps ppsx odp key");
            Ekle(Resim, "jpg jpeg jfif png gif bmp webp heic heif avif tif tiff svg ico raw cr2 nef arw dng psd ai xcf");
            Ekle(Film, "mp4 mkv avi mov wmv webm m4v flv mpg mpeg 3gp vob");
            Ekle(Muzik, "mp3 wav flac m4a aac ogg wma opus aiff mid midi");
            Ekle(Gelistirici, "cs js mjs cjs ts tsx jsx py java cpp cc cxx c h hpp html htm css scss sass less json xml php go rs sql " +
                "sh ps1 psm1 bat cmd yml yaml vue kt kts swift dart rb lua csproj sln vcxproj gradle toml ini cfg conf config env ipynb " +
                "r pl asm vb fs svelte astro");
            Ekle(Arsiv, "zip rar 7z tar gz tgz bz2 xz iso zst");
            Ekle(Program, "exe msi lnk url msix appx");
            Ekle(Cop, "dll sys mui cat manifest pf etl tmp log dat bin db db-wal db-shm idx pak cache lock map pdb obj o lib a so " +
                "pyc pyo class dmp evtx blf mum nls tlb ocx ax drv efi inf pnf res winmd ilk exp ldb sqlite sqlite3 chk old " +
                "jsonlz4 odl aodl mdmp nupkg cab msp meta");
        }

        static void Ekle(byte tur, string liste)
        {
            foreach (string u in liste.Split(' '))
            {
                if (u.Length == 0 || u.Length > 8) continue;
                ulong k = 0;
                for (int i = 0; i < u.Length; i++) k |= (ulong)(byte)u[i] << (8 * i);
                uzantilar[k] = tur;
            }
        }

        public static unsafe byte Bul(char* ad, int n)
        {
            int nokta = -1;
            for (int i = n - 1; i > 0 && i >= n - 9; i--) if (ad[i] == '.') { nokta = i; break; }
            if (nokta <= 0 || nokta == n - 1) return Diger;
            int m = n - nokta - 1;
            if (m > 8) return Diger;
            ulong k = 0;
            for (int i = 0; i < m; i++)
            {
                char c = ad[nokta + 1 + i];
                if (c >= 'A' && c <= 'Z') c = (char)(c + 32);
                else if (c > 127) return Diger;
                k |= (ulong)c << (8 * i);
            }
            byte t;
            return uzantilar.TryGetValue(k, out t) ? t : Diger;
        }

        public static unsafe byte Bul(string ad)
        {
            fixed (char* p = ad) return Bul(p, ad.Length);
        }

        public static string Baslik(byte t)
        {
            switch (t)
            {
                case Uygulama: return "Uygulamalar";
                case Ayar: return "Sistem Ayarları";
                case Klasor: return "Klasörler";
                case Belge: return "Belgeler";
                case Pdf: return "PDF Belgeleri";
                case Tablo: return "Tablolar";
                case Sunum: return "Sunumlar";
                case Resim: return "Resimler";
                case Film: return "Filmler";
                case Muzik: return "Müzik";
                case Gelistirici: return "Geliştirici";
                case Arsiv: return "Arşivler";
                case Program: return "Programlar";
                case Hesap: return "Hesap Makinesi";
                case Web: return "Web";
                case Konum: return "Konum";
                default: return "Diğer";
            }
        }

        public static string Tekil(byte t)
        {
            switch (t)
            {
                case Uygulama: return "Uygulama";
                case Ayar: return "Sistem Ayarları";
                case Klasor: return "Klasör";
                case Belge: return "Belge";
                case Pdf: return "PDF Belgesi";
                case Tablo: return "Tablo";
                case Sunum: return "Sunum";
                case Resim: return "Resim";
                case Film: return "Film";
                case Muzik: return "Müzik";
                case Gelistirici: return "Kod";
                case Arsiv: return "Arşiv";
                case Program: return "Program";
                case Hesap: return "Hesap Makinesi";
                case Web: return "Web";
                case Konum: return "Konum";
                default: return "Dosya";
            }
        }
    }

    // Kayıtların bulunduğu bölge: aramada öne çıkarma / geri itme ve gereksiz klasörleri dışlama.
    static class Bolge
    {
        public const byte Bilinmiyor = 0, Normal = 1, Disla = 2, Kok = 3, Windows = 4, Programlar = 5, ProgramVerisi = 6,
            Kullanicilar = 7, BaskaKullanici = 8, Ev = 9, Kisisel = 10, AppData = 11;
    }

    static class Kurallar
    {
        // Her yerde dışlanır (önbellek, paket ve sürüm denetimi klasörleri; Başlat menüsü uygulama listesinden gelir)
        static readonly HashSet<string> herYerde = Kume("node_modules", ".git", "__pycache__", ".svn", ".hg", "$Recycle.Bin",
            "System Volume Information", "Start Menu", "bower_components", ".vs", ".idea", ".gradle", ".pytest_cache", ".mypy_cache",
            ".tox", "site-packages", ".next", ".nuxt", ".angular", ".parcel-cache", ".turbo", ".dart_tool", ".pub-cache",
            "DerivedData", ".terraform", ".cache", "PackageCache", "intermediates", "_internal", "ShaderCache",
            "dist-packages", ".venv", "CachedData", "CachedExtensionVSIXs", "CachedProfilesData");
        static readonly HashSet<string> kokte = Kume("Recovery", "Config.Msi", "MSOCache", "PerfLogs", "Windows.old", "OneDriveTemp");
        static readonly HashSet<string> windowsta = Kume("WinSxS", "Installer", "servicing", "SoftwareDistribution", "assembly", "Temp",
            "Prefetch", "Logs", "Panther", "Minidump", "LiveKernelReports", "SystemTemp", "CbsTemp", "WaaS", "ServiceProfiles",
            "ServiceState", "InfusedApps", "DriverStore", "catroot", "catroot2", "LogFiles", "winevt", "INF", "CSC", "WinMetadata",
            "Containers", "ELAMBKUP");
        static readonly HashSet<string> programVerisinde = Kume("Package Cache", "WER", "USOShared", "USOPrivate", "SoftwareDistribution",
            "Packages", "Windows Defender", "Windows Defender Advanced Threat Protection", "Temp", "Logs", "Cache");
        static readonly HashSet<string> appDatada = Kume("Cache", "Caches", "Code Cache", "GPUCache", "Service Worker", "CacheStorage",
            "IndexedDB", "blob_storage", "Crashpad", "CrashDumps", "INetCache", "INetCookies", "WebCache", "Recent", "Temp", "Packages",
            "D3DSCache", "ShaderCache", "GrShaderCache", "DawnCache", "DawnWebGPUCache", "GraphiteDawnCache", "Local Storage",
            "Session Storage", "databases", "TokenBroker", "Explorer", "WER", "History", "SquirrelTemp", "npm-cache", "pip", "logs",
            "Temporary Internet Files", "ConnectedDevicesPlatform", "PeerDistRepub", "EBWebView", "User Data", "CEF", "webcache",
            "workspaceStorage", "Partitions", "WebStorage", "Shared Dictionary", "Network", "VideoDecodeStats");
        static readonly HashSet<string> kisisel = Kume("Desktop", "Documents", "Downloads", "Pictures", "Videos", "Music", "OneDrive");

        static HashSet<string> Kume(params string[] s) { return new HashSet<string>(s, StringComparer.OrdinalIgnoreCase); }
        static bool Esit(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        // Bir kaydın bölgesi: üst klasörün bölgesi + kendi adı.
        public static byte Kural(byte ust, string ad, bool gizliSistem, bool dizin, string kullanici)
        {
            if (ust == Bolge.Disla || gizliSistem) return Bolge.Disla;
            if (!dizin)
            {
                if (ust == Bolge.Kok || ust == Bolge.Bilinmiyor) return Bolge.Normal;
                if (ust == Bolge.Kullanicilar) return Bolge.BaskaKullanici;
                return ust;
            }
            if (herYerde.Contains(ad)) return Bolge.Disla;
            switch (ust)
            {
                case Bolge.Kok:
                    if (ad.Length > 0 && ad[0] == '$') return Bolge.Disla;
                    if (kokte.Contains(ad)) return Bolge.Disla;
                    if (Esit(ad, "Windows")) return Bolge.Windows;
                    if (Esit(ad, "Program Files") || Esit(ad, "Program Files (x86)")) return Bolge.Programlar;
                    if (Esit(ad, "ProgramData")) return Bolge.ProgramVerisi;
                    if (Esit(ad, "Users")) return Bolge.Kullanicilar;
                    return Bolge.Normal;
                case Bolge.Kullanicilar:
                    return kullanici != null && Esit(ad, kullanici) ? Bolge.Ev : Bolge.BaskaKullanici;
                case Bolge.Ev:
                    if (ad.Length > 0 && ad[0] == '.') return Bolge.Disla;     // .vscode, .nuget, .npm… araç klasörleri
                    if (Esit(ad, "AppData")) return Bolge.AppData;
                    return kisisel.Contains(ad) ? Bolge.Kisisel : Bolge.Ev;
                case Bolge.AppData:
                    return appDatada.Contains(ad) ? Bolge.Disla : Bolge.AppData;
                case Bolge.Windows:
                    return windowsta.Contains(ad) ? Bolge.Disla : Bolge.Windows;
                case Bolge.ProgramVerisi:
                    return programVerisinde.Contains(ad) ? Bolge.Disla : Bolge.ProgramVerisi;
                case Bolge.Programlar:
                    return Esit(ad, "WindowsApps") || Esit(ad, "ModifiableWindowsApps") ? Bolge.Disla : Bolge.Programlar;
                case Bolge.Bilinmiyor:
                    return Bolge.Normal;
                default:
                    return ust;
            }
        }
    }

    // Bir birimin (C: gibi) dizini. Diziler paralel: aynı sıradaki elemanlar aynı kaydındır.
    sealed class Birim
    {
        public const uint KokKayit = 5;
        public const byte BDizin = 1, BSilindi = 2, BGizliSistem = 4;

        public readonly char Harf;
        public readonly string Kullanici;
        public ulong GunlukKimligi;
        public long IlkUsn, SonrakiUsn;
        public bool HizmettenGeldi;
        public int Sayi, Silinen, HamSayi;
        public uint[] Kayit, Ust;
        public int[] AdBas;
        public ushort[] AdUz;
        public byte[] Bayrak, Sinif, Tur, Derin;
        public long[] Usn;
        public char[] Havuz;
        public int HavuzUz;
        public bool SinifKirli, YenidenTara;
        public DateTime KirlenmeZamani;
        int[] sira = new int[4096];            // kayıt numarası -> sıra + 1
        ulong[] dislanan = new ulong[1024];    // dışlanan klasörlerin kayıt numaraları
        readonly Stack<int> yigin = new Stack<int>();

        public Birim(char harf, string kullanici, int kapasite, int havuzKapasite = -1)
        {
            Harf = harf;
            Kullanici = kullanici;
            Kayit = new uint[kapasite]; Ust = new uint[kapasite]; AdBas = new int[kapasite]; AdUz = new ushort[kapasite];
            Bayrak = new byte[kapasite]; Sinif = new byte[kapasite]; Tur = new byte[kapasite]; Derin = new byte[kapasite]; Usn = new long[kapasite];
            Havuz = new char[havuzKapasite >= 0 ? havuzKapasite : Math.Max(4096, kapasite * 16)];
        }

        // ---- Diske kaydetme (Everything gibi): açılışta dizin buradan yüklenir, yalnızca aradaki değişiklikler günlükten okunur ----

        const int Imza = 0x44415053;   // "SPAD"
        public const int DosyaSurumu = 1;   // biçim, dışlama kuralları (Kurallar) ya da uzantı listeleri (Turler) değişince artır: eski dosyalar yok sayılır

        public void Kaydet(Stream s)
        {
            var w = new BinaryWriter(s, Encoding.UTF8);
            w.Write(Imza); w.Write(DosyaSurumu);
            w.Write(Harf); w.Write(Kullanici ?? "");
            w.Write(GunlukKimligi); w.Write(IlkUsn); w.Write(SonrakiUsn); w.Write(HizmettenGeldi);
            w.Write(Sayi); w.Write(HamSayi); w.Write(Silinen); w.Write(HavuzUz); w.Write(dislanan.Length);
            byte[] t = new byte[1 << 20];
            DiziYaz(w, Kayit, Sayi * 4, t); DiziYaz(w, Ust, Sayi * 4, t); DiziYaz(w, AdBas, Sayi * 4, t); DiziYaz(w, AdUz, Sayi * 2, t);
            DiziYaz(w, Bayrak, Sayi, t); DiziYaz(w, Sinif, Sayi, t); DiziYaz(w, Tur, Sayi, t); DiziYaz(w, Derin, Sayi, t);
            DiziYaz(w, Usn, (long)Sayi * 8, t); DiziYaz(w, Havuz, (long)HavuzUz * 2, t); DiziYaz(w, dislanan, (long)dislanan.Length * 8, t);
            w.Write(Imza);
            w.Flush();
        }

        public static Birim Yukle(Stream s, char harf, string kullanici)
        {
            var r = new BinaryReader(s, Encoding.UTF8);
            if (r.ReadInt32() != Imza || r.ReadInt32() != DosyaSurumu) return null;
            if (r.ReadChar() != harf || r.ReadString() != (kullanici ?? "")) return null;
            ulong kimlik = r.ReadUInt64();
            long ilk = r.ReadInt64(), sonraki = r.ReadInt64();
            bool hizmetten = r.ReadBoolean();
            int sayi = r.ReadInt32(), ham = r.ReadInt32(), silinen = r.ReadInt32(), havuzUz = r.ReadInt32(), dl = r.ReadInt32();
            if (sayi < 0 || sayi > 60000000 || havuzUz < 0 || havuzUz > 0x7F000000 || dl < 0 || dl > 1 << 26) return null;
            var b = new Birim(harf, kullanici, sayi + 65536, havuzUz + (1 << 20));
            byte[] t = new byte[1 << 20];
            if (!DiziOku(r, b.Kayit, sayi * 4, t) || !DiziOku(r, b.Ust, sayi * 4, t) || !DiziOku(r, b.AdBas, sayi * 4, t) || !DiziOku(r, b.AdUz, sayi * 2, t)
                || !DiziOku(r, b.Bayrak, sayi, t) || !DiziOku(r, b.Sinif, sayi, t) || !DiziOku(r, b.Tur, sayi, t) || !DiziOku(r, b.Derin, sayi, t)
                || !DiziOku(r, b.Usn, (long)sayi * 8, t) || !DiziOku(r, b.Havuz, (long)havuzUz * 2, t)) return null;
            b.dislanan = new ulong[Math.Max(dl, 1)];
            if (!DiziOku(r, b.dislanan, (long)dl * 8, t) || r.ReadInt32() != Imza) return null;
            b.GunlukKimligi = kimlik; b.IlkUsn = ilk; b.SonrakiUsn = sonraki; b.HizmettenGeldi = hizmetten;
            b.Sayi = sayi; b.HamSayi = ham; b.Silinen = silinen; b.HavuzUz = havuzUz;
            uint enBuyuk = 0;
            for (int i = 0; i < sayi; i++)
            {
                if (b.AdBas[i] < 0 || b.AdBas[i] + b.AdUz[i] > havuzUz) return null;   // bozuk dosya
                if (b.Kayit[i] > enBuyuk) enBuyuk = b.Kayit[i];
            }
            if (enBuyuk >= 0x7FFFF000) return null;
            b.sira = new int[enBuyuk + 4096];
            for (int i = 0; i < sayi; i++) b.sira[b.Kayit[i]] = i + 1;   // aynı kaydın en yeni girdisi kazanır (eklenme sırası korunur)
            return b;
        }

        static void DiziYaz(BinaryWriter w, Array a, long bayt, byte[] t)
        {
            for (long o = 0; o < bayt; o += t.Length)
            {
                int n = (int)Math.Min(t.Length, bayt - o);
                Buffer.BlockCopy(a, (int)o, t, 0, n);
                w.Write(t, 0, n);
            }
        }

        static bool DiziOku(BinaryReader r, Array a, long bayt, byte[] t)
        {
            for (long o = 0; o < bayt; o += t.Length)
            {
                int n = (int)Math.Min(t.Length, bayt - o), alinan = 0;
                while (alinan < n)
                {
                    int k = r.Read(t, alinan, n - alinan);
                    if (k <= 0) return false;
                    alinan += k;
                }
                Buffer.BlockCopy(t, 0, a, (int)o, n);
            }
            return true;
        }

        public int Bul(uint kayit) { return kayit < (uint)sira.Length ? sira[kayit] - 1 : -1; }

        void SiraAyarla(uint kayit, int idx)
        {
            if (kayit >= (uint)sira.Length)
            {
                long yeni = Math.Max((long)kayit + 1, (long)sira.Length * 2);
                Array.Resize(ref sira, (int)Math.Min(yeni, 0x7FFFFFC0));
            }
            sira[kayit] = idx + 1;
        }

        public bool Dislandi(uint kayit)
        {
            uint k = kayit >> 6;
            return k < (uint)dislanan.Length && (dislanan[k] & (1UL << (int)(kayit & 63))) != 0;
        }

        void DislaAyarla(uint kayit, bool deger)
        {
            uint k = kayit >> 6;
            if (k >= (uint)dislanan.Length)
            {
                if (!deger) return;
                Array.Resize(ref dislanan, (int)Math.Max(k + 1, (uint)dislanan.Length * 2));
            }
            if (deger) dislanan[k] |= 1UL << (int)(kayit & 63);
            else dislanan[k] &= ~(1UL << (int)(kayit & 63));
        }

        void Buyut(int gerekli)
        {
            if (gerekli <= Kayit.Length) return;
            int yeni = Math.Max(gerekli, Kayit.Length * 2);
            Array.Resize(ref Kayit, yeni); Array.Resize(ref Ust, yeni); Array.Resize(ref AdBas, yeni); Array.Resize(ref AdUz, yeni);
            Array.Resize(ref Bayrak, yeni); Array.Resize(ref Sinif, yeni); Array.Resize(ref Tur, yeni); Array.Resize(ref Derin, yeni); Array.Resize(ref Usn, yeni);
        }

        void HavuzBuyut(int gerekli)
        {
            if (gerekli <= Havuz.Length) return;
            long yeni = Math.Max(gerekli, (long)Havuz.Length * 3 / 2);
            Array.Resize(ref Havuz, (int)Math.Min(yeni, 0x7FFFFFC0));
        }

        public unsafe int Ekle(uint kayit, uint ust, char* ad, int n, uint attr, long usn)
        {
            if (n > 0xFFFF) n = 0xFFFF;
            Buyut(Sayi + 1);
            HavuzBuyut(HavuzUz + n);
            int i = Sayi++;
            Kayit[i] = kayit;
            Ust[i] = ust;
            AdBas[i] = HavuzUz;
            AdUz[i] = (ushort)n;
            if (n > 0) Marshal.Copy((IntPtr)ad, Havuz, HavuzUz, n);
            HavuzUz += n;
            bool dizin = (attr & 0x10) != 0;
            byte b = dizin ? BDizin : (byte)0;
            if ((attr & 6) == 6) b |= BGizliSistem;
            Bayrak[i] = b;
            Sinif[i] = 0;
            Derin[i] = 0;
            Tur[i] = dizin ? Turler.Klasor : Turler.Bul(ad, n);
            Usn[i] = usn;
            SiraAyarla(kayit, i);
            return i;
        }

        public string Ad(int i) { return new string(Havuz, AdBas[i], AdUz[i]); }

        // Bölgeyi üst zincirden hesaplar (sonucu saklar). Yalnızca yazma kilidi altında / yayımlanmadan önce.
        public byte SinifAl(int idx)
        {
            if (Sinif[idx] != 0) return Sinif[idx];
            yigin.Clear();
            int cur = idx, derinlik = 0;
            byte ustSinif;
            while (true)
            {
                yigin.Push(cur);
                uint p = Ust[cur];
                if (p == KokKayit) { ustSinif = Bolge.Kok; break; }
                if (p < 16 || Dislandi(p)) { ustSinif = Bolge.Disla; break; }
                int pi = Bul(p);
                if (pi < 0 || pi == cur) { ustSinif = Bolge.Normal; break; }
                if ((Bayrak[pi] & BSilindi) != 0) { ustSinif = Bolge.Disla; break; }
                if (Sinif[pi] != 0) { ustSinif = Sinif[pi]; derinlik = Derin[pi]; break; }
                if (yigin.Count > 1000) { ustSinif = Bolge.Disla; break; }   // bozuk zincir / döngü
                cur = pi;
            }
            while (yigin.Count > 0)
            {
                int i = yigin.Pop();
                bool dizin = (Bayrak[i] & BDizin) != 0, gs = (Bayrak[i] & BGizliSistem) != 0;
                byte k;
                if (ustSinif == Bolge.Disla) k = Bolge.Disla;
                else if (!dizin && ustSinif != Bolge.Kok && ustSinif != Bolge.Kullanicilar) k = gs ? Bolge.Disla : ustSinif;
                else k = Kurallar.Kural(ustSinif, Ad(i), gs, dizin, Kullanici);
                Sinif[i] = k;
                if (derinlik < 255) derinlik++;
                Derin[i] = (byte)derinlik;
                ustSinif = k;
            }
            return Sinif[idx];
        }

        public void SiniflariHesapla()
        {
            Array.Clear(Sinif, 0, Sayi);
            for (int i = 0; i < Sayi; i++) if (Sinif[i] == 0) SinifAl(i);
            SinifKirli = false;
        }

        // Silinen ve dışlanan kayıtları atar; dışlanan klasörlerin numaralarını hatırlar (değişiklikler için).
        public void Sikistir()
        {
            int yeniSayi = 0;
            long havuzGerek = 0;
            for (int i = 0; i < Sayi; i++)
            {
                if ((Bayrak[i] & BSilindi) != 0) continue;
                if (Sinif[i] == Bolge.Disla)
                {
                    if ((Bayrak[i] & BDizin) != 0) DislaAyarla(Kayit[i], true);
                    continue;
                }
                yeniSayi++;
                havuzGerek += AdUz[i];
            }
            int kap = yeniSayi + 65536;
            var kayit = new uint[kap]; var ust = new uint[kap]; var adBas = new int[kap]; var adUz = new ushort[kap];
            var bayrak = new byte[kap]; var sinif = new byte[kap]; var tur = new byte[kap]; var derin = new byte[kap]; var usn = new long[kap];
            var havuz = new char[havuzGerek + (1 << 20)];
            Array.Clear(sira, 0, sira.Length);
            int j = 0, h = 0;
            for (int i = 0; i < Sayi; i++)
            {
                if ((Bayrak[i] & BSilindi) != 0 || Sinif[i] == Bolge.Disla) continue;
                kayit[j] = Kayit[i]; ust[j] = Ust[i]; adUz[j] = AdUz[i]; bayrak[j] = Bayrak[i]; sinif[j] = Sinif[i]; tur[j] = Tur[i]; derin[j] = Derin[i]; usn[j] = Usn[i];
                Array.Copy(Havuz, AdBas[i], havuz, h, AdUz[i]);
                adBas[j] = h;
                h += AdUz[i];
                sira[Kayit[i]] = j + 1;
                j++;
            }
            Kayit = kayit; Ust = ust; AdBas = adBas; AdUz = adUz; Bayrak = bayrak; Sinif = sinif; Tur = tur; Derin = derin; Usn = usn;
            Havuz = havuz; HavuzUz = h; Sayi = j; Silinen = 0;
        }

        public string Yol(int idx)
        {
            var parca = new int[96];
            int say = 0, cur = idx;
            while (true)
            {
                if (say == parca.Length) return null;
                parca[say++] = cur;
                uint p = Ust[cur];
                if (p == KokKayit) break;
                int pi = Bul(p);
                if (pi < 0 || pi == cur) return null;
                cur = pi;
            }
            var sb = new StringBuilder(160);
            sb.Append(Harf).Append(":\\");
            for (int i = say - 1; i >= 0; i--)
            {
                int k = parca[i];
                sb.Append(Havuz, AdBas[k], AdUz[k]);
                if (i > 0) sb.Append('\\');
            }
            return sb.ToString();
        }

        // ---- Hizmetten gelen ham veriyi işleme ----

        // FSCTL_ENUM_USN_DATA çıktısı: ilk 8 bayt sonraki başlangıç, ardından USN_RECORD_V2 kayıtları.
        public unsafe void TaramaParcasiEkle(byte[] buf, int uz)
        {
            fixed (byte* b = buf)
            {
                int o = 8;
                while (o + 60 <= uz)
                {
                    int ku = *(int*)(b + o);
                    if (ku < 60 || o + ku > uz) break;
                    if (*(ushort*)(b + o + 4) == 2)
                    {
                        ulong frn = *(ulong*)(b + o + 8) & 0xFFFFFFFFFFFFUL;
                        if (frn >= 16 && frn < 0x7FFFFFC0UL && Bul((uint)frn) < 0)
                        {
                            uint ust = (uint)(*(ulong*)(b + o + 16) & 0xFFFFFFFFFFFFUL);
                            int adUz = *(ushort*)(b + o + 56) / 2, adOff = *(ushort*)(b + o + 58);
                            if (adOff + adUz * 2 <= ku)
                                Ekle((uint)frn, ust, (char*)(b + o + adOff), adUz, *(uint*)(b + o + 52), *(long*)(b + o + 24));
                        }
                    }
                    o += ku;
                }
            }
            HamSayi = Sayi;
        }

        // FSCTL_READ_USN_JOURNAL çıktısı: ilk 8 bayt sonraki USN, ardından değişiklik kayıtları. Yazma kilidi altında.
        public unsafe void GunlukParcasiUygula(byte[] buf, int uz)
        {
            if (uz < 8) return;
            fixed (byte* b = buf)
            {
                SonrakiUsn = *(long*)b;
                int o = 8;
                while (o + 60 <= uz)
                {
                    int ku = *(int*)(b + o);
                    if (ku < 60 || o + ku > uz) break;
                    if (*(ushort*)(b + o + 4) == 2)
                    {
                        ulong frn = *(ulong*)(b + o + 8) & 0xFFFFFFFFFFFFUL;
                        int adUz = *(ushort*)(b + o + 56) / 2, adOff = *(ushort*)(b + o + 58);
                        if (frn >= 16 && frn < 0x7FFFFFC0UL && adOff + adUz * 2 <= ku)
                            Uygula((uint)frn, (uint)(*(ulong*)(b + o + 16) & 0xFFFFFFFFFFFFUL), (char*)(b + o + adOff), adUz,
                                *(uint*)(b + o + 52), *(long*)(b + o + 24), *(uint*)(b + o + 40));
                    }
                    o += ku;
                }
            }
        }

        void Sil(int idx)
        {
            if ((Bayrak[idx] & BSilindi) != 0) return;
            Bayrak[idx] |= BSilindi;
            Silinen++;
        }

        void Kirlet()
        {
            if (!SinifKirli) KirlenmeZamani = DateTime.UtcNow;
            SinifKirli = true;
        }

        unsafe bool AdAyni(int idx, char* ad, int n)
        {
            if (AdUz[idx] != n) return false;
            int bas = AdBas[idx];
            for (int i = 0; i < n; i++) if (Havuz[bas + i] != ad[i]) return false;
            return true;
        }

        unsafe void Uygula(uint kayit, uint ust, char* ad, int n, uint attr, long usn, uint neden)
        {
            int idx = Bul(kayit);
            if ((neden & 0x200) != 0)   // USN_REASON_FILE_DELETE
            {
                if (idx >= 0) Sil(idx);
                DislaAyarla(kayit, false);
                return;
            }
            if ((neden & 0x1000) != 0 && (neden & 0x2000) == 0) return;   // eski ad; yeni ad ayrı kayıtta gelir
            bool dizin = (attr & 0x10) != 0, gs = (attr & 6) == 6;

            byte ustSinif;
            int ustDerin = 0;
            if (ust == KokKayit) ustSinif = Bolge.Kok;
            else if (ust < 16 || Dislandi(ust)) ustSinif = Bolge.Disla;
            else
            {
                int pi = Bul(ust);
                if (pi < 0) ustSinif = Bolge.Normal;
                else if ((Bayrak[pi] & BSilindi) != 0) ustSinif = Bolge.Disla;
                else { ustSinif = SinifAl(pi); ustDerin = Derin[pi]; }
            }
            byte derin = (byte)Math.Min(255, ustDerin + 1);
            byte s;
            if (ustSinif == Bolge.Disla) s = Bolge.Disla;
            else if (!dizin && ustSinif != Bolge.Kok && ustSinif != Bolge.Kullanicilar) s = gs ? Bolge.Disla : ustSinif;
            else s = Kurallar.Kural(ustSinif, new string(ad, 0, n), gs, dizin, Kullanici);

            if (s == Bolge.Disla)
            {
                if (dizin) DislaAyarla(kayit, true);
                if (idx >= 0 && (Bayrak[idx] & BSilindi) == 0)
                {
                    Sil(idx);
                    if (dizin) Kirlet();   // içindekiler de dizinden çıkmalı
                }
                return;
            }
            if (dizin && Dislandi(kayit)) { DislaAyarla(kayit, false); YenidenTara = true; }   // içi hiç dizinlenmedi

            if (idx < 0 || (Bayrak[idx] & BSilindi) != 0)
            {
                int yeni = Ekle(kayit, ust, ad, n, attr, usn);
                Sinif[yeni] = s;
                Derin[yeni] = derin;
                return;
            }
            if (!AdAyni(idx, ad, n))
            {
                HavuzBuyut(HavuzUz + n);
                Marshal.Copy((IntPtr)ad, Havuz, HavuzUz, n);
                AdBas[idx] = HavuzUz;
                AdUz[idx] = (ushort)n;
                HavuzUz += n;
                Tur[idx] = dizin ? Turler.Klasor : Turler.Bul(ad, n);
            }
            Ust[idx] = ust;
            Usn[idx] = usn;
            byte bay = dizin ? BDizin : (byte)0;
            if (gs) bay |= BGizliSistem;
            Bayrak[idx] = bay;
            if (dizin && Sinif[idx] != s) Kirlet();
            Sinif[idx] = s;
            Derin[idx] = derin;
        }
    }
}
