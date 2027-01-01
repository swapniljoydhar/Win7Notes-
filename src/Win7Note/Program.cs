using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Win7Note
{
    internal static class Program
    {
        internal static Func<bool> EmergencySave;
        internal static bool SuppressStartupRegistration;
        internal static bool SuppressTray;

        const string ActivateEventName = "Local\\Win7Note-Activate";
        const string OpenFilesPipeName = "Win7Note.OpenFiles";

        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            if (args != null && args.Length > 0 && args[0] == "--self-test")
            {
                MessageBox.Show(
                    "Self-tests now live in their own project: build the solution and run tests\\Win7Note.SelfTests\\Win7Note.SelfTests.exe.",
                    "Win7Note", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try { SetProcessDPIAware(); } catch { }
            bool startInTray = false;
            string dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Win7Note");
            var files = new List<string>();
            for (int i = 0; args != null && i < args.Length; i++)
            {
                if (args[i] == "--data-dir" && i + 1 < args.Length) dataDirectory = args[++i];
                else if (args[i] == "--tray") startInTray = true;
                else if (!args[i].StartsWith("--")) files.Add(args[i]);
            }
            bool createdNew;
            using (var instance = new Mutex(true, "Local\\Win7Note-SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    // Second-instance launch: hand any files to the resident instance
                    // (e.g. double-clicking a .md file while Win7Note is already running),
                    // then ask it to show itself.
                    if (files.Count > 0) SendFilesToResident(files);
                    try
                    {
                        using (var activation = EventWaitHandle.OpenExisting(ActivateEventName))
                            activation.Set();
                    }
                    catch { }
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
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
                EventWaitHandle activationEvent = null;
                RegisteredWaitHandle activationWait = null;
                NoteWindow window = null;
                try
                {
                    activationEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
                    window = new NoteWindow(dataDirectory, files.ToArray(), startInTray);
                    activationWait = ThreadPool.RegisterWaitForSingleObject(activationEvent,
                        delegate(object state, bool timedOut)
                        {
                            try
                            {
                                if (!window.IsDisposed && window.IsHandleCreated)
                                    window.BeginInvoke((MethodInvoker)delegate { window.ShowMainWindow(); });
                            }
                            catch { }
                        }, null, Timeout.Infinite, false);
                    var pipeThread = new Thread(new ThreadStart(delegate { ServeOpenFilesPipe(window); }));
                    pipeThread.IsBackground = true;
                    pipeThread.Name = "Win7Note-OpenFilesPipe";
                    pipeThread.Start();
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

        static void SendFilesToResident(List<string> files)
        {
            try
            {
                using (var client = new NamedPipeClientStream(".", OpenFilesPipeName, PipeDirection.Out))
                {
                    client.Connect(2000);
                    using (var writer = new StreamWriter(client, new UTF8Encoding(false), 1024, true))
                    {
                        foreach (string file in files) writer.WriteLine(file);
                        writer.Flush();
                    }
                }
            }
            catch { }
        }

        // Runs for the life of the resident instance: each connection carries one file path
        // per line from a later launch, and each path is opened on the UI thread.
        static void ServeOpenFilesPipe(NoteWindow window)
        {
            while (true)
            {
                try
                {
                    using (var server = new NamedPipeServerStream(OpenFilesPipeName, PipeDirection.In, 1))
                    {
                        server.WaitForConnection();
                        using (var reader = new StreamReader(server, new UTF8Encoding(false)))
                        {
                            string line;
                            while ((line = reader.ReadLine()) != null)
                            {
                                string path = line.Trim();
                                if (path.Length == 0) continue;
                                string captured = path;
                                try
                                {
                                    if (!window.IsDisposed && window.IsHandleCreated)
                                        window.BeginInvoke((MethodInvoker)delegate { window.OpenFileFromCommandLine(captured); });
                                }
                                catch { }
                            }
                        }
                    }
                }
                catch
                {
                    // A broken connection must not kill the pipe server for good:
                    // keep serving later launches until the window itself is gone.
                    if (window.IsDisposed) return;
                    Thread.Sleep(100);
                }
            }
        }
    }
}
