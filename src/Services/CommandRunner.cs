using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Net32.Services
{
    public class CommandResult
    {
        public int ExitCode { get; set; }
        public string StdOut { get; set; }
        public string StdErr { get; set; }
        public bool Success { get { return ExitCode == 0; } }
    }

    public static class CommandRunner
    {
        public static CommandResult Run(string fileName, string arguments, int timeoutMs)
        {
            CommandResult result = new CommandResult();
            result.ExitCode = -1;
            result.StdOut = "";
            result.StdErr = "";

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = fileName;
                psi.Arguments = arguments;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;

                using (Process proc = new Process())
                {
                    proc.StartInfo = psi;
                    StringBuilder outBuilder = new StringBuilder();
                    StringBuilder errBuilder = new StringBuilder();

                    proc.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) outBuilder.AppendLine(e.Data);
                    };
                    proc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) errBuilder.AppendLine(e.Data);
                    };

                    proc.Start();
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();

                    if (!proc.WaitForExit(timeoutMs))
                    {
                        try { proc.Kill(); } catch { }
                        result.ExitCode = -2;
                        result.StdErr = "زمان اجرای دستور به پایان رسید (Timeout).";
                        return result;
                    }

                    proc.WaitForExit();
                    result.ExitCode = proc.ExitCode;
                    result.StdOut = outBuilder.ToString().Trim();
                    result.StdErr = errBuilder.ToString().Trim();
                }
            }
            catch (Exception ex)
            {
                result.ExitCode = -1;
                result.StdErr = ex.Message;
            }

            return result;
        }

        public static CommandResult Run(string fileName, string arguments)
        {
            return Run(fileName, arguments, 15000);
        }

        public static CommandResult RunCmd(string command)
        {
            return Run("cmd.exe", "/c " + command, 20000);
        }

        public static void Log(string message)
        {
            try
            {
                string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}{2}", DateTime.Now, message, Environment.NewLine);
                File.AppendAllText(AppInfo.LogFilePath, line, Encoding.UTF8);
            }
            catch
            {
                // Ignore logging errors
            }
        }
    }
}
