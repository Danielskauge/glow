using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Glow
{
    /// User settings in HKCU\Software\Glow. Times are minutes since midnight.
    sealed class Settings
    {
        const string KeyPath = @"Software\Glow";
        public bool Enabled = true;
        public int FadeStart = 20 * 60;
        public int FullAt = 23 * 60;
        public int Morning = 7 * 60;
        public double Strength = 0.75;

        public static Settings Load()
        {
            var s = new Settings();
            using (var k = Registry.CurrentUser.OpenSubKey(KeyPath))
            {
                if (k == null) return s;
                s.Enabled = Convert.ToInt32(k.GetValue("Enabled", 1)) != 0;
                s.FadeStart = Convert.ToInt32(k.GetValue("FadeStart", s.FadeStart));
                s.FullAt = Convert.ToInt32(k.GetValue("FullAt", s.FullAt));
                s.Morning = Convert.ToInt32(k.GetValue("Morning", s.Morning));
                s.Strength = Convert.ToInt32(k.GetValue("Strength", 750)) / 1000.0;
            }
            return s;
        }

        public void Save()
        {
            using (var k = Registry.CurrentUser.CreateSubKey(KeyPath))
            {
                k.SetValue("Enabled", Enabled ? 1 : 0, RegistryValueKind.DWord);
                k.SetValue("FadeStart", FadeStart, RegistryValueKind.DWord);
                k.SetValue("FullAt", FullAt, RegistryValueKind.DWord);
                k.SetValue("Morning", Morning, RegistryValueKind.DWord);
                k.SetValue("Strength", (int)Math.Round(Strength * 1000), RegistryValueKind.DWord);
            }
        }
    }

    enum PhaseKind { Off, Fading, Full }

    /// The cycle: start → (fade) → full → (hold) → morning → (off) → start.
    static class Schedule
    {
        const double Day = 24 * 60;
        static double Wrap(double x) => ((x % Day) + Day) % Day;

        public static bool IsValid(Settings s) =>
            Wrap(s.FullAt - s.FadeStart) + Wrap(s.Morning - s.FullAt) < Day;

        public static PhaseKind Phase(DateTime now, Settings s, out double progress)
        {
            double fade = Wrap(s.FullAt - s.FadeStart);
            double hold = Wrap(s.Morning - s.FullAt);
            double since = Wrap(now.TimeOfDay.TotalMinutes - s.FadeStart);
            if (since < fade) { progress = since / fade; return PhaseKind.Fading; }
            if (since < fade + hold) { progress = 1; return PhaseKind.Full; }
            progress = 0;
            return PhaseKind.Off;
        }

        public static string Format(int minutes) =>
            DateTime.Today.AddMinutes(minutes).ToString("t", CultureInfo.CurrentCulture);
    }

    /// Same colour curve as the macOS app (Sources/Glow/Tint.swift).
    static class Tint
    {
        // level, kelvin, r, g, b
        static readonly double[][] Stops =
        {
            new[] { 0.00, 6500, 1, 1.000, 1.000 },
            new[] { 0.20, 4000, 1, 0.829, 0.648 },
            new[] { 0.40, 3000, 1, 0.720, 0.429 },
            new[] { 0.55, 2500, 1, 0.644, 0.288 },
            new[] { 0.70, 2000, 1, 0.544, 0.087 },
            new[] { 0.85, 1500, 1, 0.395, 0.000 },
            new[] { 1.00,    0, 1, 0.000, 0.000 },
        };

        static double Lerp(double level, int index)
        {
            double l = Math.Min(Math.Max(level, 0), 1);
            for (int i = 1; i < Stops.Length; i++)
            {
                if (l <= Stops[i][0])
                {
                    var a = Stops[i - 1];
                    var b = Stops[i];
                    double t = (l - a[0]) / (b[0] - a[0]);
                    return a[index] + (b[index] - a[index]) * t;
                }
            }
            return Stops[Stops.Length - 1][index];
        }

        public static (double r, double g, double b) Rgb(double level) => (Lerp(level, 2), Lerp(level, 3), Lerp(level, 4));

        public static string Label(double level)
        {
            if (level >= 0.95) return "Pure red";
            double k = Lerp(Math.Min(level, 0.85), 1);
            return "≈ " + (int)(Math.Round(k / 50) * 50) + " K";
        }
    }

    /// Tints every display by scaling its gamma ramp (the same technique f.lux uses).
    static class Gamma
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Ramp
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public ushort[] R;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public ushort[] G;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public ushort[] B;
        }

        [DllImport("gdi32.dll")] static extern bool SetDeviceGammaRamp(IntPtr hdc, ref Ramp ramp);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDC(string driver, string device, string output, IntPtr init);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);

        public static void Apply(double level)
        {
            var (r, g, b) = Tint.Rgb(level);
            foreach (var screen in Screen.AllScreens)
            {
                IntPtr dc = CreateDC("DISPLAY", screen.DeviceName, null, IntPtr.Zero);
                if (dc == IntPtr.Zero) continue;
                try
                {
                    if (Set(dc, r, g, b, 1)) continue;
                    // Windows refused the ramp (its default limit on strong tints):
                    // apply the strongest version of this tint that it accepts.
                    double lo = 0, hi = 1;
                    for (int i = 0; i < 8; i++)
                    {
                        double mid = (lo + hi) / 2;
                        if (Set(dc, r, g, b, mid)) lo = mid; else hi = mid;
                    }
                    Set(dc, r, g, b, lo);
                }
                finally { DeleteDC(dc); }
            }
        }

        static bool Set(IntPtr dc, double r, double g, double b, double amount)
        {
            double mr = 1 - amount * (1 - r), mg = 1 - amount * (1 - g), mb = 1 - amount * (1 - b);
            var ramp = new Ramp { R = new ushort[256], G = new ushort[256], B = new ushort[256] };
            for (int i = 0; i < 256; i++)
            {
                double v = i * 257;
                ramp.R[i] = (ushort)(v * mr);
                ramp.G[i] = (ushort)(v * mg);
                ramp.B[i] = (ushort)(v * mb);
            }
            return SetDeviceGammaRamp(dc, ref ramp);
        }

        const string IcmKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM";

        /// Windows only allows strong tints (deep red) once GdiIcmGammaRange = 256.
        public static bool DeepRedUnlocked
        {
            get
            {
                using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var k = hklm.OpenSubKey(IcmKey))
                    return k != null && Convert.ToInt32(k.GetValue("GdiIcmGammaRange", 0)) == 256;
            }
        }

        /// Asks for admin permission and sets the key. Returns false if the user said no.
        public static bool UnlockDeepRed()
        {
            try
            {
                var psi = new ProcessStartInfo("reg.exe",
                    "add \"HKLM\\" + IcmKey + "\" /v GdiIcmGammaRange /t REG_DWORD /d 256 /f /reg:64")
                {
                    Verb = "runas",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                };
                using (var p = Process.Start(psi))
                {
                    p.WaitForExit();
                    return p.ExitCode == 0;
                }
            }
            catch (Win32Exception) { return false; }  // UAC prompt declined
        }
    }

    static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static bool Enabled
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k?.GetValue("Glow") != null;
            }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) k.SetValue("Glow", "\"" + Application.ExecutablePath + "\"");
                    else k.DeleteValue("Glow", false);
                }
            }
        }
    }
}
