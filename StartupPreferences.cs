using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace MedicationTray
{
    internal sealed class StartupPreferences
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "MedicationTray";
        private const int RunCommandLimit = 260;

        private readonly object sync = new object();
        private readonly string preferencePath;
        private readonly string startupCommand;
        private readonly bool useWindowsStartup;
        private bool? savedChoice;

        public StartupPreferences(string dataDirectory, string executablePath, bool useWindowsStartup = true)
        {
            if (string.IsNullOrWhiteSpace(dataDirectory))
            {
                throw new ArgumentException("请指定开机启动设置的保存目录。");
            }

            if (string.IsNullOrWhiteSpace(executablePath))
            {
                throw new ArgumentException("请指定吃药记录程序的位置。");
            }

            string fullExecutablePath = Path.GetFullPath(executablePath);
            if (fullExecutablePath.IndexOf('"') >= 0)
            {
                throw new ArgumentException("吃药记录程序的路径中不能有引号。");
            }

            this.useWindowsStartup = useWindowsStartup;
            preferencePath = Path.Combine(Path.GetFullPath(dataDirectory), "startup-preference.txt");
            startupCommand = "\"" + fullExecutablePath + "\"";
            savedChoice = ReadPreference();
        }

        public bool NeedsSetup
        {
            get
            {
                lock (sync)
                {
                    return !savedChoice.HasValue;
                }
            }
        }

        public bool StartsWithWindows
        {
            get
            {
                lock (sync)
                {
                    if (!useWindowsStartup)
                    {
                        return savedChoice.GetValueOrDefault();
                    }

                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath))
                    {
                        return key != null && IsCurrentCommand(ReadRunValue(key));
                    }
                }
            }
        }

        public void SetStartWithWindows(bool enabled)
        {
            if (useWindowsStartup && enabled && startupCommand.Length > RunCommandLimit)
            {
                throw new ArgumentException("程序路径太长，Windows 无法把它加入开机启动。");
            }

            lock (sync)
            {
                string tempPath = preferencePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(preferencePath));
                    using (FileStream stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        stream.WriteByte(enabled ? (byte)'1' : (byte)'0');
                        stream.Flush(true);
                    }

                    if (useWindowsStartup)
                    {
                        CommitWindowsPreference(tempPath, enabled);
                    }
                    else
                    {
                        CommitPreferenceFile(tempPath);
                    }

                    savedChoice = enabled;
                }
                catch (UnauthorizedAccessException error)
                {
                    throw new IOException("保存开机启动设置失败。请检查当前账户的访问权限。", error);
                }
                catch (SecurityException error)
                {
                    throw new IOException("Windows 拒绝修改当前账户的开机启动设置。", error);
                }
                finally
                {
                    try
                    {
                        File.Delete(tempPath);
                    }
                    catch (IOException)
                    {
                        // Preserve the original error if the temporary file cannot be removed.
                    }
                    catch (UnauthorizedAccessException)
                    {
                        // Preserve the original error if the temporary file cannot be removed.
                    }
                }
            }
        }

        private bool? ReadPreference()
        {
            string value;
            try
            {
                value = File.ReadAllText(preferencePath).Trim();
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }

            if (value == "1") return true;
            if (value == "0") return false;
            throw new InvalidDataException("开机启动设置文件的内容无效：" + preferencePath);
        }

        private void CommitWindowsPreference(string tempPath, bool enabled)
        {
            using (RegistryKey key = enabled
                ? Registry.CurrentUser.CreateSubKey(RunKeyPath)
                : Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
            {
                if (key == null)
                {
                    if (enabled)
                    {
                        throw new IOException("无法打开当前账户的开机启动注册表项。");
                    }

                    CommitPreferenceFile(tempPath);
                    return;
                }

                object previous = ReadRunValue(key);
                if (enabled ? IsCurrentCommand(previous) : previous == null)
                {
                    CommitPreferenceFile(tempPath);
                    return;
                }

                RegistryValueKind previousKind = previous == null ? RegistryValueKind.None : key.GetValueKind(RunValueName);
                WriteRunValue(key, enabled ? startupCommand : null, RegistryValueKind.String);
                try
                {
                    CommitPreferenceFile(tempPath);
                }
                catch (Exception writeError)
                {
                    try
                    {
                        WriteRunValue(key, previous, previousKind);
                    }
                    catch (Exception restoreError)
                    {
                        throw new IOException("开机启动设置未能保存，Windows 启动项也未能还原。",
                            new AggregateException(writeError, restoreError));
                    }

                    throw;
                }
            }
        }

        private void CommitPreferenceFile(string tempPath)
        {
            if (File.Exists(preferencePath))
            {
                File.Replace(tempPath, preferencePath, null);
            }
            else
            {
                File.Move(tempPath, preferencePath);
            }
        }

        private bool IsCurrentCommand(object value)
        {
            return string.Equals(value as string, startupCommand, StringComparison.OrdinalIgnoreCase);
        }

        private static object ReadRunValue(RegistryKey key)
        {
            return key.GetValue(RunValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }

        private static void WriteRunValue(RegistryKey key, object value, RegistryValueKind kind)
        {
            if (value == null)
            {
                key.DeleteValue(RunValueName, false);
            }
            else
            {
                key.SetValue(RunValueName, value, kind);
            }
        }
    }
}
