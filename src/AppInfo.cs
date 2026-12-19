using System;
using System.IO;
using System.Reflection;

[assembly: AssemblyTitle("Net32 - دستیار هوشمند شبکه محلی")]
[assembly: AssemblyDescription("نرم‌افزار جامع رفع مشکل شبکه محلی، اشتراک فایل، اشتراک اینترنت و ارتباط ویندوز 7 تا 11")]
[assembly: AssemblyCompany("separ32")]
[assembly: AssemblyProduct("Net32")]
[assembly: AssemblyCopyright("Copyright © 2026 separ32")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace Net32
{
    public static class AppInfo
    {
        public const string AppName = "Net32";
        public const string DisplayName = "Net32 | دستیار هوشمند شبکه محلی";
        public const string Version = "1.0.0";
        public const string GitHubOwner = "separ32";
        public const string GitHubRepo = "Net32";
        public const string GitHubRepoUrl = "https://github.com/separ32/Net32";
        public const string GitHubLatestReleaseApi = "https://api.github.com/repos/separ32/Net32/releases/latest";

        public const int DiscoveryUdpPort = 43232;
        public const int ControlTcpPort = 43233;
        public const int FileTransferTcpPort = 43234;

        public static string DataDirectory
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Net32");
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                return dir;
            }
        }

        public static string ConfigFilePath
        {
            get { return Path.Combine(DataDirectory, "config.json"); }
        }

        public static string BackupDirectory
        {
            get
            {
                string dir = Path.Combine(DataDirectory, "Backups");
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                return dir;
            }
        }

        public static string LogFilePath
        {
            get { return Path.Combine(DataDirectory, "net32.log"); }
        }
    }
}
