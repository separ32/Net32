using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Net32.Models;

namespace Net32.Services
{
    public static class UpdateService
    {
        public static void EnsureTls12()
        {
            try
            {
                // 3072 = SecurityProtocolType.Tls12 (works even when compiled on .NET 4.0/4.5 for Windows 7 SP1!)
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;
            }
            catch
            {
            }
        }

        public static UpdateInfo CheckForUpdates()
        {
            EnsureTls12();
            UpdateInfo info = new UpdateInfo();
            info.CurrentVersion = AppInfo.Version;
            info.ReleasePageUrl = AppInfo.GitHubRepoUrl + "/releases";

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(AppInfo.GitHubLatestReleaseApi);
                req.Method = "GET";
                req.UserAgent = "Net32-AutoUpdater/" + AppInfo.Version;
                req.Accept = "application/vnd.github.v3+json";
                req.Timeout = 10000;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader reader = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = reader.ReadToEnd();
                    JavaScriptSerializer serializer = new JavaScriptSerializer();
                    Dictionary<string, object> data = serializer.Deserialize<Dictionary<string, object>>(json);

                    if (data == null || !data.ContainsKey("tag_name"))
                    {
                        info.ErrorMessage = "پاسخ معتبری از گیت‌هاب دریافت نشد.";
                        return info;
                    }

                    string tag = Convert.ToString(data["tag_name"]).Trim();
                    string latestVer = tag.TrimStart('v', 'V');
                    info.LatestVersion = latestVer;
                    info.ReleaseNotes = data.ContainsKey("body") ? Convert.ToString(data["body"]) : "";
                    if (data.ContainsKey("html_url"))
                        info.ReleasePageUrl = Convert.ToString(data["html_url"]);

                    if (data.ContainsKey("assets") && data["assets"] is ArrayList)
                    {
                        ArrayList assets = (ArrayList)data["assets"];
                        foreach (object obj in assets)
                        {
                            Dictionary<string, object> asset = obj as Dictionary<string, object>;
                            if (asset == null) continue;
                            string name = asset.ContainsKey("name") ? Convert.ToString(asset["name"]) : "";
                            string url = asset.ContainsKey("browser_download_url") ? Convert.ToString(asset["browser_download_url"]) : "";
                            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(url))
                            {
                                info.AssetName = name;
                                info.DownloadUrl = url;
                                break;
                            }
                        }
                    }

                    info.UpdateAvailable = IsNewerVersion(info.CurrentVersion, info.LatestVersion);
                }
            }
            catch (WebException wex)
            {
                HttpWebResponse httpResp = wex.Response as HttpWebResponse;
                if (httpResp != null && httpResp.StatusCode == HttpStatusCode.NotFound)
                {
                    info.LatestVersion = info.CurrentVersion;
                    info.UpdateAvailable = false;
                    info.ErrorMessage = "هنوز نسخه جدیدتری در گیت‌هاب منتشر نشده است.";
                }
                else
                {
                    info.ErrorMessage = "خطا در ارتباط با گیت‌هاب: " + wex.Message;
                }
            }
            catch (Exception ex)
            {
                info.ErrorMessage = "خطا در بررسی بروزرسانی: " + ex.Message;
            }

            return info;
        }

        private static bool IsNewerVersion(string current, string latest)
        {
            try
            {
                Version vCur = new Version(NormalizeVersion(current));
                Version vLat = new Version(NormalizeVersion(latest));
                return vLat > vCur;
            }
            catch
            {
                return !string.Equals(current, latest, StringComparison.OrdinalIgnoreCase);
            }
        }

        private static string NormalizeVersion(string v)
        {
            if (string.IsNullOrEmpty(v)) return "0.0.0";
            int dash = v.IndexOf('-');
            if (dash > 0) v = v.Substring(0, dash);
            string[] parts = v.Split('.');
            if (parts.Length == 1) return parts[0] + ".0.0";
            if (parts.Length == 2) return parts[0] + "." + parts[1] + ".0";
            return parts[0] + "." + parts[1] + "." + parts[2];
        }

        public static bool DownloadAndApplyUpdate(UpdateInfo updateInfo, Action<int> progressCallback, out string message)
        {
            EnsureTls12();
            message = "";

            if (updateInfo == null || string.IsNullOrEmpty(updateInfo.DownloadUrl))
            {
                message = "لینک دانلود مستقیم فایل اجرایی در این نسخه یافت نشد.";
                return false;
            }

            try
            {
                string tempExe = Path.Combine(Path.GetTempPath(), "Net32_Update_" + updateInfo.LatestVersion + ".exe");
                if (File.Exists(tempExe)) File.Delete(tempExe);

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(updateInfo.DownloadUrl);
                req.UserAgent = "Net32-AutoUpdater/" + AppInfo.Version;
                req.AllowAutoRedirect = true;
                req.Timeout = 30000;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream remoteStream = resp.GetResponseStream())
                using (FileStream fs = new FileStream(tempExe, FileMode.Create, FileAccess.Write))
                {
                    long total = resp.ContentLength;
                    byte[] buffer = new byte[32768];
                    long downloaded = 0;
                    int read;
                    while ((read = remoteStream.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        fs.Write(buffer, 0, read);
                        downloaded += read;
                        if (progressCallback != null && total > 0)
                        {
                            progressCallback((int)((downloaded * 100L) / total));
                        }
                    }
                }

                // Basic PE header verification ('MZ')
                byte[] header = new byte[2];
                using (FileStream checkFs = new FileStream(tempExe, FileMode.Open, FileAccess.Read))
                {
                    if (checkFs.Length < 10240 || checkFs.Read(header, 0, 2) != 2 || header[0] != 0x4D || header[1] != 0x5A)
                    {
                        message = "فایل دانلود شده معتبر نیست.";
                        return false;
                    }
                }

                string currentExe = Application.ExecutablePath;
                string updaterBat = Path.Combine(Path.GetTempPath(), "net32_apply_update.bat");
                int pid = Process.GetCurrentProcess().Id;

                StringBuilder bat = new StringBuilder();
                bat.AppendLine("@echo off");
                bat.AppendLine("chcp 65001 >nul");
                bat.AppendLine(":waitloop");
                bat.AppendLine("tasklist /FI \"PID eq " + pid + "\" 2>nul | find \"" + pid + "\" >nul");
                bat.AppendLine("if not errorlevel 1 (");
                bat.AppendLine("  ping 127.0.0.1 -n 2 >nul");
                bat.AppendLine("  goto waitloop");
                bat.AppendLine(")");
                bat.AppendLine("copy /Y \"" + tempExe + "\" \"" + currentExe + "\" >nul");
                bat.AppendLine("start \"\" \"" + currentExe + "\"");
                bat.AppendLine("del \"" + tempExe + "\" >nul 2>&1");
                bat.AppendLine("del \"%~f0\" >nul 2>&1");

                File.WriteAllText(updaterBat, bat.ToString(), Encoding.ASCII);

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "cmd.exe";
                psi.Arguments = "/c \"" + updaterBat + "\"";
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.CreateNoWindow = true;
                Process.Start(psi);

                message = "بروزرسانی دانلود شد. برنامه اکنون بسته شده و نسخه جدید اجرا می‌شود.";
                return true;
            }
            catch (Exception ex)
            {
                message = "خطا در دانلود یا نصب بروزرسانی: " + ex.Message;
                return false;
            }
        }
    }
}
