// WinlightServis: Winlight'ın yönetici yetkili küçük yardımcısı (Everything'in hizmetiyle aynı fikir).
// NTFS birimlerinin ana dosya tablosunu (MFT) ve değişiklik günlüğünü (USN Journal) okur, Winlight'a
// yalnızca dosya kayıtlarını (ad, üst klasör, öznitelik) iletir. Dosya içeriği okumaz, hiçbir şey yazmaz.
// Windows hizmeti olarak servis-kur.ps1 ile kurulur. Deneme (yönetici): WinlightServis.exe --test
//
// Boru protokolü (\\.\pipe\WinlightServis, ikili, little-endian):
//   1 LİSTE                      -> int n, n x byte sürücü harfi (sabit NTFS)
//   2 TARA  byte harf            -> int durum; durum 0 ise ulong günlükKimliği, long ilkUsn, long sonrakiUsn,
//                                   sonra [int uzunluk, bayt...] parçaları (FSCTL_ENUM_USN_DATA çıktısı), int 0 ile biter
//                                   (arada hata olursa int -1, int hata)
//   3 OKU   byte harf, long başlangıçUsn, ulong günlükKimliği
//                                -> int durum; 0 ise int uzunluk, bayt (FSCTL_READ_USN_JOURNAL çıktısı)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Threading;
using Microsoft.Win32.SafeHandles;

[assembly: System.Reflection.AssemblyTitle("Winlight Dizin Hizmeti")]
[assembly: System.Reflection.AssemblyProduct("Winlight")]

static class Usn
{
    public const uint FSCTL_ENUM_USN_DATA = 0x000900B3;
    public const uint FSCTL_READ_USN_JOURNAL = 0x000900BB;
    public const uint FSCTL_QUERY_USN_JOURNAL = 0x000900F4;
    public const uint FSCTL_CREATE_USN_JOURNAL = 0x000900E7;
    public const int ERROR_HANDLE_EOF = 38;
    public const int ERROR_JOURNAL_NOT_ACTIVE = 1179;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] input, int inputSize, byte[] output, int outputSize, out int returned, IntPtr overlapped);

    public static SafeFileHandle Ac(char harf, out int hata)
    {
        // GENERIC_READ; FILE_SHARE_READ | FILE_SHARE_WRITE; OPEN_EXISTING
        SafeFileHandle h = CreateFile(@"\\.\" + harf + ":", 0x80000000, 0x3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        hata = h.IsInvalid ? Marshal.GetLastWin32Error() : 0;
        return h;
    }

    // Günlük bilgisi. Günlük kapalıysa açar (Everything de böyle yapar).
    public static int Sorgula(SafeFileHandle h, out ulong kimlik, out long ilk, out long sonraki)
    {
        kimlik = 0; ilk = 0; sonraki = 0;
        byte[] o = new byte[80];
        for (int deneme = 0; deneme < 2; deneme++)
        {
            int br;
            if (DeviceIoControl(h, FSCTL_QUERY_USN_JOURNAL, null, 0, o, o.Length, out br, IntPtr.Zero))
            {
                kimlik = BitConverter.ToUInt64(o, 0);
                ilk = BitConverter.ToInt64(o, 8);
                sonraki = BitConverter.ToInt64(o, 16);
                return 0;
            }
            int hata = Marshal.GetLastWin32Error();
            if (hata != ERROR_JOURNAL_NOT_ACTIVE || deneme > 0) return hata;
            byte[] c = new byte[16];
            BitConverter.GetBytes(64UL << 20).CopyTo(c, 0);   // en fazla 64 MB
            BitConverter.GetBytes(8UL << 20).CopyTo(c, 8);    // 8 MB adımlarla
            if (!DeviceIoControl(h, FSCTL_CREATE_USN_JOURNAL, c, c.Length, null, 0, out br, IntPtr.Zero)) return Marshal.GetLastWin32Error();
        }
        return ERROR_JOURNAL_NOT_ACTIVE;
    }
}

static class Sunucu
{
    const string BoruAdi = "WinlightServis";
    static readonly object gunlukKilidi = new object();
    static volatile bool durdu;

    public static void Gunluk(string s)
    {
        lock (gunlukKilidi)
        {
            try
            {
                // Günlük, yalnızca yöneticilerin yazabildiği kurulum klasöründe (Program Files) durur.
                string f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "servis.log");
                var fi = new FileInfo(f);
                if (fi.Exists && fi.Length > (1 << 20)) File.Delete(f);
                File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + Environment.NewLine);
            }
            catch { }
        }
    }

    public static void Baslat()
    {
        durdu = false;
        var t = new Thread(Dinle);
        t.IsBackground = true;
        t.Name = "boru";
        t.Start();
        Gunluk("başladı");
    }

    public static void Durdur()
    {
        durdu = true;
        Gunluk("durdu");
    }

    // Yalnızca bu bilgisayarda oturum açmış kullanıcılar (INTERACTIVE) bağlanabilir.
    static PipeSecurity Guvenlik()
    {
        var ps = new PipeSecurity();
        ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
        return ps;
    }

    static void Dinle()
    {
        while (!durdu)
        {
            NamedPipeServerStream p = null;
            try
            {
                p = new NamedPipeServerStream(BoruAdi, PipeDirection.InOut, 8, PipeTransmissionMode.Byte, PipeOptions.None, 1 << 16, 1 << 16, Guvenlik());
                p.WaitForConnection();
                NamedPipeServerStream baglanti = p;
                p = null;
                var t = new Thread(() => Hizmet(baglanti));
                t.IsBackground = true;
                t.Name = "istemci";
                t.Start();
            }
            catch (Exception e)
            {
                Gunluk("dinleme hatası: " + e.Message);
                if (p != null) p.Dispose();
                Thread.Sleep(1000);
            }
        }
    }

    public static List<char> Birimler()
    {
        var l = new List<char>();
        foreach (DriveInfo d in DriveInfo.GetDrives())
        {
            try
            {
                if (d.DriveType == DriveType.Fixed && d.IsReady && d.DriveFormat == "NTFS") l.Add(char.ToUpperInvariant(d.Name[0]));
            }
            catch { }
        }
        return l;
    }

    static void Hizmet(NamedPipeServerStream p)
    {
        var tutamaclar = new Dictionary<char, SafeFileHandle>();
        try
        {
            var r = new BinaryReader(p);
            var w = new BinaryWriter(p);
            byte[] buf = new byte[1 << 18];
            while (p.IsConnected)
            {
                byte komut;
                try { komut = r.ReadByte(); }
                catch (EndOfStreamException) { break; }
                if (komut == 1) Liste(w);
                else if (komut == 2) Tara(r, w, tutamaclar, buf);
                else if (komut == 3) Oku(r, w, tutamaclar, buf);
                else break;
                w.Flush();
            }
        }
        catch (IOException) { }
        catch (Exception e) { Gunluk("istemci hatası: " + e); }
        finally
        {
            foreach (SafeFileHandle h in tutamaclar.Values) h.Dispose();
            p.Dispose();
        }
    }

    static void Liste(BinaryWriter w)
    {
        List<char> l = Birimler();
        w.Write(l.Count);
        foreach (char c in l) w.Write((byte)c);
    }

    static SafeFileHandle Tutamac(char harf, Dictionary<char, SafeFileHandle> tutamaclar, out int hata)
    {
        hata = 0;
        SafeFileHandle h;
        if (tutamaclar.TryGetValue(harf, out h)) return h;
        if (!Birimler().Contains(harf)) { hata = 15; return null; }   // ERROR_INVALID_DRIVE
        h = Usn.Ac(harf, out hata);
        if (h.IsInvalid) { h.Dispose(); return null; }
        tutamaclar[harf] = h;
        return h;
    }

    static void Tara(BinaryReader r, BinaryWriter w, Dictionary<char, SafeFileHandle> tutamaclar, byte[] buf)
    {
        char harf = (char)r.ReadByte();
        int hata;
        SafeFileHandle h = Tutamac(harf, tutamaclar, out hata);
        ulong kimlik = 0;
        long ilk = 0, sonraki = 0;
        if (h != null) hata = Usn.Sorgula(h, out kimlik, out ilk, out sonraki);
        w.Write(hata);
        if (hata != 0) { Gunluk(harf + ": taranamadı, hata " + hata); return; }
        w.Write(kimlik);
        w.Write(ilk);
        w.Write(sonraki);
        // MFT_ENUM_DATA_V0: StartFileReferenceNumber = 0, LowUsn = 0, HighUsn = en büyük
        byte[] med = new byte[24];
        BitConverter.GetBytes(long.MaxValue).CopyTo(med, 16);
        var sw = Stopwatch.StartNew();
        long toplam = 0;
        while (true)
        {
            int br;
            if (!Usn.DeviceIoControl(h, Usn.FSCTL_ENUM_USN_DATA, med, med.Length, buf, buf.Length, out br, IntPtr.Zero))
            {
                int e = Marshal.GetLastWin32Error();
                if (e == Usn.ERROR_HANDLE_EOF) break;
                w.Write(-1);
                w.Write(e);
                Gunluk(harf + ": tarama hatası " + e);
                return;
            }
            if (br <= 8) break;
            w.Write(br);
            w.Write(buf, 0, br);
            toplam += br;
            Array.Copy(buf, 0, med, 0, 8);   // sonraki başlangıç kaydı
        }
        w.Write(0);
        Gunluk(harf + ": tarandı, " + (toplam >> 20) + " MB, " + sw.ElapsedMilliseconds + " ms");
    }

    static void Oku(BinaryReader r, BinaryWriter w, Dictionary<char, SafeFileHandle> tutamaclar, byte[] buf)
    {
        char harf = (char)r.ReadByte();
        long baslangic = r.ReadInt64();
        ulong kimlik = r.ReadUInt64();
        int hata;
        SafeFileHandle h = Tutamac(harf, tutamaclar, out hata);
        if (h == null) { w.Write(hata); return; }
        // READ_USN_JOURNAL_DATA_V0: StartUsn, ReasonMask (hepsi), ReturnOnlyOnClose 0, Timeout 0, BytesToWaitFor 0 (beklemeden), UsnJournalID
        byte[] rd = new byte[40];
        BitConverter.GetBytes(baslangic).CopyTo(rd, 0);
        BitConverter.GetBytes(0xFFFFFFFFu).CopyTo(rd, 8);
        BitConverter.GetBytes(kimlik).CopyTo(rd, 32);
        int br;
        if (!Usn.DeviceIoControl(h, Usn.FSCTL_READ_USN_JOURNAL, rd, rd.Length, buf, 1 << 16, out br, IntPtr.Zero))
        {
            w.Write(Marshal.GetLastWin32Error());
            return;
        }
        w.Write(0);
        w.Write(br);
        w.Write(buf, 0, br);
    }
}

class Servis : ServiceBase
{
    public Servis()
    {
        ServiceName = "WinlightIndeks";
        CanStop = true;
        CanShutdown = true;
    }
    protected override void OnStart(string[] args) { Sunucu.Baslat(); }
    protected override void OnStop() { Sunucu.Durdur(); }
    protected override void OnShutdown() { Sunucu.Durdur(); }
}

static class Program
{
    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--test") return Test();
        ServiceBase.Run(new Servis());
        return 0;
    }

    // Yönetici olarak: her birimi açıp kayıtları sayar (kurulumda sonuç dosyaya yazılır).
    static int Test()
    {
        foreach (char c in Sunucu.Birimler())
        {
            int hata;
            SafeFileHandle h = Usn.Ac(c, out hata);
            if (h.IsInvalid) { Console.WriteLine(c + ": açılamadı, hata " + hata); continue; }
            using (h)
            {
                ulong kimlik;
                long ilk, sonraki;
                hata = Usn.Sorgula(h, out kimlik, out ilk, out sonraki);
                if (hata != 0) { Console.WriteLine(c + ": günlük hatası " + hata); continue; }
                byte[] med = new byte[24];
                BitConverter.GetBytes(long.MaxValue).CopyTo(med, 16);
                byte[] buf = new byte[1 << 18];
                long sayi = 0, klasor = 0;
                var sw = Stopwatch.StartNew();
                while (true)
                {
                    int br;
                    if (!Usn.DeviceIoControl(h, Usn.FSCTL_ENUM_USN_DATA, med, med.Length, buf, buf.Length, out br, IntPtr.Zero))
                    {
                        int e = Marshal.GetLastWin32Error();
                        if (e != Usn.ERROR_HANDLE_EOF) Console.WriteLine(c + ": tarama hatası " + e);
                        break;
                    }
                    if (br <= 8) break;
                    int off = 8;
                    while (off + 60 <= br)
                    {
                        int uz = BitConverter.ToInt32(buf, off);
                        if (uz < 60) break;
                        sayi++;
                        if ((BitConverter.ToUInt32(buf, off + 52) & 0x10) != 0) klasor++;
                        off += uz;
                    }
                    Array.Copy(buf, 0, med, 0, 8);
                }
                Console.WriteLine(c + ": " + sayi + " kayıt (" + klasor + " klasör), " + sw.ElapsedMilliseconds + " ms; günlük " + kimlik.ToString("X") + ", ilk " + ilk + ", sonraki " + sonraki);
            }
        }
        return 0;
    }
}
