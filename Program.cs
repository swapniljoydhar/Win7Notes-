using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Win7Note
{
    internal static class Program
    {
        internal static Func<bool> EmergencySave;
        internal static bool SuppressStartupRegistration;
        internal static bool SuppressTray;

        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            if (args != null && args.Length > 0 && args[0] == "--self-test")
            {
                Environment.ExitCode = SelfTests.Run(Environment.GetEnvironmentVariable("WIN7NOTE_TEST_LOG")) ? 0 : 1;
                return;
            }
            try { SetProcessDPIAware(); } catch { }
            bool startInTray = false;
            string dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Win7Note");
            var files = new System.Collections.Generic.List<string>();
            for (int i = 0; args != null && i < args.Length; i++)
            {
                if (args[i] == "--data-dir" && i + 1 < args.Length) dataDirectory = args[++i];
                else if (args[i] == "--tray") startInTray = true;
                else if (!args[i].StartsWith("--")) files.Add(args[i]);
            }
            bool createdNew;
            using (System.Threading.Mutex instance = new System.Threading.Mutex(true, "Local\\Win7Note-SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    // Avro-style second-instance launch: ask the resident instance to restore itself.
                    try
                    {
                        using (var activation = System.Threading.EventWaitHandle.OpenExisting("Local\\Win7Note-Activate"))
                            activation.Set();
                    }
                    catch { }
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                bool saved = false;
                try { if (EmergencySave != null) saved = EmergencySave(); } catch { }
                if (saved)
                {
                    MessageBox.Show("Win7Note hit an unexpected error. Your open notes were saved to the recovery session.\n\n" + e.Exception.Message,
                        "Win7Note", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                else
                {
                    MessageBox.Show("Win7Note hit an unexpected error and FAILED to save your open notes.\n\n" + e.Exception.Message,
                        "Win7Note", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
                System.Threading.EventWaitHandle activationEvent = null;
                System.Threading.RegisteredWaitHandle activationWait = null;
                NoteWindow window = null;
                try
                {
                    activationEvent = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, "Local\\Win7Note-Activate");
                    window = new NoteWindow(dataDirectory, files.ToArray(), startInTray);
                    activationWait = System.Threading.ThreadPool.RegisterWaitForSingleObject(activationEvent,
                        delegate(object state, bool timedOut)
                        {
                            try
                            {
                                if (!window.IsDisposed && window.IsHandleCreated)
                                    window.BeginInvoke((MethodInvoker)delegate { window.ShowMainWindow(); });
                            }
                            catch { }
                        }, null, System.Threading.Timeout.Infinite, false);
                    Application.Run(window);
                }
                catch (Exception ex)
                {
                    try { File.WriteAllText(Path.Combine(dataDirectory, "startup-error.log"), ex.ToString()); } catch { }
                    throw;
                }
                finally
                {
                    if (activationWait != null) activationWait.Unregister(activationEvent);
                    if (activationEvent != null) activationEvent.Dispose();
                    if (window != null) window.Dispose();
                }
                EmergencySave = null;
            }
        }
    }
}
