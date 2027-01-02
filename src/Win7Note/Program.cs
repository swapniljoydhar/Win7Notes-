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
                    // The resident creates the activation event a moment after the
                    // mutex, so retry briefly instead of losing the request on a
                    // slow start (the pipe send above already polls for 2 s).
                    for (int attempt = 0; attempt < 10; attempt++)
                    {
                        try
                        {
                            using (var activation = EventWaitHandle.OpenExisting(ActivateEventName))
                                activation.Set();
                            break;
                        }
                        catch { Thread.Sleep(200); }
                    }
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
                OpenFilesPipeServer pipeServer = null;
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
                    pipeServer = new OpenFilesPipeServer(window);
                    pipeServer.Start();
                    Application.Run(window);
                }
                catch (Exception ex)
                {
                    try { File.WriteAllText(Path.Combine(dataDirectory, "startup-error.log"), ex.ToString()); } catch { }
                    throw;
                }
                finally
                {
                    // Stop the pipe server before the window goes away: no connection
                    // is accepted against a disposing window and the pipe name is
                    // released instead of lingering until process exit.
                    if (pipeServer != null) pipeServer.Stop();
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
        //
        // An overlong line is skipped to its newline and serving continues —
        // one junk line must not discard the legitimate files that follow it.
        // Null means true end-of-stream.
        internal static string ReadLimitedLine(TextReader reader)
        {
            while (true)
            {
                var sb = new StringBuilder();
                bool readAny = false;
                bool overflow = false;
                int c;
                while ((c = reader.Read()) >= 0)
                {
                    readAny = true;
                    if (c == '\n') break;
                    if (c == '\r') continue;
                    if (sb.Length >= MaxPipeLineLength) { overflow = true; continue; }
                    sb.Append((char)c);
                }
                if (!readAny) return null;
                if (!overflow) return sb.ToString();
                // overflow: line dropped, read the next one
            }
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

        // Serves the second-instance file handoff for the life of the resident
        // instance: each connection carries one file path per line from a later
        // launch, and each path is opened on the UI thread. Stop() unblocks the
        // waiting accept (by disposing the pending server stream) and joins the
        // thread, so teardown never leaves the pipe name bound or a connection
        // being accepted against a disposing window.
        sealed class OpenFilesPipeServer
        {
            readonly NoteWindow window;
            readonly Thread thread;
            readonly object gate = new object();
            volatile bool stopping;
            NamedPipeServerStream current;

            public OpenFilesPipeServer(NoteWindow window)
            {
                this.window = window;
                thread = new Thread(Serve);
                thread.IsBackground = true;
                thread.Name = "Win7Note-OpenFilesPipe";
            }

            public void Start() { thread.Start(); }

            public void Stop()
            {
                stopping = true;
                lock (gate)
                {
                    if (current != null)
                    {
                        try { current.Dispose(); } catch { }
                        current = null;
                    }
                }
                try { thread.Join(1000); } catch { }
            }

            void Serve()
            {
                while (!stopping)
                {
                    NamedPipeServerStream server = null;
                    try
                    {
                        PipeSecurity security = CreatePipeSecurity();
                        server = security != null
                            ? new NamedPipeServerStream(OpenFilesPipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.None, 4096, 4096, security)
                            : new NamedPipeServerStream(OpenFilesPipeName, PipeDirection.In, 1);
                        lock (gate)
                        {
                            if (stopping) { server = null; break; }
                            current = server;
                        }
                        server.WaitForConnection();
                        using (var reader = new StreamReader(server, new UTF8Encoding(false)))
                        {
                            string line;
                            int pathCount = 0;
                            while (!stopping && (line = ReadLimitedLine(reader)) != null && pathCount++ < MaxPipePathsPerConnection)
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
                    catch
                    {
                        // A broken or disposed connection must not kill the pipe
                        // server for good: keep serving later launches until
                        // Stop() is called or the window itself is gone.
                        if (stopping || window.IsDisposed) return;
                        Thread.Sleep(100);
                    }
                    finally
                    {
                        lock (gate) { current = null; }
                        if (server != null) { try { server.Dispose(); } catch { } }
                    }
                }
            }
        }
    }
}
