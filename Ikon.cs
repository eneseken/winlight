// Simgeler ve küçük resimler: Windows kabuğundan (Explorer'ın kullandığı) ayrı iş parçacıklarında yüklenir.
using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Winlight
{
    static class Ikonlar
    {
        public const int SadeceSimge = 0x4, BuyukOlabilir = 0x1;

        sealed class Istek
        {
            public string Anahtar, Ayristirma;
            public int Boyut, Bayrak, Nesil;
            public Action<ImageSource> Geri;
        }

        static readonly ConcurrentStack<Istek> yigin = new ConcurrentStack<Istek>();
        static readonly AutoResetEvent sinyal = new AutoResetEvent(false);
        static readonly ConcurrentDictionary<string, ImageSource> onbellek = new ConcurrentDictionary<string, ImageSource>();
        static Dispatcher disp;
        public static volatile int Nesil;

        public static void Baslat(Dispatcher d)
        {
            disp = d;
            var t = new Thread(Calis);
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Name = "ikon";
            t.Start();
        }

        public static ImageSource Hazir(string anahtar)
        {
            ImageSource s;
            return anahtar != null && onbellek.TryGetValue(anahtar, out s) ? s : null;
        }

        public static void Iste(string anahtar, string ayristirma, int boyut, int bayrak, Action<ImageSource> geri)
        {
            ImageSource s;
            if (onbellek.TryGetValue(anahtar, out s)) { geri(s); return; }
            yigin.Push(new Istek { Anahtar = anahtar, Ayristirma = ayristirma, Boyut = boyut, Bayrak = bayrak, Geri = geri, Nesil = Nesil });
            sinyal.Set();
        }

        static void Calis()
        {
            while (true)
            {
                Istek r;
                if (!yigin.TryPop(out r)) { sinyal.WaitOne(); continue; }
                if (r.Nesil < Nesil - 1) continue;   // eskimiş arama
                ImageSource s;
                if (!onbellek.TryGetValue(r.Anahtar, out s))
                {
                    try { s = Yukle(r.Ayristirma, r.Boyut, r.Bayrak); }
                    catch { s = null; }
                    if (s == null) continue;
                    if (onbellek.Count > 4000) onbellek.Clear();
                    onbellek[r.Anahtar] = s;
                }
                Action<ImageSource> geri = r.Geri;
                ImageSource sonuc = s;
                disp.BeginInvoke(new Action(() => geri(sonuc)));
            }
        }

        // STA iş parçacığında çağrılmalı.
        public static BitmapSource Yukle(string ayristirma, int boyut, int bayrak)
        {
            if (string.IsNullOrEmpty(ayristirma)) return null;
            IntPtr nesne;
            int hr = Yerel.SHCreateItemFromParsingName(ayristirma, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out nesne);
            if (hr != 0 || nesne == IntPtr.Zero) return null;
            try
            {
                var f = (IShellItemImageFactory)Marshal.GetObjectForIUnknown(nesne);
                IntPtr hbmp;
                try { hr = f.GetImage(new SIZE { cx = boyut, cy = boyut }, bayrak, out hbmp); }
                finally { Marshal.ReleaseComObject(f); }
                if (hr != 0 || hbmp == IntPtr.Zero) return null;
                try { return Donustur(hbmp); }
                finally { Yerel.DeleteObject(hbmp); }
            }
            finally { Marshal.Release(nesne); }
        }

        static BitmapSource Donustur(IntPtr hbmp)
        {
            var bm = new BITMAP();
            if (Yerel.GetObject(hbmp, Marshal.SizeOf(typeof(BITMAP)), ref bm) == 0) return null;
            int w = bm.bmWidth, h = Math.Abs(bm.bmHeight);
            if (w <= 0 || h <= 0 || w > 4096 || h > 4096) return null;
            var bi = new BITMAPINFO { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
            byte[] px = new byte[w * h * 4];
            IntPtr dc = Yerel.GetDC(IntPtr.Zero);
            try { if (Yerel.GetDIBits(dc, hbmp, 0, (uint)h, px, ref bi, 0) == 0) return null; }
            finally { Yerel.ReleaseDC(IntPtr.Zero, dc); }
            bool alfa = false, onceden = true;
            for (int i = 0; i < px.Length; i += 4)
            {
                byte a = px[i + 3];
                if (a != 0) alfa = true;
                if (px[i] > a || px[i + 1] > a || px[i + 2] > a) onceden = false;
            }
            PixelFormat bicim;
            if (!alfa)
            {
                for (int i = 3; i < px.Length; i += 4) px[i] = 255;
                bicim = PixelFormats.Bgra32;
            }
            else bicim = onceden ? PixelFormats.Pbgra32 : PixelFormats.Bgra32;
            var bs = BitmapSource.Create(w, h, 96, 96, bicim, null, px, w * 4);
            bs.Freeze();
            return bs;
        }

        static string tarayici;
        static bool tarayiciArandi;

        // Varsayılan tarayıcının exe yolu (web satırının simgesi için).
        public static string VarsayilanTarayici()
        {
            if (tarayiciArandi) return tarayici;
            tarayiciArandi = true;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice"))
                {
                    string progId = k == null ? null : k.GetValue("ProgId") as string;
                    if (progId == null) return null;
                    using (RegistryKey c = Registry.ClassesRoot.OpenSubKey(progId + @"\shell\open\command"))
                    {
                        string komut = c == null ? null : c.GetValue("") as string;
                        if (string.IsNullOrEmpty(komut)) return null;
                        komut = komut.Trim();
                        string exe;
                        if (komut.StartsWith("\"")) { int s = komut.IndexOf('"', 1); exe = s > 0 ? komut.Substring(1, s - 1) : null; }
                        else { int s = komut.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); exe = s > 0 ? komut.Substring(0, s + 4) : null; }
                        if (exe != null && System.IO.File.Exists(exe)) tarayici = exe;
                    }
                }
            }
            catch { }
            return tarayici;
        }
    }

    // Önizleme işleri için tek bir STA iş parçacığı; yalnızca en son istenen iş yapılır.
    static class Arkaplan
    {
        static Action bekleyen;
        static readonly AutoResetEvent sinyal = new AutoResetEvent(false);

        public static void Baslat()
        {
            var t = new Thread(() =>
            {
                while (true)
                {
                    sinyal.WaitOne();
                    Action a = Interlocked.Exchange(ref bekleyen, null);
                    if (a == null) continue;
                    try { a(); }
                    catch (Exception e) { Gunluk.Yaz("önizleme: " + e.Message); }
                }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Name = "onizleme";
            t.Start();
        }

        public static void Calistir(Action a)
        {
            Interlocked.Exchange(ref bekleyen, a);
            sinyal.Set();
        }
    }
}
