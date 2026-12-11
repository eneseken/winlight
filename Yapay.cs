// Yapay zekâyla arama (arama çubuğundaki yıldız ya da Shift+Enter): yazılan metin Google Gemini'ye istem olarak gider.
// Model bir yanıt yazmaz; yalnızca gösterilecek öğeleri JSON olarak döndürür: ayar sayfası, Windows aracı, uygulama adı,
// dosya adında geçebilecek sözcükler ya da bilinen bir konum. Uygulama ve dosyalar yine bu bilgisayardaki dizinde aranır,
// yani dosya adlarınız modele gönderilmez. Modelin verdiği hedeflerden yalnızca güvenli biçimler kabul edilir
// (ms-settings:, bilinen .msc/.cpl dosyaları ve araçlar, var olan yollar); başka hiçbir şey çalıştırılmaz.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Winlight
{
    sealed class YzOge
    {
        public string Tur, Ad, Yer, Hedef;
        public string[] Aramalar, Uzantilar;
    }

    // Kullanıcıya gösterilecek kısa hata (bilgi satırında).
    sealed class YzHatasi : Exception
    {
        public YzHatasi(string mesaj) : base(mesaj) { }
    }

    static class Yapay
    {
        const string VarsayilanModel = "gemini-2.5-flash-lite";   // en ucuz Gemini modeli (ayarlar.txt: gemini_model=...)
        const string Sunucu = "https://generativelanguage.googleapis.com/v1beta/models/";
        const int EnFazlaSonuc = 12, DosyaBasina = 5;
        static readonly CultureInfo tr = new CultureInfo("tr-TR");
        static readonly object kilit = new object();
        static readonly Dictionary<string, List<YzOge>> onbellek = new Dictionary<string, List<YzOge>>();
        static string sistemMetni;
        static int isindi;

        // Anahtar sırası: Anahtar.cs (git'e girmez) → ayarlar.txt'deki gemini_anahtari → GEMINI_API_KEY ortam değişkeni.
        public static string Anahtar
        {
            get
            {
                string a = GizliAnahtar.Gemini;
                if (string.IsNullOrEmpty(a)) a = Tercihler.Al("gemini_anahtari", null);
                if (string.IsNullOrEmpty(a)) a = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
                return string.IsNullOrEmpty(a) ? null : a.Trim();
            }
        }

        public static bool Hazir { get { return Anahtar != null; } }

        static string Model { get { return Tercihler.Al("gemini_model", VarsayilanModel); } }

        // Fare yıldızın üstüne gelince: vekil sunucu algılaması ve DNS önceden yapılsın (ilk istek gecikmesin).
        public static void Isit()
        {
            if (Interlocked.Exchange(ref isindi, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var u = new Uri(Sunucu);
                    IWebProxy p = WebRequest.DefaultWebProxy;
                    if (p != null) p.GetProxy(u);
                    Dns.GetHostAddresses(u.Host);
                }
                catch { }
            });
        }

        // Arka planda çağrılır. null: iptal edildi. Hata olursa YzHatasi.
        public static List<Sonuc> Ara(string istem, Func<bool> iptal)
        {
            List<YzOge> ogeler = Sor(istem);
            if (iptal()) return null;
            return Coz(ogeler, iptal);
        }

        public static List<YzOge> Sor(string istem)
        {
            string anahtar = istem.Trim().ToLower(tr);
            lock (kilit)
            {
                List<YzOge> hazir;
                if (onbellek.TryGetValue(anahtar, out hazir)) return hazir;
            }
            var sw = Stopwatch.StartNew();
            List<YzOge> l = Ayikla(Iste(Govde(istem.Trim())));
            Gunluk.Yaz("yapay zekâ: " + l.Count + " öğe, " + sw.ElapsedMilliseconds + " ms (" + Model + ")");
            lock (kilit)
            {
                if (onbellek.Count > 100) onbellek.Clear();
                onbellek[anahtar] = l;
            }
            return l;
        }

        // ---------- İstek ----------

        static string IsletimSistemi()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    int yapi;
                    if (k != null && int.TryParse(k.GetValue("CurrentBuildNumber") as string, out yapi) && yapi >= 22000) return "Windows 11";
                }
            }
            catch { }
            return "Windows 10";
        }

        static string Sistem()
        {
            if (sistemMetni != null) return sistemMetni;
            string s = @"You are the query planner of Winlight, a Spotlight-like launcher on {OS} with a Turkish interface. The user types a request, usually in Turkish (""X nerede"", ""şu ayarı yapmak istiyorum"", ""nasıl yaparım""). Do not answer or explain anything. Return only the items the launcher should show, best match first, 1 to 5 items.

Item kinds (tur):
- ""ayar"": a page of the Windows Settings app. hedef: an ms-settings: URI that really exists on {OS} (for example ms-settings:personalization-background). ad: the page or action name exactly as Turkish Windows shows it (for example ""Arka plan""). yer: Turkish breadcrumb from ""Ayarlar"" to the page, joined with "" › "", ending with the option the user needs inside the page if there is one (for example ""Ayarlar › Kişiselleştirme › Arka plan › Resim seç"").
- ""panel"": a classic Windows tool or Control Panel item. hedef must be exactly one of: an .msc file (devmgmt.msc, diskmgmt.msc, services.msc, eventvwr.msc, taskschd.msc, compmgmt.msc, gpedit.msc, lusrmgr.msc, printmanagement.msc), a .cpl file (ncpa.cpl, appwiz.cpl, sysdm.cpl, main.cpl, mmsys.cpl, powercfg.cpl, inetcpl.cpl, timedate.cpl, intl.cpl, firewall.cpl, desk.cpl), ""control /name Microsoft.<CanonicalName>"", or one of these programs: control, taskmgr, regedit, msconfig, cleanmgr, mstsc, resmon, perfmon, msinfo32, dxdiag, osk, charmap, magnify, cmd, powershell, notepad, mspaint, calc, explorer. yer: Turkish breadcrumb (for example ""Denetim Masası › Donanım ve Ses › Aygıt Yöneticisi"").
- ""uygulama"": an app that does what the user wants (built into Windows or commonly installed). aramalar: 1 to 3 names it may have in the Start menu, Turkish and English (for example [""Ekran Alıntısı Aracı"", ""Snipping Tool""]). ad: the app name. yer: very short Turkish hint about what to do in it (for example ""Yeni › Dikdörtgen kırpma"").
- ""dosya"" or ""klasor"": the user's own files or folders. aramalar: 1 to 4 short words likely to appear in the file or folder NAME; give Turkish and English variants and word stems; never include words like nerede, dosya, klasör, benim, bul. uzantilar: extensions without the dot when the type is clear (pdf, docx, xlsx, pptx, jpg, png, mp4, mp3, zip, exe, txt), otherwise empty. ad: what is searched, short Turkish. yer: empty.
- ""konum"": a well-known folder or file of Windows. hedef: full path; environment variables are allowed (for example %APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup, %USERPROFILE%\Downloads, %WINDIR%\System32\drivers\etc\hosts). ad: its name. yer: short Turkish description.

Rules:
- Put the single most direct item first. For ""how do I change / where do I set X"" requests the exact Settings page comes first.
- Use only ms-settings URIs that exist on {OS}. Never invent one; if unsure use a broader page that exists.
- ad at most 40 characters, yer at most 70 characters, correct Turkish characters.
- For a known app name or a file the user describes, prefer uygulama or dosya instead of ayar.
- Things the user owns such as faturalar, fotoğraflar, ödevler, pdf'ler, CV are dosya; use klasor only when the user clearly asks for a folder.
- Known Windows folders (İndirilenler, Masaüstü, Belgeler, Resimler, Videolar, Müzik, AppData, Program Files, Başlangıç) are konum items with their real path (for example %USERPROFILE%\Downloads); their names on disk are English.
- Words about time (dün, geçen ay) or place (indirdiğim, masaüstündeki) are not part of file names; leave them out of aramalar.";
            sistemMetni = s.Replace("{OS}", IsletimSistemi());
            return sistemMetni;
        }

        static Dictionary<string, object> D(params object[] ciftler)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < ciftler.Length; i += 2) d[(string)ciftler[i]] = ciftler[i + 1];
            return d;
        }

        static string Govde(string istem)
        {
            var oge = D(
                "type", "OBJECT",
                "properties", D(
                    "tur", D("type", "STRING", "enum", new[] { "ayar", "panel", "uygulama", "dosya", "klasor", "konum" }),
                    "ad", D("type", "STRING"),
                    "yer", D("type", "STRING"),
                    "hedef", D("type", "STRING"),
                    "aramalar", D("type", "ARRAY", "items", D("type", "STRING")),
                    "uzantilar", D("type", "ARRAY", "items", D("type", "STRING"))),
                "required", new[] { "tur", "ad", "yer" },
                "propertyOrdering", new[] { "tur", "ad", "yer", "hedef", "aramalar", "uzantilar" });
            var sema = D("type", "OBJECT", "properties", D("sonuclar", D("type", "ARRAY", "items", oge)), "required", new[] { "sonuclar" });
            var ayar = D("responseMimeType", "application/json", "responseSchema", sema, "temperature", 0.1, "maxOutputTokens", 800);
            if (Model.StartsWith("gemini-2.5", StringComparison.OrdinalIgnoreCase)) ayar["thinkingConfig"] = D("thinkingBudget", 0);
            var govde = D(
                "systemInstruction", D("parts", new object[] { D("text", Sistem()) }),
                "contents", new object[] { D("role", "user", "parts", new object[] { D("text", istem) }) },
                "generationConfig", ayar);
            return new JavaScriptSerializer().Serialize(govde);
        }

        static string Iste(string govde)
        {
            string anahtar = Anahtar;
            if (anahtar == null) throw new YzHatasi("Gemini API anahtarı yok");
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
            var r = (HttpWebRequest)WebRequest.Create(Sunucu + Model + ":generateContent");
            r.Method = "POST";
            r.ContentType = "application/json; charset=utf-8";
            r.Headers["x-goog-api-key"] = anahtar;
            r.UserAgent = "Winlight";
            r.Timeout = 20000;
            r.ReadWriteTimeout = 20000;
            byte[] b = Encoding.UTF8.GetBytes(govde);
            r.ContentLength = b.Length;
            try
            {
                using (Stream s = r.GetRequestStream()) s.Write(b, 0, b.Length);
                using (var y = (HttpWebResponse)r.GetResponse())
                using (var sr = new StreamReader(y.GetResponseStream(), Encoding.UTF8))
                    return sr.ReadToEnd();
            }
            catch (WebException e)
            {
                var y = e.Response as HttpWebResponse;
                if (y == null)
                {
                    Gunluk.Yaz("yapay zekâ bağlantısı: " + e.Status + " " + e.Message);
                    throw new YzHatasi(e.Status == WebExceptionStatus.Timeout ? "Yanıt gelmedi (zaman aşımı)" : "İnternet bağlantısını kontrol edin");
                }
                int kod = (int)y.StatusCode;
                string ayrinti = "";
                try { using (var sr = new StreamReader(y.GetResponseStream(), Encoding.UTF8)) ayrinti = sr.ReadToEnd(); } catch { }
                Gunluk.Yaz("yapay zekâ HTTP " + kod + ": " + (ayrinti.Length > 400 ? ayrinti.Substring(0, 400) : ayrinti).Replace('\n', ' '));
                if (kod == 400 && ayrinti.IndexOf("API_KEY", StringComparison.Ordinal) >= 0) throw new YzHatasi("API anahtarı geçersiz");
                if (kod == 401 || kod == 403) throw new YzHatasi("API anahtarı reddedildi");
                if (kod == 404) throw new YzHatasi("Model bulunamadı: " + Model);
                if (kod == 429) throw new YzHatasi("Kota doldu, biraz sonra yeniden deneyin");
                throw new YzHatasi("Gemini yanıt vermedi (HTTP " + kod + ")");
            }
        }

        // ---------- Yanıt ----------

        static string S(Dictionary<string, object> d, string k)
        {
            object v;
            return d != null && d.TryGetValue(k, out v) ? v as string : null;
        }

        static string[] L(Dictionary<string, object> d, string k)
        {
            object v;
            var a = d != null && d.TryGetValue(k, out v) ? v as object[] : null;
            if (a == null) return new string[0];
            var l = new List<string>();
            foreach (object o in a) { string s = o as string; if (!string.IsNullOrWhiteSpace(s)) l.Add(s.Trim()); }
            return l.ToArray();
        }

        static List<YzOge> Ayikla(string yanit)
        {
            var js = new JavaScriptSerializer { MaxJsonLength = 4 << 20 };
            string metin = null;
            try
            {
                var kok = (Dictionary<string, object>)js.DeserializeObject(yanit);
                var aday = (Dictionary<string, object>)((object[])kok["candidates"])[0];
                var icerik = (Dictionary<string, object>)aday["content"];
                var sb = new StringBuilder();
                foreach (object p in (object[])icerik["parts"]) sb.Append(S(p as Dictionary<string, object>, "text"));
                metin = sb.ToString();
            }
            catch { }
            if (string.IsNullOrWhiteSpace(metin)) throw new YzHatasi("Gemini boş yanıt verdi");
            var l = new List<YzOge>();
            try
            {
                var d = (Dictionary<string, object>)js.DeserializeObject(metin);
                foreach (object o in (object[])d["sonuclar"])
                {
                    var e = o as Dictionary<string, object>;
                    if (e == null) continue;
                    l.Add(new YzOge
                    {
                        Tur = (S(e, "tur") ?? "").Trim().ToLowerInvariant(), Ad = S(e, "ad"), Yer = S(e, "yer"), Hedef = S(e, "hedef"),
                        Aramalar = L(e, "aramalar"), Uzantilar = L(e, "uzantilar")
                    });
                }
            }
            catch (Exception e)
            {
                Gunluk.Yaz("yapay zekâ yanıtı okunamadı: " + e.Message);
                throw new YzHatasi("Yanıt okunamadı");
            }
            return l;
        }

        // ---------- Öğeleri gerçek sonuçlara çevirme ----------

        public static List<Sonuc> Coz(List<YzOge> ogeler, Func<bool> iptal)
        {
            var l = new List<Sonuc>();
            var gorulen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (YzOge o in ogeler)
            {
                if (iptal()) return null;
                // Model türü karıştırırsa hedefe göre düzelt: ms-settings: hep ayar, ayar dediği .msc/.cpl/araç ise panel.
                string hedef = (o.Hedef ?? "").Trim();
                if (hedef.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase)) o.Tur = "ayar";
                else if (o.Tur == "ayar" && hedef.Length > 0) o.Tur = "panel";
                try
                {
                    switch (o.Tur)
                    {
                        case "ayar": Ekle(l, gorulen, AyarSonucu(o)); break;
                        case "panel": Ekle(l, gorulen, AracSonucu(o)); break;
                        case "uygulama": Ekle(l, gorulen, UygulamaSonucu(o)); break;
                        case "konum": Ekle(l, gorulen, KonumSonucu(o)); break;
                        case "dosya":
                        case "klasor":
                            foreach (Sonuc s in DosyaSonuclari(o, iptal)) Ekle(l, gorulen, s);
                            break;
                    }
                }
                catch (Exception e) { Gunluk.Yaz("yapay zekâ öğesi atlandı: " + e.Message); }
            }
            return iptal() ? null : l;
        }

        static void Ekle(List<Sonuc> l, HashSet<string> gorulen, Sonuc s)
        {
            if (s == null || l.Count >= EnFazlaSonuc) return;
            if (gorulen.Add((s.Yol ?? s.Kimlik ?? s.Ad) + "\u0001" + s.Arguman)) l.Add(s);
        }

        static string Temiz(string s, int sinir)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = Regex.Replace(s.Trim(), @"\s+", " ").Replace("->", "›").Replace(" > ", " › ");
            return s.Length > sinir ? s.Substring(0, sinir - 1) + "…" : s;
        }

        static readonly Regex ayarAdresi = new Regex(@"^ms-settings:[a-z0-9\-]*$", RegexOptions.IgnoreCase);

        static Sonuc AyarSonucu(YzOge o)
        {
            string h = (o.Hedef ?? "").Trim();
            if (!ayarAdresi.IsMatch(h)) return null;
            string ad = Temiz(o.Ad, 60);
            if (ad == null)
                foreach (Ayar a in Ayarlar.Liste) if (string.Equals(a.Uri, h, StringComparison.OrdinalIgnoreCase)) ad = a.Ad;
            if (ad == null) return null;
            return new Sonuc { Tur = Turler.Ayar, Ad = ad, Kimlik = h, Anahtar = "s:" + h.ToLowerInvariant(), Yer = Temiz(o.Yer, 90) ?? "Ayarlar" };
        }

        static readonly Regex yonetimDosyasi = new Regex(@"^[a-z0-9_]+\.(msc|cpl)$", RegexOptions.IgnoreCase);
        static readonly Regex denetimAdi = new Regex(@"^/name Microsoft\.[A-Za-z]+( /page [A-Za-z]+)?$");
        static readonly HashSet<string> araclar = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "control", "taskmgr", "regedit", "msconfig", "cleanmgr", "mstsc", "resmon", "perfmon", "msinfo32", "dxdiag",
            "osk", "charmap", "magnify", "cmd", "powershell", "notepad", "mspaint", "calc", "explorer"
        };

        static string SistemDosyasi(string ad)
        {
            string[] adaylar =
            {
                Path.Combine(Environment.SystemDirectory, ad),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), ad),
                Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\" + ad)
            };
            foreach (string p in adaylar) if (File.Exists(p)) return p;
            return null;
        }

        static Sonuc AracSonucu(YzOge o)
        {
            string h = Regex.Replace((o.Hedef ?? "").Trim(), @"\s+", " ");
            string dosya = null, arguman = null;
            if (yonetimDosyasi.IsMatch(h)) dosya = SistemDosyasi(h);
            else
            {
                int bosluk = h.IndexOf(' ');
                string ad = bosluk < 0 ? h : h.Substring(0, bosluk);
                if (ad.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) ad = ad.Substring(0, ad.Length - 4);
                if (!araclar.Contains(ad)) return null;
                if (bosluk >= 0)
                {
                    // Yalnızca Denetim Masası öğesi açan bağımsız değişken kabul edilir.
                    arguman = h.Substring(bosluk + 1);
                    if (!string.Equals(ad, "control", StringComparison.OrdinalIgnoreCase) || !denetimAdi.IsMatch(arguman)) return null;
                }
                dosya = SistemDosyasi(ad.ToLowerInvariant() + ".exe");
            }
            if (dosya == null) return null;
            return new Sonuc
            {
                Tur = Turler.Konum, Ad = Temiz(o.Ad, 60) ?? Path.GetFileNameWithoutExtension(dosya), Yol = dosya, Arguman = arguman,
                Anahtar = arguman == null ? "f:" + dosya.ToLowerInvariant() : null, Yer = Temiz(o.Yer, 90) ?? "Windows aracı"
            };
        }

        // Modelin verdiği adların hepsi denenir; adı tam tutan uygulama ("Komut İstemi"), parçası tutandan ("Git CMD") önce gelir.
        static Sonuc UygulamaSonucu(YzOge o)
        {
            var adlar = new List<string>(o.Aramalar ?? new string[0]);
            if (!string.IsNullOrWhiteSpace(o.Ad)) adlar.Add(o.Ad);
            Uygulama en = null;
            float enPuan = float.MinValue;
            for (int i = 0; i < adlar.Count; i++)
            {
                var q = new Sorgu(adlar[i]);
                if (q.Sayi == 0) continue;
                foreach (Uygulama u in Uygulamalar.Liste)
                {
                    float p = Arama.YaziEslesme(u.Ad, q);
                    if (p < 0) continue;
                    if (Katla.Metin(u.Ad) == q.KatliTam) p += 100;
                    if (u.Ikincil) p -= 60;
                    p -= i * 2;   // modelin ilk verdiği ad biraz önde
                    if (p > enPuan) { enPuan = p; en = u; }
                }
            }
            if (en == null) return null;
            string ipucu = Temiz(o.Yer, 70);
            return new Sonuc { Tur = Turler.Uygulama, Ad = en.Ad, Kimlik = en.Kimlik, Anahtar = "a:" + en.Kimlik, Yer = ipucu == null ? "Uygulama" : "Uygulama  ·  " + ipucu };
        }

        static Sonuc KonumSonucu(YzOge o)
        {
            string h = (o.Hedef ?? "").Trim().Trim('"');
            if (h.Length == 0) return null;
            string yol = Environment.ExpandEnvironmentVariables(h).Replace('/', '\\');
            if (yol.IndexOf('%') >= 0 || yol.Length < 3 || yol[1] != ':' || yol[2] != '\\') return null;
            if (yol.Length > 3) yol = yol.TrimEnd('\\');
            bool dizin = Directory.Exists(yol);
            if (!dizin && !File.Exists(yol)) return null;
            string ad = Path.GetFileName(yol);
            if (string.IsNullOrEmpty(ad)) ad = yol;
            if (dizin) ad = Temiz(o.Ad, 60) ?? ad;   // bilinen klasörler Türkçe adıyla: "Downloads" → "İndirilenler"
            return new Sonuc { Tur = dizin ? Turler.Klasor : Turler.Bul(ad), Ad = ad, Yol = yol, Dizin = dizin, Anahtar = "f:" + yol.ToLowerInvariant() };
        }

        // Dosya/klasör: modelin verdiği sözcüklerle yerel dizinde arama; birden çok sözcükle bulunanlar öne çıkar.
        static List<Sonuc> DosyaSonuclari(YzOge o, Func<bool> iptal)
        {
            List<Sonuc> l = DosyaSonuclari(o, o.Tur == "klasor", iptal);
            // Model klasör dediği hâlde öyle bir klasör yoksa dosyalara da bak (ya da tersi).
            if (l.Count == 0 && !iptal()) l = DosyaSonuclari(o, o.Tur != "klasor", iptal);
            return l;
        }

        static List<Sonuc> DosyaSonuclari(YzOge o, bool klasor, Func<bool> iptal)
        {
            var uzantilar = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!klasor)
                foreach (string u in o.Uzantilar ?? new string[0])
                {
                    string t = u.Trim().TrimStart('*', '.');
                    if (t.Length > 0 && t.Length <= 8 && t.IndexOfAny(Path.GetInvalidFileNameChars()) < 0) uzantilar.Add("." + t);
                }
            var bulunan = new Dictionary<string, Sonuc>(StringComparer.OrdinalIgnoreCase);
            int n = 0;
            foreach (string sozcuk in o.Aramalar ?? new string[0])
            {
                if (iptal() || ++n > 4) break;
                int once = bulunan.Count;
                Topla(Arama.Ara(sozcuk, iptal), klasor, uzantilar, bulunan);
                if (bulunan.Count == once && uzantilar.Count > 0)
                {
                    int k = 0;
                    foreach (string u in uzantilar)
                    {
                        if (++k > 2 || iptal()) break;
                        Topla(Arama.Ara(sozcuk + " " + u.Substring(1), iptal), klasor, uzantilar, bulunan);
                    }
                }
            }
            var l = new List<Sonuc>(bulunan.Values);
            l.Sort((a, b) => b.Puan.CompareTo(a.Puan));
            if (l.Count > DosyaBasina) l.RemoveRange(DosyaBasina, l.Count - DosyaBasina);
            return l;
        }

        static void Topla(List<Sonuc> sonuclar, bool klasor, HashSet<string> uzantilar, Dictionary<string, Sonuc> bulunan)
        {
            if (sonuclar == null) return;
            foreach (Sonuc s in sonuclar)
            {
                if (s.Yol == null || s.Tur == Turler.Uygulama || s.Tur == Turler.Ayar || s.Tur == Turler.Hesap || s.Tur == Turler.Web) continue;
                if (s.Dizin != klasor) continue;
                if (uzantilar.Count > 0 && !uzantilar.Contains(Path.GetExtension(s.Yol))) continue;
                Sonuc eski;
                if (bulunan.TryGetValue(s.Yol, out eski)) eski.Puan = Math.Max(eski.Puan, s.Puan) + 15;   // başka bir sözcükle de bulundu
                else bulunan[s.Yol] = s;
            }
        }
    }
}
