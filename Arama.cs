// Arama: dizindeki bütün adlar her tuşta paralel taranır (Everything gibi), sonuçlar puanlanıp kategorilere ayrılır.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Winlight
{
    sealed class Sonuc
    {
        public byte Tur;
        public string Ad, Yol, Kimlik, Deger, Anahtar;
        public string Yer, Arguman;   // yapay zekâ: adın altında gösterilecek yer ("Ayarlar › …") ve aracın bağımsız değişkeni
        public bool Dizin;
        public float Puan;
    }

    sealed class Sorgu
    {
        public readonly string Ham, KatliTam;
        public readonly char[] Karakter, Tam;
        public readonly int[] Bas, Uz;
        public readonly int Sayi, EnUzun;
        public readonly bool Kisa;

        public Sorgu(string ham)
        {
            Ham = ham ?? "";
            var parcalar = new List<string>();
            foreach (string p in Ham.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)) parcalar.Add(Katla.Metin(p));
            Sayi = parcalar.Count;
            KatliTam = string.Join(" ", parcalar);
            Tam = KatliTam.Length > 0 ? KatliTam.ToCharArray() : new char[1];
            Bas = new int[Math.Max(1, Sayi)];
            Uz = new int[Math.Max(1, Sayi)];
            var sb = new StringBuilder();
            for (int i = 0; i < Sayi; i++)
            {
                Bas[i] = sb.Length;
                Uz[i] = parcalar[i].Length;
                sb.Append(parcalar[i]);
                if (parcalar[i].Length > EnUzun) EnUzun = parcalar[i].Length;
            }
            Karakter = sb.Length > 0 ? sb.ToString().ToCharArray() : new char[1];
            Kisa = KatliTam.Length <= 2;
        }
    }

    // En yüksek puanlı K kaydı tutan küçük yığın.
    sealed class EnIyi
    {
        public readonly float[] P;
        public readonly int[] I;
        public readonly byte[] B;
        public int Sayi;
        readonly int k;

        public EnIyi(int k)
        {
            this.k = k;
            P = new float[k]; I = new int[k]; B = new byte[k];
        }

        public void Ekle(float p, int b, int i)
        {
            if (Sayi < k)
            {
                int c = Sayi++;
                P[c] = p; I[c] = i; B[c] = (byte)b;
                while (c > 0)
                {
                    int u = (c - 1) >> 1;
                    if (P[u] <= P[c]) break;
                    Degis(u, c);
                    c = u;
                }
            }
            else if (p > P[0])
            {
                P[0] = p; I[0] = i; B[0] = (byte)b;
                int c = 0;
                while (true)
                {
                    int l = 2 * c + 1, r = l + 1, m = c;
                    if (l < Sayi && P[l] < P[m]) m = l;
                    if (r < Sayi && P[r] < P[m]) m = r;
                    if (m == c) break;
                    Degis(m, c);
                    c = m;
                }
            }
        }

        void Degis(int a, int c)
        {
            float p = P[a]; P[a] = P[c]; P[c] = p;
            int i = I[a]; I[a] = I[c]; I[c] = i;
            byte b = B[a]; B[a] = B[c]; B[c] = b;
        }

        public void Birlestir(EnIyi o)
        {
            for (int j = 0; j < o.Sayi; j++) Ekle(o.P[j], o.B[j], o.I[j]);
        }
    }

    static class Arama
    {
        const int K = 300;

        // Bölgeye göre: Masaüstü/Belgeler/İndirilenler öne, sistem klasörleri geriye.
        static readonly float[] bolgePuani = { 0, 0, -1000, 0, -36, -22, -26, 0, -20, 14, 28, -28, 0, 0, 0, 0 };
        static readonly float[] turPuani = TurPuanlari();

        static float[] TurPuanlari()
        {
            var t = new float[32];
            t[Turler.Diger] = -4; t[Turler.Klasor] = 5;
            t[Turler.Belge] = 9; t[Turler.Pdf] = 9; t[Turler.Tablo] = 9; t[Turler.Sunum] = 9;
            t[Turler.Resim] = 7; t[Turler.Film] = 7; t[Turler.Muzik] = 7;
            t[Turler.Gelistirici] = 1; t[Turler.Arsiv] = 3; t[Turler.Program] = -6; t[Turler.Cop] = -20;
            return t;
        }

        public static float KonumPuani(byte sinif, byte tur, int dz)
        {
            float p = bolgePuani[sinif & 15] + turPuani[tur & 31];
            if (dz > 4) p -= dz >= 11 ? 17.5f : (dz - 4) * 2.5f;
            return p;
        }

        // Adın bütün parçaları içerip içermediği ve ne kadar iyi eşleştiği (-1: eşleşmiyor).
        public static unsafe float Eslesme(char* ad, int n, char* T, char* q, int* bas, int* uz, int sayi, bool kisa, char* tam, int tamUz)
        {
            float toplam = 0;
            for (int t = 0; t < sayi; t++)
            {
                char* tok = q + bas[t];
                int m = uz[t];
                if (m > n) return -1;
                char c0 = tok[0];
                int en = 0, son = n - m;
                for (int i = 0; i <= son; i++)
                {
                    if (T[ad[i]] != c0) continue;
                    int j = 1;
                    while (j < m && T[ad[i + j]] == tok[j]) j++;
                    if (j < m) continue;
                    int k = i == 0 ? 3 : (Sinir(ad, i) ? 2 : 1);
                    if (k > en) { en = k; if (k >= 2) break; }
                }
                if (en == 0 || (kisa && en == 1)) return -1;
                toplam += en == 3 ? 70f : en == 2 ? 52f : 24f;
            }
            float p = toplam / sayi;
            if (tamUz <= n)
            {
                int nokta = n;
                for (int i = n - 1; i > 0; i--) if (ad[i] == '.') { nokta = i; break; }
                if (tamUz == n || tamUz == nokta)
                {
                    int j = 0;
                    while (j < tamUz && T[ad[j]] == tam[j]) j++;
                    if (j == tamUz) p += tamUz == n ? 45f : 25f;
                }
            }
            float fazla = n - tamUz;
            if (fazla > 0) p -= Math.Min(18f, fazla * 0.35f);
            return p;
        }

        static unsafe bool Sinir(char* ad, int i)
        {
            char o = ad[i - 1], c = ad[i];
            if (o == ' ' || o == '-' || o == '_' || o == '.' || o == '(' || o == '[' || o == '{' || o == '+' || o == '&' ||
                o == ',' || o == '\'' || o == '@' || o == '#' || o == '~' || o == '!' || o == '=') return true;
            bool oRakam = o >= '0' && o <= '9', cRakam = c >= '0' && c <= '9';
            if (oRakam != cRakam) return true;
            return char.IsLower(o) && char.IsUpper(c);
        }

        public static unsafe float YaziEslesme(string s, Sorgu q)
        {
            if (string.IsNullOrEmpty(s) || s.Length < q.EnUzun || q.Sayi == 0) return -1;
            fixed (char* a = s)
            fixed (char* T = Katla.T)
            fixed (char* qk = q.Karakter)
            fixed (int* qb = q.Bas)
            fixed (int* qu = q.Uz)
            fixed (char* tam = q.Tam)
                return Eslesme(a, s.Length, T, qk, qb, qu, q.Sayi, q.Kisa, tam, q.KatliTam.Length);
        }

        static unsafe void Tara(Birim b, int bi, int bas, int son, Sorgu q, EnIyi yerel)
        {
            int[] adBas = b.AdBas;
            ushort[] adUz = b.AdUz;
            byte[] bay = b.Bayrak, sin = b.Sinif, tur = b.Tur, derin = b.Derin;
            long[] usn = b.Usn;
            long ilk = b.IlkUsn;
            float aralik = Math.Max(1f, (float)(b.SonrakiUsn - b.IlkUsn));
            int enKisa = q.EnUzun, tamUz = q.KatliTam.Length;
            fixed (char* havuz = b.Havuz)
            fixed (char* T = Katla.T)
            fixed (char* qk = q.Karakter)
            fixed (int* qb = q.Bas)
            fixed (int* qu = q.Uz)
            fixed (char* tam = q.Tam)
            {
                for (int i = bas; i < son; i++)
                {
                    if ((bay[i] & Birim.BSilindi) != 0) continue;
                    int n = adUz[i];
                    if (n < enKisa) continue;
                    float p = Eslesme(havuz + adBas[i], n, T, qk, qb, qu, q.Sayi, q.Kisa, tam, tamUz);
                    if (p < 0) continue;
                    p += bolgePuani[sin[i] & 15] + turPuani[tur[i] & 31];
                    int dz = derin[i];   // iç içe gömülü (kütüphane, derleme çıktısı) dosyalar geriye
                    if (dz > 4) p -= dz >= 11 ? 17.5f : (dz - 4) * 2.5f;
                    long u = usn[i] - ilk;
                    if (u > 0)
                    {
                        float r = u / aralik;
                        if (r > 1) r = 1;
                        p += 14f * r * r;
                    }
                    yerel.Ekle(p, bi, i);
                }
            }
        }

        // Okuma kilidi altında çağrılır.
        static EnIyi DosyalariTara(Birim[] birimler, Sorgu q, Func<bool> iptal)
        {
            var genel = new EnIyi(K);
            object kilit = new object();
            for (int bi = 0; bi < birimler.Length; bi++)
            {
                Birim b = birimler[bi];
                const int parca = 1 << 15;
                int parcaSay = (b.Sayi + parca - 1) / parca;
                int bIndex = bi;
                Parallel.For(0, parcaSay, () => new EnIyi(K), (pi, durum, yerel) =>
                {
                    if (iptal()) { durum.Stop(); return yerel; }
                    int bas = pi * parca;
                    Tara(b, bIndex, bas, Math.Min(b.Sayi, bas + parca), q, yerel);
                    return yerel;
                }, yerel => { lock (kilit) genel.Birlestir(yerel); });
                if (iptal()) break;
            }
            return genel;
        }

        // null: iptal edildi.
        public static List<Sonuc> Ara(string ham, Func<bool> iptal)
        {
            var q = new Sorgu(ham);
            var l = new List<Sonuc>();
            if (q.Sayi == 0) return l;
            string temiz = ham.Trim();

            double v;
            if (Hesap.Dene(temiz, out v))
                l.Add(new Sonuc { Tur = Turler.Hesap, Ad = Hesap.Goster(v), Deger = Hesap.Kopya(v), Kimlik = temiz, Puan = 100000 });

            KonumEkle(temiz, l);

            foreach (Uygulama u in Uygulamalar.Liste)
            {
                float p = YaziEslesme(u.Ad, q);
                if (p < 0) continue;
                p += u.Ikincil ? 10 : 70;
                l.Add(new Sonuc { Tur = Turler.Uygulama, Ad = u.Ad, Kimlik = u.Kimlik, Puan = p, Anahtar = "a:" + u.Kimlik });
            }

            foreach (Ayar a in Ayarlar.Liste)
            {
                float en = -1;
                foreach (string s in a.Sozcukler) en = Math.Max(en, YaziEslesme(s, q));
                if (en < 0) continue;
                l.Add(new Sonuc { Tur = Turler.Ayar, Ad = a.Ad, Kimlik = a.Uri, Puan = en + 18, Anahtar = "s:" + a.Uri });
            }

            // Winlight komutları (görünüm): Windows'un "Renkler" sayfasından biraz önde.
            foreach (Ayar a in Komutlar.Liste)
            {
                float en = -1;
                foreach (string s in a.Sozcukler) en = Math.Max(en, YaziEslesme(s, q));
                if (en < 0) continue;
                l.Add(new Sonuc { Tur = Turler.Ayar, Ad = a.Ad, Kimlik = a.Uri, Puan = en + 30, Anahtar = "s:" + a.Uri });
            }

            if (iptal()) return null;
            Dizin.Kilit.EnterReadLock();
            try
            {
                Birim[] birimler = Dizin.Birimler;
                EnIyi e = DosyalariTara(birimler, q, iptal);
                if (iptal()) return null;
                for (int j = 0; j < e.Sayi; j++)
                {
                    Birim b = birimler[e.B[j]];
                    int i = e.I[j];
                    string yol = b.Yol(i);
                    if (yol == null) continue;
                    byte tur = b.Tur[i];
                    l.Add(new Sonuc
                    {
                        Tur = tur == Turler.Cop ? Turler.Diger : tur,
                        Ad = b.Ad(i),
                        Yol = yol,
                        Dizin = (b.Bayrak[i] & Birim.BDizin) != 0,
                        Puan = e.P[j],
                        Anahtar = "f:" + yol.ToLowerInvariant()
                    });
                }
            }
            finally { Dizin.Kilit.ExitReadLock(); }

            Izleyici.Uygula(q, l);
            Kullanim.Uygula(q, l);
            l.Sort((a, b) => b.Puan.CompareTo(a.Puan));
            l.Add(WebAramasi(temiz));
            return l;
        }

        public static Sonuc WebAramasi(string temiz)
        {
            return new Sonuc
            {
                Tur = Turler.Web,
                Ad = "“" + temiz + "” için web'de ara",
                Kimlik = "https://www.google.com/search?q=" + Uri.EscapeDataString(temiz),
                Puan = -100000
            };
        }

        // Yazılan şey var olan bir yol ise en üste koy.
        static void KonumEkle(string s, List<Sonuc> l)
        {
            try
            {
                if (s.Length < 3 || s[1] != ':' || (s[2] != '\\' && s[2] != '/')) return;
                string yol = Environment.ExpandEnvironmentVariables(s).Replace('/', '\\');
                bool dizin = Directory.Exists(yol);
                if (!dizin && !File.Exists(yol)) return;
                string ad = Path.GetFileName(yol.TrimEnd('\\'));
                if (string.IsNullOrEmpty(ad)) ad = yol;
                l.Add(new Sonuc { Tur = Turler.Konum, Ad = ad, Yol = yol, Dizin = dizin, Puan = 50000, Anahtar = "f:" + yol.ToLowerInvariant() });
            }
            catch { }
        }
    }

    // Basit hesap makinesi: + - * / x × ÷ ^ % ( ) ve ondalık virgül/nokta.
    static class Hesap
    {
        static readonly CultureInfo tr = new CultureInfo("tr-TR");

        public static bool Dene(string s, out double v)
        {
            v = 0;
            if (s.StartsWith("=")) s = s.Substring(1);
            if (s.Length < 2 || s.Length > 160) return false;
            bool rakam = false;
            foreach (char c in s)
            {
                if (c >= '0' && c <= '9') rakam = true;
                else if ("+-*/x×÷^%()., ".IndexOf(c) < 0) return false;
            }
            if (!rakam) return false;
            try
            {
                var a = new Ayristirici(s);
                v = a.Ifade();
                a.Bosluk();
                if (a.Konum != s.Length || a.IkiliIslem == 0) return false;
            }
            catch { return false; }
            return !double.IsNaN(v) && !double.IsInfinity(v);
        }

        public static string Goster(double v)
        {
            if (v != 0 && (Math.Abs(v) >= 1e15 || Math.Abs(v) < 1e-9)) return v.ToString("G12", tr);
            return v.ToString("#,##0.##########", tr);
        }

        public static string Kopya(double v)
        {
            if (v != 0 && (Math.Abs(v) >= 1e15 || Math.Abs(v) < 1e-9)) return v.ToString("G15", tr);
            return v.ToString("0.##########", tr);
        }

        sealed class Ayristirici
        {
            readonly string s;
            public int Konum, IkiliIslem;
            public Ayristirici(string s) { this.s = s; }

            public void Bosluk() { while (Konum < s.Length && s[Konum] == ' ') Konum++; }
            char Bak() { Bosluk(); return Konum < s.Length ? s[Konum] : '\0'; }

            public double Ifade()
            {
                double v = Terim();
                while (true)
                {
                    char c = Bak();
                    if (c == '+') { Konum++; v += Terim(); IkiliIslem++; }
                    else if (c == '-') { Konum++; v -= Terim(); IkiliIslem++; }
                    else return v;
                }
            }

            double Terim()
            {
                double v = Us();
                while (true)
                {
                    char c = Bak();
                    if (c == '*' || c == 'x' || c == '×') { Konum++; v *= Us(); IkiliIslem++; }
                    else if (c == '/' || c == '÷') { Konum++; v /= Us(); IkiliIslem++; }
                    else return v;
                }
            }

            double Us()
            {
                double v = Tekli();
                if (Bak() == '^') { Konum++; IkiliIslem++; return Math.Pow(v, Us()); }
                return v;
            }

            double Tekli()
            {
                char c = Bak();
                if (c == '-') { Konum++; return -Tekli(); }
                if (c == '+') { Konum++; return Tekli(); }
                double v = Oge();
                while (Bak() == '%') { Konum++; v /= 100; IkiliIslem++; }
                return v;
            }

            double Oge()
            {
                char c = Bak();
                if (c == '(')
                {
                    Konum++;
                    double v = Ifade();
                    if (Bak() != ')') throw new FormatException();
                    Konum++;
                    return v;
                }
                int bas = Konum;
                while (Konum < s.Length && ((s[Konum] >= '0' && s[Konum] <= '9') || s[Konum] == '.' || s[Konum] == ',')) Konum++;
                if (Konum == bas) throw new FormatException();
                string sayi = s.Substring(bas, Konum - bas).Replace(',', '.');
                return double.Parse(sayi, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            }
        }
    }

    // Açılan öğeler ve "bu sorguda bunu seçti" hafızası: sık açılanlar öne çıkar.
    static class Kullanim
    {
        sealed class Oge
        {
            public int Sayi;
            public long Son;
            public byte Tur;
            public bool Dizin;
            public string Anahtar, Ad, Yol, Kimlik;
        }

        static readonly Dictionary<string, Oge> ogeler = new Dictionary<string, Oge>();
        static readonly Dictionary<string, string> secimler = new Dictionary<string, string>();
        static readonly object kilit = new object();
        static int kayitBekliyor;

        static string Dosya { get { return Path.Combine(Program.VeriKlasoru, "kullanim.txt"); } }

        static string Temiz(string s) { return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }

        public static void Yukle()
        {
            try
            {
                if (!File.Exists(Dosya)) return;
                lock (kilit)
                {
                    foreach (string satir in File.ReadAllLines(Dosya, Encoding.UTF8))
                    {
                        string[] p = satir.Split('\t');
                        if (p[0] == "K" && p.Length >= 9)
                        {
                            var o = new Oge
                            {
                                Sayi = int.Parse(p[1], CultureInfo.InvariantCulture),
                                Son = long.Parse(p[2], CultureInfo.InvariantCulture),
                                Tur = byte.Parse(p[3], CultureInfo.InvariantCulture),
                                Dizin = p[4] == "1",
                                Anahtar = p[5], Ad = p[6], Yol = p[7], Kimlik = p[8]
                            };
                            ogeler[o.Anahtar] = o;
                        }
                        else if (p[0] == "S" && p.Length >= 3) secimler[p[1]] = p[2];
                    }
                }
            }
            catch (Exception e) { Gunluk.Yaz("kullanım geçmişi okunamadı: " + e.Message); }
        }

        static void Kaydet()
        {
            var sb = new StringBuilder();
            lock (kilit)
            {
                foreach (Oge o in ogeler.Values)
                    sb.Append("K\t").Append(o.Sayi.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(o.Son.ToString(CultureInfo.InvariantCulture))
                      .Append('\t').Append(o.Tur.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(o.Dizin ? "1" : "0")
                      .Append('\t').Append(Temiz(o.Anahtar)).Append('\t').Append(Temiz(o.Ad)).Append('\t').Append(Temiz(o.Yol))
                      .Append('\t').Append(Temiz(o.Kimlik)).Append('\n');
                foreach (KeyValuePair<string, string> kv in secimler)
                    sb.Append("S\t").Append(Temiz(kv.Key)).Append('\t').Append(Temiz(kv.Value)).Append('\n');
            }
            string gecici = Dosya + ".yeni";
            File.WriteAllText(gecici, sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(Dosya)) File.Replace(gecici, Dosya, null);
            else File.Move(gecici, Dosya);
        }

        public static string Normal(string q) { return new Sorgu(q).KatliTam; }

        public static void Ac(Sonuc s, string sorgu)
        {
            if (s.Anahtar == null) return;
            lock (kilit)
            {
                Oge o;
                if (!ogeler.TryGetValue(s.Anahtar, out o)) { o = new Oge { Anahtar = s.Anahtar }; ogeler[s.Anahtar] = o; }
                o.Sayi++;
                o.Son = DateTime.UtcNow.Ticks;
                o.Tur = s.Tur;
                o.Dizin = s.Dizin;
                o.Ad = s.Ad;
                o.Yol = s.Yol ?? "";
                o.Kimlik = s.Kimlik ?? "";
                string q = Normal(sorgu);
                if (q.Length > 0) secimler[q] = s.Anahtar;
                if (ogeler.Count > 4000)
                {
                    var l = new List<Oge>(ogeler.Values);
                    l.Sort((a, b) => a.Son.CompareTo(b.Son));
                    for (int i = 0; i < 1000; i++) ogeler.Remove(l[i].Anahtar);
                }
                if (secimler.Count > 6000) secimler.Clear();
            }
            if (Interlocked.Exchange(ref kayitBekliyor, 1) == 0)
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    Thread.Sleep(300);
                    kayitBekliyor = 0;
                    try { Kaydet(); } catch (Exception e) { Gunluk.Yaz("kullanım geçmişi yazılamadı: " + e.Message); }
                });
        }

        // Sonuçlara kullanım puanı ekler; daha önce açılıp bu sorguyla eşleşen ama listede olmayanları da katar.
        public static void Uygula(Sorgu q, List<Sonuc> l)
        {
            var bonus = new Dictionary<string, float>();
            var eksik = new List<Oge>();
            long simdi = DateTime.UtcNow.Ticks;
            lock (kilit)
            {
                foreach (Oge o in ogeler.Values)
                {
                    float b = Math.Min(60f, 22f * (float)Math.Log(1 + o.Sayi, 2));
                    if (simdi - o.Son < TimeSpan.TicksPerDay * 7) b += 10;
                    bonus[o.Anahtar] = b;
                }
                string secim;
                if (secimler.TryGetValue(q.KatliTam, out secim)) Arttir(bonus, secim, 150);
                foreach (KeyValuePair<string, string> kv in secimler)
                    if (kv.Key.Length > q.KatliTam.Length && kv.Key.StartsWith(q.KatliTam, StringComparison.Ordinal)) Arttir(bonus, kv.Value, 45);
                var mevcut = new HashSet<string>();
                foreach (Sonuc s in l) if (s.Anahtar != null) mevcut.Add(s.Anahtar);
                foreach (Oge o in ogeler.Values)
                    if (!mevcut.Contains(o.Anahtar) && Arama.YaziEslesme(o.Ad, q) >= 0) eksik.Add(o);
            }
            foreach (Oge o in eksik)
            {
                if (o.Anahtar.StartsWith("f:") && !(o.Dizin ? Directory.Exists(o.Yol) : File.Exists(o.Yol))) continue;
                l.Add(new Sonuc
                {
                    Tur = o.Tur, Ad = o.Ad, Yol = o.Yol.Length > 0 ? o.Yol : null, Kimlik = o.Kimlik.Length > 0 ? o.Kimlik : null,
                    Dizin = o.Dizin, Anahtar = o.Anahtar, Puan = Arama.YaziEslesme(o.Ad, q) + (o.Tur == Turler.Uygulama ? 70 : 10)
                });
            }
            foreach (Sonuc s in l)
            {
                float b;
                if (s.Anahtar != null && bonus.TryGetValue(s.Anahtar, out b)) s.Puan += b;
            }
        }

        // Bir öğeyi seçmek için kullanılmış en kısa sorgu (2-4 harf): Spotlight'taki hızlı tuş rozeti gibi gösterilir.
        public static Dictionary<string, string> Kisayollar()
        {
            var d = new Dictionary<string, string>();
            lock (kilit)
                foreach (KeyValuePair<string, string> kv in secimler)
                {
                    if (kv.Key.Length < 2 || kv.Key.Length > 4 || kv.Key.IndexOf(' ') >= 0) continue;
                    string m;
                    if (!d.TryGetValue(kv.Value, out m) || kv.Key.Length < m.Length || (kv.Key.Length == m.Length && string.CompareOrdinal(kv.Key, m) < 0))
                        d[kv.Value] = kv.Key;
                }
            return d;
        }

        static void Arttir(Dictionary<string, float> d, string anahtar, float deger)
        {
            float b;
            d.TryGetValue(anahtar, out b);
            d[anahtar] = b + deger;
        }
    }
}
