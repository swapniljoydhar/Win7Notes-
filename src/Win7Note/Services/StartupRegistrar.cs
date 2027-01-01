using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Win7Note
{
    // Persists the exe in HKCU ...\CurrentVersion\Run so the app boots silently into the tray.
    public static class StartupRegistrar
    {
        const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        const string ValueName = "Win7Note";

        public static string CommandFor(string exePath)
        {
            return CommandFor(exePath, null);
        }

        public static string CommandFor(string exePath, string dataDirectory)
        {
            string command = "\"" + exePath + "\" --tray";
            if (!string.IsNullOrWhiteSpace(dataDirectory)) command += " --data-dir \"" + dataDirectory + "\"";
            return command;
        }

        public static bool IsEnabled()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, false))
                    return key != null && key.GetValue(ValueName) != null;
            }
            catch { return false; }
        }

        public static void Enable(string exePath)
        {
            Enable(exePath, null);
        }

        public static void Enable(string exePath, string dataDirectory)
        {
            using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                key.SetValue(ValueName, CommandFor(exePath, dataDirectory));
        }

        public static bool Disable()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
                    if (key != null && key.GetValue(ValueName) != null) key.DeleteValue(ValueName);
                return true;
            }
            catch { return false; }
        }
    }
}
