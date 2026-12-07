using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

namespace BlinkkShell
{
    internal static class ShellHandles
    {
        public static string ProcessCommand(string commandLine)
        {
            if (string.IsNullOrWhiteSpace(commandLine))
                return "Empty command.";

            string[] parts = commandLine.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            string command = parts[0].ToLowerInvariant();
            string args = parts.Length > 1 ? parts[1] : string.Empty;

            return command switch
            {
                "help" => GetHelpText(),
                "this" => GetShellInfo(),
                "whoami" => GetWhoAmIInfo(),
                "cmdmsg" => ShowConsoleMessage(args),
                "msg" => ShowMessageBox(args),
                "ping" => "Pong!",
                "procs" => GetProcessList(),
                "kill" => KillProcess(args),
                "shelluptime" => $"Shell Uptime: {DateTime.Now - Process.GetCurrentProcess().StartTime}",
                "start" => StartProcess(args),
                "sysinfo" => GetSystemInfo(),
                "time" => GetLocalTime(),
                "uptime" => $"System Uptime: {TimeSpan.FromMilliseconds(Environment.TickCount64)}",
                _ => $"Unknown command: '{command}'. Type 'help' to see the available commands."
            };
        }

        private static string GetHelpText()
        {
            return """
                BlinkkShell commands
                ====================
                  help           Show this command list.
                  this           Show BlinkkShell server and process details.
                  sysinfo        Show operating system and runtime details.
                  whoami         Show the server account and administrator status.
                  uptime         Show how long the computer has been running.
                  shelluptime    Show how long the BlinkkShell process has been running.
                  time           Show the server's local date and time.
                  start <proc>   Start a new process on the server.
                  ping           Check that the server responds.
                  procs          Show a list of running processes on the server.
                  kill <pid>     Terminate a process by its ID.
                  cmdmsg <text>  Display a message on the server console.
                  msg <text>     Display a message on the server.
                  exit           Close this client session.

                Commands are case-insensitive.
                """;
        }

        private static string GetLocalTime()
        {
            return $"Local Date and Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
        }

        private static string GetProcessList()
        {
            Process[] processes = Process.GetProcesses();
            StringBuilder processList = new StringBuilder("Running Processes:\n==================\n");
            foreach (Process process in processes)
            {
                try
                {
                    processList.AppendLine($"  {process.ProcessName} (ID: {process.Id})");
                }
                catch
                {
                    // Ignore processes that cannot be accessed
                }
            }
            return processList.ToString();
        }

        private static string KillProcess(string processIdStr)
        {
            if (!int.TryParse(processIdStr, out int processId) || processId <= 0)
                return "Invalid process ID. Usage: kill <process_id>";

            try
            {
                using Process process = Process.GetProcessById(processId);

                string processName = process.ProcessName;

                process.Kill();
                process.WaitForExit();

                return $"Process {processName} (PID: {processId}) has been terminated.";
            }
            catch (ArgumentException)
            {
                return $"No process with ID {processId} was found.";
            }
            catch (InvalidOperationException ex)
            {
                return $"Process {processId} could not be terminated: {ex.Message}";
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                return $"Access denied or failed to terminate process {processId}: {ex.Message}";
            }
            catch (UnauthorizedAccessException ex)
            {
                return $"Access denied. The server account cannot terminate process {processId}: {ex.Message}";
            }
        }

        private static string GetShellInfo()
        {
            Process currentProcess = Process.GetCurrentProcess();
            return $"""
                BlinkkShell Channel
                =================
                  Version     : 1.3.0
                  Computer    : {Environment.MachineName}
                  Account     : {Environment.UserName}
                  Process ID  : {currentProcess.Id}
                """;
        }

        private static string GetSystemInfo()
        {
            return $"""
                System information
                ==================
                  {"Computer",-21}: {Environment.MachineName}
                  {"Operating system",-21}: {RuntimeInformation.OSDescription}
                  {"OS architecture",-21}: {RuntimeInformation.OSArchitecture}
                  {"Process architecture",-21}: {RuntimeInformation.ProcessArchitecture}
                  {"Logical processors",-21}: {Environment.ProcessorCount}
                  {".NET runtime",-21}: {RuntimeInformation.FrameworkDescription}
                """;
        }

        private static string GetWhoAmIInfo()
        {
            string username = Environment.UserName;
            if (OperatingSystem.IsWindows())
            {
                using WindowsIdentity identity = WindowsIdentity.GetCurrent();
                WindowsPrincipal principal = new WindowsPrincipal(identity);
                bool isAdmin = principal.IsInRole(WindowsBuiltInRole.Administrator);
                string adminStatus = isAdmin ? "YES (Administrator / Elevated)" : "NO (Standard User)";
                return $"Current User: {Environment.UserDomainName}\\{username}\nAdmin Mode: {adminStatus}";
            }

            bool isUnixRoot = OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()
                ? IsUnixRoot()
                : false;
            string unixAdminStatus = isUnixRoot ? "YES (Root / Elevated)" : "NO (Standard User)";
            return $"Current User: {username}\nAdmin Mode: {unixAdminStatus}";
        }

        [DllImport("libc", SetLastError = true)]
        private static extern uint geteuid();

        private static bool IsUnixRoot()
        {
            try
            {
                return geteuid() == 0;
            }
            catch (DllNotFoundException)
            {
                return string.Equals(Environment.UserName, "root", StringComparison.OrdinalIgnoreCase);
            }
        }

        private static string ShowConsoleMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return "Usage: consolemsg <message_text>";
            Console.WriteLine($"Remote message: {message}");
            return "Message displayed on server console.";
        }

        
        private static string ShowMessageBox(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return "Usage: msg <message_text>";

            try
            {
                ProcessStartInfo startInfo;

                if (OperatingSystem.IsWindows())
                {
                    string encodedMessage = Convert.ToBase64String(
                        Encoding.UTF8.GetBytes(message));

                    string script =
                        "$message = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('" +
                        encodedMessage +
                        "')); " +
                        "Add-Type -AssemblyName System.Windows.Forms; " +
                        "$form = New-Object System.Windows.Forms.Form; " +
                        "$form.TopMost = $true; " +
                        "[System.Windows.Forms.MessageBox]::Show($form, $message, " +
                        "'BlinkkShell Message', " +
                        "[System.Windows.Forms.MessageBoxButtons]::OK, " +
                        "[System.Windows.Forms.MessageBoxIcon]::Information); " +
                        "$form.Dispose();";

                    startInfo = new ProcessStartInfo
                    {
                        FileName = "powershell",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };

                    startInfo.ArgumentList.Add("-NoProfile");
                    startInfo.ArgumentList.Add("-EncodedCommand");
                    startInfo.ArgumentList.Add(
                        Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));
                }
                else if (OperatingSystem.IsLinux())
                {
                    if (TryStartLinuxMessage(message, out ProcessStartInfo linuxStartInfo))
                        startInfo = linuxStartInfo;
                    else
                        return "Failed to display the message: no supported Linux GUI utility (zenity, kdialog, or notify-send) was found.";
                }
                else if (OperatingSystem.IsMacOS())
                {
                    string escapedMessage = message
                        .Replace("\\", "\\\\")
                        .Replace("\"", "\\\"");

                    string script =
                        "display dialog \"" + escapedMessage +
                        "\" with title \"BlinkkShell Message\" " +
                        "buttons {\"OK\"} default button \"OK\" " +
                        "with icon note";

                    startInfo = new ProcessStartInfo
                    {
                        FileName = "osascript",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };

                    startInfo.ArgumentList.Add("-e");
                    startInfo.ArgumentList.Add(script);
                }
                else
                {
                    return "Unsupported operating system.";
                }

                using Process? process = Process.Start(startInfo);

                if (process == null)
                    return "Failed to start the message window.";

                process.WaitForExit();

                return process.ExitCode == 0
                    ? "Message displayed on screen."
                    : $"Message command failed (exit code: {process.ExitCode}).";
            }
            catch (Exception exception) when (
                exception is InvalidOperationException or
                System.ComponentModel.Win32Exception)
            {
                return $"Failed to display the message: {exception.Message}";
            }
        }

        private static bool TryStartLinuxMessage(string message, out ProcessStartInfo startInfo)
        {
            ProcessStartInfo zenity = new()
            {
                FileName = "zenity",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            zenity.ArgumentList.Add("--info");
            zenity.ArgumentList.Add("--title=BlinkkShell Message");
            zenity.ArgumentList.Add("--text=" + message);
            zenity.ArgumentList.Add("--no-wrap");

            if (CanStart(zenity))
            {
                startInfo = zenity;
                return true;
            }

            ProcessStartInfo kdialog = new()
            {
                FileName = "kdialog",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            kdialog.ArgumentList.Add("--title");
            kdialog.ArgumentList.Add("BlinkkShell Message");
            kdialog.ArgumentList.Add("--msgbox");
            kdialog.ArgumentList.Add(message);

            if (CanStart(kdialog))
            {
                startInfo = kdialog;
                return true;
            }

            ProcessStartInfo notifySend = new()
            {
                FileName = "notify-send",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            notifySend.ArgumentList.Add("BlinkkShell Message");
            notifySend.ArgumentList.Add(message);

            if (CanStart(notifySend))
            {
                startInfo = notifySend;
                return true;
            }

            startInfo = null!;
            return false;
        }

        private static bool CanStart(ProcessStartInfo startInfo)
        {
            string? path = Environment.GetEnvironmentVariable("PATH");
            if (string.IsNullOrWhiteSpace(path))
                return File.Exists(startInfo.FileName);

            foreach (string directory in path.Split(Path.PathSeparator))
            {
                if (string.IsNullOrWhiteSpace(directory))
                    continue;

                if (File.Exists(Path.Combine(directory.Trim(), startInfo.FileName)))
                    return true;
            }

            return false;
        }

        private static string StartProcess(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName))
                return "Usage: start <process>";

            try
            {
                ProcessStartInfo startInfo;

                if (OperatingSystem.IsWindows())
                {
                    startInfo = new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        CreateNoWindow = true,
                        UseShellExecute = false
                    };
                    startInfo.ArgumentList.Add("/C");
                    startInfo.ArgumentList.Add(processName);
                }
                else if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
                {
                    startInfo = new ProcessStartInfo
                    {
                        FileName = "/bin/sh",
                        CreateNoWindow = true,
                        UseShellExecute = false
                    };
                    startInfo.ArgumentList.Add("-c");
                    startInfo.ArgumentList.Add(processName);
                }
                else
                {
                    return "Unsupported operating system.";
                }

                using Process? process = Process.Start(startInfo);
                return process == null ? "Failed to start the process." : $"Process started with ID: {process.Id}";
            }
            catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                return $"Failed to start the process: {exception.Message}";
            }
        }
    }
}
