using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text;

namespace FlClashKillSwitch
{
    public static class StartupManager
    {
        public const string TaskName = "FlClashKillSwitch";

        public static bool IsEnabled()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = "/Query /TN \"" + TaskName + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    p.WaitForExit(5000);
                    return p.ExitCode == 0;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void Enable(string exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                throw new FileNotFoundException("找不到可执行文件: " + exePath);

            string workDir = Path.GetDirectoryName(exePath) ?? AppDomain.CurrentDomain.BaseDirectory;
            string escapedExe = SecurityElement.Escape(exePath);
            string escapedDir = SecurityElement.Escape(workDir);

            string xml = "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                         "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                         "  <RegistrationInfo>\r\n" +
                         "    <Description>FlClash Kill Switch tray utility (elevated logon autostart)</Description>\r\n" +
                         "  </RegistrationInfo>\r\n" +
                         "  <Triggers>\r\n" +
                         "    <LogonTrigger>\r\n" +
                         "      <Enabled>true</Enabled>\r\n" +
                         "    </LogonTrigger>\r\n" +
                         "  </Triggers>\r\n" +
                         "  <Principals>\r\n" +
                         "    <Principal id=\"Author\">\r\n" +
                         "      <LogonType>InteractiveToken</LogonType>\r\n" +
                         "      <RunLevel>HighestAvailable</RunLevel>\r\n" +
                         "    </Principal>\r\n" +
                         "  </Principals>\r\n" +
                         "  <Settings>\r\n" +
                         "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                         "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                         "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                         "    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
                         "    <StartWhenAvailable>true</StartWhenAvailable>\r\n" +
                         "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
                         "    <IdleSettings>\r\n" +
                         "      <StopOnIdleEnd>false</StopOnIdleEnd>\r\n" +
                         "      <RestartOnIdle>false</RestartOnIdle>\r\n" +
                         "    </IdleSettings>\r\n" +
                         "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                         "    <Enabled>true</Enabled>\r\n" +
                         "    <Hidden>false</Hidden>\r\n" +
                         "    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n" +
                         "    <WakeToRun>false</WakeToRun>\r\n" +
                         "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                         "    <Priority>7</Priority>\r\n" +
                         "  </Settings>\r\n" +
                         "  <Actions Context=\"Author\">\r\n" +
                         "    <Exec>\r\n" +
                         "      <Command>" + escapedExe + "</Command>\r\n" +
                         "      <WorkingDirectory>" + escapedDir + "</WorkingDirectory>\r\n" +
                         "    </Exec>\r\n" +
                         "  </Actions>\r\n" +
                         "</Task>";

            string tempXml = Path.Combine(Path.GetTempPath(), "FlClashKillSwitch_Task_" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                File.WriteAllText(tempXml, xml, Encoding.Unicode);
                var psi = new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = "/Create /TN \"" + TaskName + "\" /XML \"" + tempXml + "\" /F",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit(10000);
                    if (p.ExitCode != 0)
                        throw new InvalidOperationException("创建开机计划任务失败: " + (stderr + " " + stdout).Trim());
                }
            }
            finally
            {
                try { if (File.Exists(tempXml)) File.Delete(tempXml); } catch { }
            }
        }

        public static void Disable()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = "/Delete /TN \"" + TaskName + "\" /F",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    p.WaitForExit(10000);
                }
            }
            catch
            {
                // Ignore if task does not exist or schtasks failed
            }
        }
    }
}
