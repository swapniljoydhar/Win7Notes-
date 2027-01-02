using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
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

        // No SetProcessDPIAware() here on purpose: the embedded manifest
        // (Assets\Win7Note.exe.manifest) declares PerMonitorV2, so the process is
        // already DPI-aware at creation. The old runtime call was a contradictory
        // no-op — Windows refuses to re-mark an already-aware process.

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

        internal const int MaxPipeLineLength = 4096;
        internal const int MaxPipePathsPerConnection = 100;

        // A file path is never 4 KB, and a second instance never sends hundreds:
        // past either limit the connection is dropped instead of letting a local
        // process stream an endless "line" (unbounded ReadLine = slow OOM) or
        // flood the UI thread with BeginInvoke requests.
        internal static string ReadLimitedLine(TextReader reader)
        {
            var sb = new StringBuilder();
            bool readAny = false;
            int c;
            while ((c = reader.Read()) >= 0)
            {
                readAny = true;
                if (c == '\n') break;
                if (c == '\r') continue;
                sb.Append((char)c);
                if (sb.Length > MaxPipeLineLength) return null;
            }
            return readAny ? sb.ToString() : null;
        }

        // Only this user (plus SYSTEM) may hand files to the resident instance:
        // the default pipe ACL would let any other local account open files in
        // your editor or flood it. Null result = caller falls back to defaults.
        internal static PipeSecurity CreatePipeSecurity()
        {
            try
            {
                WindowsIdentity identity = WindowsIdentity.GetCurrent();
                if (identity == null || identity.User == null) return null;
                var security = new PipeSecurity();
                security.SetOwner(identity.User);
                security.AddAccessRule(new PipeAccessRule(identity.User, PipeAccessRights.FullControl, AccessControlType.Allow));
                var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
                security.AddAccessRule(new PipeAccessRule(system, PipeAccessRights.FullControl, AccessControlType.Allow));
                return security;
            }
            catch { return null; }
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
                    PipeSecurity security = CreatePipeSecurity();
                    using (var server = security != null
                        ? new NamedPipeServerStream(OpenFilesPipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.None, 4096, 4096, security)
                        : new NamedPipeServerStream(OpenFilesPipeName, PipeDirection.In, 1))
                    {
                        server.WaitForConnection();
                        using (var reader = new StreamReader(server, new UTF8Encoding(false)))
                        {
                            string line;
                            int pathCount = 0;
                            while ((line = ReadLimitedLine(reader)) != null && pathCount++ < MaxPipePathsPerConnection)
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
