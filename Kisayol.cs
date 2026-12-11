// Win+Space kısayolu: alt düzey klavye kancası (ayrı iş parçacığında).
// Boşluk tuşu yutulur ve maske tuşu (0xE8) gönderilir; böylece Başlat menüsü açılmaz, dil de değişmez.
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Winlight
{
    static class Kisayol
    {
        static IntPtr kanca;
        static uint isParcacigi;
        static readonly KancaYordami yordam = Yordam;
        static bool boslukYutuldu;
        static Action tetik;

        public static void Baslat(Action tetikle)
        {
            tetik = tetikle;
            var t = new Thread(() =>
            {
                isParcacigi = Yerel.GetCurrentThreadId();
                kanca = Yerel.SetWindowsHookEx(13, yordam, Yerel.GetModuleHandle(null), 0);
                if (kanca == IntPtr.Zero) { Gunluk.Yaz("klavye kancası kurulamadı: " + Marshal.GetLastWin32Error()); return; }
                MSG m;
                while (Yerel.GetMessage(out m, IntPtr.Zero, 0, 0) > 0)
                {
                    Yerel.TranslateMessage(ref m);
                    Yerel.DispatchMessage(ref m);
                }
                Yerel.UnhookWindowsHookEx(kanca);
            });
            t.IsBackground = true;
            t.Name = "kisayol";
            t.Priority = ThreadPriority.Highest;
            t.Start();
        }

        public static void Durdur()
        {
            if (isParcacigi != 0) Yerel.PostThreadMessage(isParcacigi, 0x0012, IntPtr.Zero, IntPtr.Zero);
        }

        static bool Basili(int vk) { return (Yerel.GetAsyncKeyState(vk) & 0x8000) != 0; }

        static IntPtr Yordam(int kod, IntPtr wParam, IntPtr lParam)
        {
            if (kod >= 0)
            {
                var k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                if (k.vkCode == 0x20 && (k.flags & 0x10) == 0)   // gerçek boşluk tuşu
                {
                    int msg = wParam.ToInt32();
                    if (msg == 0x100 || msg == 0x104)
                    {
                        if (boslukYutuldu) return (IntPtr)1;   // basılı tutma tekrarları
                        if ((Basili(0x5B) || Basili(0x5C)) && !Basili(0x10) && !Basili(0x11) && !Basili(0x12))
                        {
                            boslukYutuldu = true;
                            MaskeGonder();
                            Action t = tetik;
                            if (t != null) t();
                            return (IntPtr)1;
                        }
                    }
                    else if (boslukYutuldu)
                    {
                        boslukYutuldu = false;
                        return (IntPtr)1;
                    }
                }
            }
            return Yerel.CallNextHookEx(kanca, kod, wParam, lParam);
        }

        static void MaskeGonder()
        {
            var g = new INPUT[2];
            g[0].type = 1;
            g[0].u.ki.wVk = 0xE8;
            g[1].type = 1;
            g[1].u.ki.wVk = 0xE8;
            g[1].u.ki.dwFlags = 2;
            Yerel.SendInput(2, g, Marshal.SizeOf(typeof(INPUT)));
        }
    }
}
