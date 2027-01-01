using System;

namespace Win7Note
{
    // Entry point for the self-test exe. The tests themselves live in SelfTests.cs
    // and exercise the app through its internals (see InternalsVisibleTo in Win7Note.csproj).
    internal static class SelfTestsProgram
    {
        [STAThread]
        static int Main(string[] args)
        {
            string logPath = args != null && args.Length > 0
                ? args[0]
                : Environment.GetEnvironmentVariable("WIN7NOTE_TEST_LOG");
            return SelfTests.Run(logPath) ? 0 : 1;
        }
    }
}
