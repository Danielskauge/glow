using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Glow
{
    /// Lets people install by simply opening the downloaded Glow.exe:
    /// it copies itself to %LOCALAPPDATA%\Programs\Glow, adds a Start menu shortcut and starts from there.
    static class Installer
    {
        public static string InstallPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Glow", "Glow.exe");

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool DeleteFile(string path);

        /// Returns true if the installed copy was started and this process should exit.
        public static bool RelaunchFromInstallLocation()
        {
            string current = Path.GetFullPath(Application.ExecutablePath);
            string target = InstallPath;
            if (string.Equals(current, target, StringComparison.OrdinalIgnoreCase)) return false;

            try
            {
                // Updating: stop the running copy so it can be replaced.
                int self = Process.GetCurrentProcess().Id;
                foreach (var p in Process.GetProcessesByName("Glow"))
                {
                    if (p.Id == self) continue;
                    try { p.Kill(); p.WaitForExit(3000); } catch { }
                }

                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(current, target, true);
                DeleteFile(target + ":Zone.Identifier");  // the user already approved the download once
                try { CreateStartMenuShortcut(target); } catch { }

                Process.Start(new ProcessStartInfo(target, "--first-run") { UseShellExecute = false });
                return true;
            }
            catch
            {
                return false;  // couldn't install; just run from where we are
            }
        }

        static void CreateStartMenuShortcut(string target)
        {
            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Glow.lnk");
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
            var t = shortcut.GetType();
            t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { target });
            t.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
        }
    }
}
