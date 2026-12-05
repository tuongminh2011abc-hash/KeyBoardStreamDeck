using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace KeyboardStreamDeck
{
    /// <summary>
    /// Service quản lý cấu hình tự khởi động cùng Windows thông qua Windows Task Scheduler.
    /// Dùng Task Scheduler với RunLevel=HighestAvailable để ứng dụng có quyền Administrator
    /// tự khởi động cùng Windows mà không bị UAC chặn như Registry Run key.
    /// </summary>
    public static class AutoStartService
    {
        private const string TASK_NAME     = "KeyboardStreamDeck";
        private const string RUN_REG_PATH  = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

        public static string GetExePath()
        {
            using var proc = Process.GetCurrentProcess();
            return proc.MainModule?.FileName ?? Environment.ProcessPath ?? string.Empty;
        }

        public static bool IsAutoStartEnabled()
        {
            try
            {
                int exitCode = RunSchtasks($"/Query /TN \"{TASK_NAME}\"", out _);
                return exitCode == 0;
            }
            catch
            {
                return false;
            }
        }

        public static bool SetAutoStart(bool enable, out string? errorMessage)
        {
            errorMessage = null;
            try
            {
                // Dọn sạch khóa Registry Run cũ (nếu có) để tránh xung đột hoặc bị Windows chặn ngầm
                CleanupLegacyRegistryRunKey();

                if (enable)
                {
                    string exePath = GetExePath();
                    if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
                    {
                        errorMessage = "Executable path not found.";
                        return false;
                    }

                    string workDir = Path.GetDirectoryName(exePath) ?? AppDomain.CurrentDomain.BaseDirectory;
                    string userId  = WindowsIdentity.GetCurrent().Name;

                    string xml = BuildTaskXml(exePath, workDir, userId);
                    string tempXmlPath = Path.Combine(Path.GetTempPath(), $"KeyboardStreamDeck_Task_{Guid.NewGuid():N}.xml");

                    try
                    {
                        File.WriteAllText(tempXmlPath, xml, Encoding.Unicode);
                        int exitCode = RunSchtasks($"/Create /TN \"{TASK_NAME}\" /XML \"{tempXmlPath}\" /F", out string output);
                        if (exitCode != 0)
                        {
                            errorMessage = string.IsNullOrWhiteSpace(output)
                                ? $"schtasks exited with code {exitCode}"
                                : output.Trim();
                            return false;
                        }
                    }
                    finally
                    {
                        try { if (File.Exists(tempXmlPath)) File.Delete(tempXmlPath); } catch { }
                    }
                }
                else
                {
                    int exitCode = RunSchtasks($"/Delete /TN \"{TASK_NAME}\" /F", out string output);
                    // Nếu task không tồn tại sẵn thì vẫn coi là tắt thành công
                    if (exitCode != 0 && IsAutoStartEnabled())
                    {
                        errorMessage = string.IsNullOrWhiteSpace(output)
                            ? $"schtasks exited with code {exitCode}"
                            : output.Trim();
                        return false;
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        private static string BuildTaskXml(string exePath, string workDir, string userId)
        {
            string escapedExe     = SecurityElement.Escape(exePath) ?? exePath;
            string escapedWorkDir = SecurityElement.Escape(workDir) ?? workDir;
            string escapedUserId  = SecurityElement.Escape(userId)  ?? userId;

            return $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo>
    <Description>Auto-start KeyboardStreamDeck with Administrator privileges</Description>
  </RegistrationInfo>
  <Triggers>
    <LogonTrigger>
      <Enabled>true</Enabled>
      <UserId>{escapedUserId}</UserId>
    </LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id=""Author"">
      <UserId>{escapedUserId}</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>HighestAvailable</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>false</AllowHardTerminate>
    <StartWhenAvailable>true</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <IdleSettings>
      <StopOnIdleEnd>false</StopOnIdleEnd>
      <RestartOnIdle>false</RestartOnIdle>
    </IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>7</Priority>
  </Settings>
  <Actions Context=""Author"">
    <Exec>
      <Command>{escapedExe}</Command>
      <WorkingDirectory>{escapedWorkDir}</WorkingDirectory>
    </Exec>
  </Actions>
</Task>";
        }

        private static int RunSchtasks(string arguments, out string output)
        {
            var psi = new ProcessStartInfo
            {
                FileName               = "schtasks.exe",
                Arguments              = arguments,
                UseShellExecute        = false,
                CreateNoWindow         = true,
                RedirectStandardOutput = true,
                RedirectStandardError  = true
            };

            using var proc = Process.Start(psi);
            if (proc == null)
            {
                output = "Failed to start schtasks.exe";
                return -1;
            }

            string stdOut = proc.StandardOutput.ReadToEnd();
            string stdErr = proc.StandardError.ReadToEnd();
            proc.WaitForExit(5000);

            output = string.IsNullOrWhiteSpace(stdErr) ? stdOut : $"{stdOut}\n{stdErr}";
            return proc.ExitCode;
        }

        private static void CleanupLegacyRegistryRunKey()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RUN_REG_PATH, true);
                key?.DeleteValue(TASK_NAME, false);
            }
            catch
            {
                // Ignore if key cannot be opened or doesn't exist
            }
        }
    }
}
