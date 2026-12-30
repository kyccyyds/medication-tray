using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace MedicationTray
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool exitRequested = Array.IndexOf(args, "--exit") >= 0;
            try
            {
                string overrideDirectory = Environment.GetEnvironmentVariable("MEDICATION_TRAY_DATA_DIR");
                bool useWindowsStartup = string.IsNullOrWhiteSpace(overrideDirectory);
                string dataDirectory = useWindowsStartup
                    ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "MedicationTray")
                    : Path.GetFullPath(overrideDirectory);
                string instanceName = GetInstanceName(dataDirectory);

                if (exitRequested)
                    return RequestExit(instanceName);

                using (var activation = new EventWaitHandle(false, EventResetMode.AutoReset, instanceName + ".Open"))
                using (var exit = new EventWaitHandle(false, EventResetMode.AutoReset, instanceName + ".Exit"))
                using (var instance = new Mutex(false, instanceName + ".Instance"))
                {
                    if (!TryAcquire(instance))
                    {
                        activation.Set();
                        return 0;
                    }

                    try
                    {
                        var tracker = new Tracker(dataDirectory);
                        var startup = new StartupPreferences(dataDirectory, Application.ExecutablePath, useWindowsStartup);
                        bool openOnLaunch = Array.IndexOf(args, "--show") >= 0;
                        using (var host = new TrayHost(tracker, startup, activation, exit, openOnLaunch))
                            Application.Run(host);
                        return 0;
                    }
                    finally
                    {
                        instance.ReleaseMutex();
                    }
                }
            }
            catch (Exception error)
            {
                if (!exitRequested)
                    MessageBox.Show("吃药记录无法启动。\r\n\r\n" + error.Message, "吃药记录",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        private static int RequestExit(string instanceName)
        {
            Mutex instance;
            if (!Mutex.TryOpenExisting(instanceName + ".Instance", out instance))
                return 0;

            using (instance)
            {
                if (!TryAcquire(instance))
                {
                    EventWaitHandle exit;
                    if (!EventWaitHandle.TryOpenExisting(instanceName + ".Exit", out exit))
                        return 2;

                    using (exit)
                        exit.Set();
                    if (!TryAcquire(instance, 5000))
                        return 3;
                }

                instance.ReleaseMutex();
                return 0;
            }
        }

        private static bool TryAcquire(Mutex instance, int milliseconds = 0)
        {
            try
            {
                return instance.WaitOne(milliseconds);
            }
            catch (AbandonedMutexException)
            {
                return true;
            }
        }

        private static string GetInstanceName(string directory)
        {
            string normalized = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar).ToUpperInvariant();
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(normalized));
                return @"Local\MedicationTray." + BitConverter.ToString(hash, 0, 16).Replace("-", "");
            }
        }
    }
}
