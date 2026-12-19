using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace Net32.Models
{
    public enum ScenarioType
    {
        None = 0,
        Server = 1,
        Client = 2,
        FileSharingOnly = 3,
        DirectCable = 4,
        DiagnosticsOnly = 5,
        SameWifiRouter = 6
    }

    public enum ConnectionTopology
    {
        LanToLan = 0,
        LanAndWifi = 1,
        WifiToWifi = 2,
        SameWifiRouter = 3
    }

    public enum IpModePreference
    {
        AutoDhcp = 0,
        StaticRange = 1
    }

    public enum CheckStatus
    {
        Unknown = 0,
        Ok = 1,
        Warning = 2,
        Error = 3
    }

    public class AppConfig
    {
        public ScenarioType Scenario { get; set; }
        public ConnectionTopology Topology { get; set; }
        public IpModePreference IpMode { get; set; }
        public string PreferredIpPrefix { get; set; }
        public bool PreferPrivateProfile { get; set; }
        public bool SimpleMode { get; set; }
        public string LastPeerIp { get; set; }
        public string PreferredWorkgroup { get; set; }
        public bool AutoCheckUpdates { get; set; }
        public bool FirstRunCompleted { get; set; }
        public string DefaultDownloadFolder { get; set; }

        public AppConfig()
        {
            Scenario = ScenarioType.None;
            Topology = ConnectionTopology.LanAndWifi;
            IpMode = IpModePreference.AutoDhcp;
            PreferredIpPrefix = "192.168.137";
            PreferPrivateProfile = true;
            SimpleMode = true;
            LastPeerIp = "";
            PreferredWorkgroup = "WORKGROUP";
            AutoCheckUpdates = true;
            FirstRunCompleted = false;
            DefaultDownloadFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Downloads");
        }

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(AppInfo.ConfigFilePath))
                {
                    string json = File.ReadAllText(AppInfo.ConfigFilePath);
                    JavaScriptSerializer serializer = new JavaScriptSerializer();
                    AppConfig cfg = serializer.Deserialize<AppConfig>(json);
                    if (cfg != null)
                    {
                        if (string.IsNullOrEmpty(cfg.PreferredWorkgroup))
                            cfg.PreferredWorkgroup = "WORKGROUP";
                        if (string.IsNullOrEmpty(cfg.PreferredIpPrefix))
                            cfg.PreferredIpPrefix = "192.168.137";
                        if (string.IsNullOrEmpty(cfg.DefaultDownloadFolder))
                            cfg.DefaultDownloadFolder = Path.Combine(
                                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                                "Downloads");
                        return cfg;
                    }
                }
            }
            catch
            {
            }
            return new AppConfig();
        }

        public void Save()
        {
            try
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                string json = serializer.Serialize(this);
                File.WriteAllText(AppInfo.ConfigFilePath, json);
            }
            catch
            {
            }
        }

        public static string GetScenarioTitle(ScenarioType scenario)
        {
            switch (scenario)
            {
                case ScenarioType.Server:
                    return "سرور (اشتراک‌گذار اینترنت و فایل)";
                case ScenarioType.Client:
                    return "کلاینت (دریافت‌کننده اینترنت و فایل)";
                case ScenarioType.FileSharingOnly:
                    return "اشتراک‌گذاری فایل در شبکه محلی";
                case ScenarioType.DirectCable:
                    return "اتصال مستقیم دو سیستم با کابل لن";
                case ScenarioType.DiagnosticsOnly:
                    return "عیب‌یابی و رفع مشکل شبکه (ویندوز 7 تا 11)";
                case ScenarioType.SameWifiRouter:
                    return "شبکه روی یک مودم / روتر وای‌فای (اینترنت + فایل روی یک SSID)";
                default:
                    return "انتخاب نشده";
            }
        }

        public static string GetTopologyTitle(ConnectionTopology topology)
        {
            switch (topology)
            {
                case ConnectionTopology.LanToLan:
                    return "کابل لن به لن (LAN + LAN)";
                case ConnectionTopology.LanAndWifi:
                    return "ترکیب لن و وایرلس (LAN + Wi-Fi)";
                case ConnectionTopology.WifiToWifi:
                    return "ترکیب وایرلس و وایرلس (Wi-Fi + Wi-Fi)";
                case ConnectionTopology.SameWifiRouter:
                    return "یک مودم / روتر وای‌فای مشترک (تک SSID)";
                default:
                    return "ترکیب لن و وایرلس";
            }
        }

        public static string GetIpModeTitle(IpModePreference mode, string prefix)
        {
            if (mode == IpModePreference.StaticRange)
                return "آی‌پی ثابت دستی (رنج " + (string.IsNullOrEmpty(prefix) ? "192.168.137" : prefix) + ".x)";
            return "آی‌پی خودکار (DHCP / اتوماتیک روی شبکه و Workgroup)";
        }
    }

    public class CheckItem
    {
        public string Id { get; set; }
        public string Category { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string HelpTip { get; set; }
        public CheckStatus Status { get; set; }
        public string StatusDetail { get; set; }
        public bool CanAutoFix { get; set; }
        public bool IsRecommended { get; set; }

        public CheckItem()
        {
            CanAutoFix = true;
            IsRecommended = true;
            Status = CheckStatus.Unknown;
        }
    }

    public class AdapterInfo
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public string InterfaceId { get; set; }
        public string Status { get; set; }
        public string IpAddress { get; set; }
        public string SubnetMask { get; set; }
        public string Gateway { get; set; }
        public string DnsServers { get; set; }
        public string MacAddress { get; set; }
        public bool DhcpEnabled { get; set; }
        public long SpeedMbps { get; set; }
        public string AdapterType { get; set; }
        public bool IsWireless { get; set; }
    }

    public class ShareInfo
    {
        public string Name { get; set; }
        public string Path { get; set; }
        public string Description { get; set; }
    }

    public class PeerInfo
    {
        public string MachineName { get; set; }
        public string IpAddress { get; set; }
        public string OsName { get; set; }
        public bool IsWindows7 { get; set; }
        public string Workgroup { get; set; }
        public string ScenarioName { get; set; }
        public string AppVersion { get; set; }
        public bool HasInternet { get; set; }
        public bool SmbPortOpen { get; set; }
        public string WindowsUserHint { get; set; }
        public string MicrosoftAccountHint { get; set; }
        public List<string> Shares { get; set; }
        public DateTime LastSeen { get; set; }

        public PeerInfo()
        {
            Shares = new List<string>();
            LastSeen = DateTime.Now;
        }
    }

    public class PeerDiagnosticResult
    {
        public bool PingSuccess { get; set; }
        public long PingMs { get; set; }
        public string PingMessage { get; set; }

        public bool ControlPortSuccess { get; set; }
        public PeerInfo RemoteInfo { get; set; }
        public string ControlMessage { get; set; }

        public bool LocalInternetOk { get; set; }
        public bool RemoteInternetOk { get; set; }
        public string InternetMessage { get; set; }

        public bool SmbPort445Open { get; set; }
        public bool WorkgroupMatched { get; set; }
        public bool Win7To10CrossOs { get; set; }
        public string SmbMessage { get; set; }
        public List<string> Recommendations { get; set; }

        public PeerDiagnosticResult()
        {
            Recommendations = new List<string>();
        }
    }

    public class UpdateInfo
    {
        public bool UpdateAvailable { get; set; }
        public string CurrentVersion { get; set; }
        public string LatestVersion { get; set; }
        public string ReleaseNotes { get; set; }
        public string DownloadUrl { get; set; }
        public string AssetName { get; set; }
        public string ReleasePageUrl { get; set; }
        public string ErrorMessage { get; set; }
    }
}
