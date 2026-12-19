using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.CSharp;
using Net32.Models;

namespace Net32.Services
{
    public static class TopologyService
    {
        public static List<NodeProfile> BuildPlan(TopologyPlanRequest req)
        {
            List<NodeProfile> nodes = new List<NodeProfile>();
            int count = Math.Max(2, Math.Min(50, req.TotalComputers));
            string prefix = string.IsNullOrWhiteSpace(req.IpPrefix) ? "192.168.137" : req.IpPrefix.Trim().TrimEnd('.');
            int startHost = Math.Max(1, Math.Min(200, req.StartHostOctet));
            string wg = string.IsNullOrWhiteSpace(req.Workgroup) ? "WORKGROUP" : req.Workgroup.Trim();
            string dns1 = string.IsNullOrWhiteSpace(req.PrimaryDns) ? "8.8.8.8" : req.PrimaryDns.Trim();
            string dns2 = string.IsNullOrWhiteSpace(req.SecondaryDns) ? "1.1.1.1" : req.SecondaryDns.Trim();

            string serverIp = req.IpMode == IpModePreference.StaticRange
                ? (prefix + "." + startHost)
                : SystemInfoService.GetPrimaryLocalIp();

            for (int i = 1; i <= count; i++)
            {
                bool isServer = req.HasDedicatedServer && (i == 1);
                NodeProfile node = new NodeProfile();
                node.TopologyName = string.IsNullOrWhiteSpace(req.TopologyName) ? "Net32-LAN" : req.TopologyName.Trim();
                node.NodeNumber = i;
                node.IsServer = isServer;
                node.NodeLabel = isServer ? "PC-01_Server" : string.Format("PC-{0:00}_Client", i);
                node.Topology = req.Topology;
                node.UseWireless = (req.Topology == ConnectionTopology.WifiToWifi) ||
                                   (req.Topology == ConnectionTopology.LanAndWifi && !isServer && ((i - 1) % 2 == 1));
                node.IpMode = req.IpMode;
                node.Workgroup = wg;
                node.PrimaryDns = dns1;
                node.SecondaryDns = dns2;
                node.ServerIp = serverIp;

                if (isServer)
                {
                    node.Scenario = ScenarioType.Server;
                }
                else if (req.HasDedicatedServer)
                {
                    node.Scenario = ScenarioType.Client;
                }
                else
                {
                    node.Scenario = ScenarioType.FileSharingOnly;
                }

                if (req.IpMode == IpModePreference.StaticRange)
                {
                    int octet = Math.Min(254, startHost + (i - 1));
                    node.AssignedIp = prefix + "." + octet;
                    node.SubnetMask = "255.255.255.0";

                    if (!string.IsNullOrWhiteSpace(req.GatewayOverride))
                    {
                        node.Gateway = req.GatewayOverride.Trim();
                    }
                    else if (req.HasDedicatedServer && !isServer)
                    {
                        node.Gateway = serverIp;
                    }
                    else
                    {
                        node.Gateway = "";
                    }
                }
                else
                {
                    node.AssignedIp = "DHCP";
                    node.SubnetMask = "Auto";
                    node.Gateway = "Auto";
                }

                nodes.Add(node);
            }

            return nodes;
        }

        public static string ExportTopologyBundle(List<NodeProfile> nodes, string outputDirectory)
        {
            if (!Directory.Exists(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
            }

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            StringBuilder summary = new StringBuilder();
            summary.AppendLine("============================================================");
            summary.AppendLine("  Net32 Network Topology Map / نقشه توپولوژی شبکه");
            summary.AppendLine("  Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            summary.AppendLine("============================================================");
            summary.AppendLine();

            foreach (NodeProfile node in nodes)
            {
                string safeName = SanitizeFileName(node.NodeLabel);
                string jsonPath = Path.Combine(outputDirectory, safeName + ".net32.json");
                string exePath = Path.Combine(outputDirectory, safeName + "_Setup.exe");

                File.WriteAllText(jsonPath, serializer.Serialize(node), Encoding.UTF8);

                string exeError;
                bool exeBuilt = CompileClientSetupExe(node, exePath, out exeError);
                if (!exeBuilt)
                {
                    string batPath = Path.Combine(outputDirectory, safeName + "_AutoSetup.bat");
                    File.WriteAllText(batPath, BuildStandaloneBatch(node), Encoding.ASCII);
                }

                summary.AppendLine(string.Format(
                    "#{0:00} [{1}]  |  IP: {2}  |  Gateway: {3}  |  Workgroup: {4}",
                    node.NodeNumber,
                    node.IsServer ? "SERVER" : "CLIENT",
                    node.AssignedIp,
                    string.IsNullOrEmpty(node.Gateway) ? "-" : node.Gateway,
                    node.Workgroup));
                summary.AppendLine("    -> Standalone EXE     : " + (exeBuilt ? Path.GetFileName(exePath) : "(Fallback .bat: " + exeError + ")"));
                summary.AppendLine("    -> Net32 Profile File : " + Path.GetFileName(jsonPath));
                summary.AppendLine();
            }

            summary.AppendLine("How to apply on each computer / نحوه اجرا روی هر کامپیوتر:");
            summary.AppendLine("1. Copy PC-XX_Client_Setup.exe to that PC and double-click it (zero installation needed!).");
            summary.AppendLine("2. Or import PC-XX_Client.net32.json directly inside Net32 GUI.");
            summary.AppendLine("3. Or run headlessly from CMD/PowerShell:  Net32.exe --apply \"PC-XX_Client.net32.json\"");

            string summaryPath = Path.Combine(outputDirectory, "Topology_Map_Summary.txt");
            File.WriteAllText(summaryPath, summary.ToString(), Encoding.UTF8);
            return summaryPath;
        }

        private static string BuildStandaloneBatch(NodeProfile node)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("title Net32 Auto Setup - " + node.NodeLabel);
            sb.AppendLine("echo ====================================================");
            sb.AppendLine("echo   Net32 Client/Server Auto Setup: " + node.NodeLabel);
            sb.AppendLine("echo   Workgroup: " + node.Workgroup + "  |  IP: " + node.AssignedIp);
            sb.AppendLine("echo ====================================================");
            sb.AppendLine("net session >nul 2>&1");
            sb.AppendLine("if errorlevel 1 (");
            sb.AppendLine("  echo Please right-click and select 'Run as Administrator'!");
            sb.AppendLine("  pause");
            sb.AppendLine("  exit /b 1");
            sb.AppendLine(")");
            sb.AppendLine();
            sb.AppendLine("echo [1/5] Opening Firewall for Ping, SMB 445, and Net32...");
            sb.AppendLine("netsh advfirewall firewall add rule name=\"Net32_Allow_ICMP_Ping\" protocol=icmpv4:8,any dir=in action=allow profile=any >nul 2>&1");
            sb.AppendLine("netsh advfirewall firewall add rule name=\"Net32_Allow_SMB_445\" dir=in action=allow protocol=TCP localport=139,445 profile=any >nul 2>&1");
            sb.AppendLine("netsh advfirewall firewall add rule name=\"Net32_Peer_UDP\" dir=in action=allow protocol=UDP localport=43232 profile=any >nul 2>&1");
            sb.AppendLine("netsh advfirewall firewall add rule name=\"Net32_Peer_TCP\" dir=in action=allow protocol=TCP localport=43233,43234 profile=any >nul 2>&1");
            sb.AppendLine();
            sb.AppendLine("echo [2/5] Applying Windows 7 to 11 SMB & Auth compatibility...");
            sb.AppendLine("reg add \"HKLM\\SYSTEM\\CurrentControlSet\\Services\\LanmanServer\\Parameters\" /v SMB2 /t REG_DWORD /d 1 /f >nul 2>&1");
            sb.AppendLine("reg add \"HKLM\\SYSTEM\\CurrentControlSet\\Services\\LanmanWorkstation\\Parameters\" /v AllowInsecureGuestAuth /t REG_DWORD /d 1 /f >nul 2>&1");
            sb.AppendLine("reg add \"HKLM\\SYSTEM\\CurrentControlSet\\Services\\LanmanWorkstation\\Parameters\" /v RequireSecuritySignature /t REG_DWORD /d 0 /f >nul 2>&1");
            sb.AppendLine("reg add \"HKLM\\SYSTEM\\CurrentControlSet\\Services\\LanmanServer\\Parameters\" /v RequireSecuritySignature /t REG_DWORD /d 0 /f >nul 2>&1");
            sb.AppendLine("reg add \"HKLM\\SYSTEM\\CurrentControlSet\\Control\\Lsa\" /v LmCompatibilityLevel /t REG_DWORD /d 3 /f >nul 2>&1");
            sb.AppendLine();
            sb.AppendLine("echo [3/5] Starting core Windows networking services...");
            sb.AppendLine("for %%S in (LanmanServer LanmanWorkstation fdPHost FDResPub SSDPSRV upnphost lmhosts Dnscache Dhcp NlaSvc) do (");
            sb.AppendLine("  sc config %%S start= auto >nul 2>&1");
            sb.AppendLine("  net start %%S >nul 2>&1");
            sb.AppendLine(")");
            sb.AppendLine();
            sb.AppendLine("echo [4/5] Aligning Workgroup to " + node.Workgroup + "...");
            sb.AppendLine("wmic computersystem where name=\"%COMPUTERNAME%\" call joindomainorworkgroup name=\"" + node.Workgroup + "\" >nul 2>&1");
            sb.AppendLine();
            if (node.IpMode == IpModePreference.StaticRange)
            {
                sb.AppendLine("echo [5/5] Note: For Static IP (" + node.AssignedIp + "), import " + SanitizeFileName(node.NodeLabel) + ".net32.json inside Net32 to pick your exact adapter safely.");
            }
            else
            {
                sb.AppendLine("echo [5/5] Flushing DNS & NetBIOS cache...");
                sb.AppendLine("ipconfig /flushdns >nul 2>&1");
                sb.AppendLine("nbtstat -R >nul 2>&1");
            }
            sb.AppendLine("echo Done! Reboot if Workgroup changed.");
            sb.AppendLine("pause");
            return sb.ToString();
        }

        public static NodeProfile LoadProfileFile(string filePath)
        {
            string json = File.ReadAllText(filePath, Encoding.UTF8);
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            NodeProfile profile = serializer.Deserialize<NodeProfile>(json);
            if (profile == null || string.IsNullOrEmpty(profile.NodeLabel))
                throw new InvalidDataException("فایل انتخاب‌شده یک پروفایل معتبر Net32 نیست.");
            return profile;
        }

        public static string ApplyImportedProfile(NodeProfile profile, AppConfig appConfig, string adapterName, PeerNetworkService peerService, out bool needsReboot)
        {
            needsReboot = false;
            StringBuilder log = new StringBuilder();
            log.AppendLine("══════════════════════════════════════════════════");
            log.AppendLine("⚡ اعمال پروفایل توپولوژی: " + profile.NodeLabel + " (" + profile.TopologyName + ")");
            log.AppendLine("══════════════════════════════════════════════════");

            // 1. Safety backup
            try
            {
                string bkp = NetworkConfigService.CreateBackup();
                log.AppendLine("💾 بکاپ امن ذخیره شد: " + Path.GetFileName(bkp));
            }
            catch { }

            // 2. Sync AppConfig with imported profile
            appConfig.Scenario = profile.Scenario;
            appConfig.Topology = profile.Topology;
            appConfig.IpMode = profile.IpMode;
            appConfig.PreferredWorkgroup = profile.Workgroup;
            appConfig.PreferPrivateProfile = profile.SetPrivateProfile;
            if (!string.IsNullOrEmpty(profile.ServerIp) && !profile.IsServer)
            {
                appConfig.LastPeerIp = profile.ServerIp;
            }
            if (profile.IpMode == IpModePreference.StaticRange && !string.IsNullOrEmpty(profile.AssignedIp))
            {
                int lastDot = profile.AssignedIp.LastIndexOf('.');
                if (lastDot > 0) appConfig.PreferredIpPrefix = profile.AssignedIp.Substring(0, lastDot);
            }
            appConfig.FirstRunCompleted = true;
            appConfig.Save();

            // 3. Apply IP / DHCP on chosen adapter (respecting per-PC LAN vs Wi-Fi preference!)
            string targetAdapter = adapterName;
            if (string.IsNullOrEmpty(targetAdapter))
            {
                List<AdapterInfo> allAdapters = NetworkConfigService.GetNetworkAdapters();
                foreach (AdapterInfo a in allAdapters)
                {
                    if (a.Status == "متصل" && a.IsWireless == profile.UseWireless)
                    {
                        targetAdapter = a.Name;
                        break;
                    }
                }
                if (string.IsNullOrEmpty(targetAdapter))
                {
                    AdapterInfo p = DiagnosticsService.FindPrimaryPhysicalAdapter();
                    if (p != null) targetAdapter = p.Name;
                }
            }

            if (!string.IsNullOrEmpty(targetAdapter))
            {
                if (profile.IpMode == IpModePreference.StaticRange && !string.IsNullOrEmpty(profile.AssignedIp) && profile.AssignedIp != "DHCP")
                {
                    CommandResult ipRes = NetworkConfigService.SetStaticIp(
                        targetAdapter,
                        profile.AssignedIp,
                        string.IsNullOrEmpty(profile.SubnetMask) ? "255.255.255.0" : profile.SubnetMask,
                        profile.Gateway,
                        profile.PrimaryDns,
                        profile.SecondaryDns);
                    log.AppendLine(ipRes.Success
                        ? string.Format("✔ آی‌پی ثابت کارت «{0}» روی {1} (Gateway: {2}) تنظیم شد.", targetAdapter, profile.AssignedIp, string.IsNullOrEmpty(profile.Gateway) ? "-" : profile.Gateway)
                        : "⚠ خطا در تنظیم آی‌پی: " + ipRes.StdOut + " " + ipRes.StdErr);
                }
                else
                {
                    CommandResult dhcpRes = NetworkConfigService.SetDhcp(targetAdapter);
                    CommandRunner.Run("ipconfig", "/renew", 15000);
                    log.AppendLine(dhcpRes.Success
                        ? string.Format("✔ کارت «{0}» روی حالت خودکار (DHCP) تنظیم شد.", targetAdapter)
                        : "⚠ خطا در تنظیم DHCP: " + dhcpRes.StdErr);
                }
            }

            // 4. Workgroup alignment
            string currentWg = SystemInfoService.GetWorkgroup();
            if (!string.IsNullOrEmpty(profile.Workgroup) &&
                !string.Equals(currentWg, profile.Workgroup, StringComparison.OrdinalIgnoreCase))
            {
                string wgMsg;
                if (NetworkConfigService.SetWorkgroup(profile.Workgroup, out wgMsg))
                {
                    needsReboot = true;
                    log.AppendLine("✔ " + wgMsg);
                }
                else
                {
                    log.AppendLine("⚠ " + wgMsg);
                }
            }
            else
            {
                log.AppendLine("✔ Workgroup از قبل هماهنگ است: " + currentWg);
            }

            // 5. Private profile, Firewall, Win7<->11 SMB & Services
            if (profile.SetPrivateProfile)
            {
                string m;
                DiagnosticsService.FixCheckItem("net_profile", appConfig, out m);
                log.AppendLine("✔ " + m);
            }

            if (profile.ApplyWin7To11Fixes)
            {
                string[] ids = new string[] { "fw_ping", "fw_net32", "fw_smb", "smb2", "lm_compat", "guest_share", "netbios" };
                foreach (string id in ids)
                {
                    string m;
                    DiagnosticsService.FixCheckItem(id, appConfig, out m);
                }
                if (!SystemInfoService.IsWindows7())
                {
                    string m;
                    DiagnosticsService.FixCheckItem("guest_auth", appConfig, out m);
                    DiagnosticsService.FixCheckItem("smb_signing", appConfig, out m);
                }
                log.AppendLine("✔ فایروال (پینگ + SMB 445 + Net32) و تنظیمات سازگاری ویندوز 7 تا 11 اعمال شد.");
            }

            if (profile.EnableServices)
            {
                string[] svcs = new string[] { "LanmanServer", "LanmanWorkstation", "fdPHost", "FDResPub", "SSDPSRV", "upnphost", "lmhosts", "Dnscache", "Dhcp", "NlaSvc", "netprofm" };
                int ok = 0;
                foreach (string s in svcs) { if (DiagnosticsService.EnsureServiceRunning(s)) ok++; }
                if (profile.IsServer) DiagnosticsService.EnsureServiceRunning("SharedAccess");
                log.AppendLine(string.Format("✔ {0} سرویس حیاتی شبکه فعال شدند.", ok));
            }

            CommandRunner.Run("ipconfig", "/flushdns");
            CommandRunner.Run("nbtstat", "-R");

            // 6. Auto-verify connectivity with Server IP if this is a client
            if (!profile.IsServer && !string.IsNullOrEmpty(profile.ServerIp) && peerService != null)
            {
                log.AppendLine();
                log.AppendLine("🔍 تست خودکار ارتباط با سیستم سرور (" + profile.ServerIp + ")...");
                PeerDiagnosticResult diag = peerService.RunPeerDiagnostics(profile.ServerIp);
                log.AppendLine((diag.PingSuccess ? "✔ " : "⚠ ") + diag.PingMessage);
                log.AppendLine((diag.SmbPort445Open ? "✔ " : "⚠ ") + diag.SmbMessage);
            }

            if (needsReboot)
            {
                log.AppendLine();
                log.AppendLine("🔄 نکته مهم: به دلیل تغییر Workgroup، یک‌بار ویندوز را ریستارت کنید تا کاملاً اعمال شود.");
            }
            else
            {
                log.AppendLine();
                log.AppendLine("🎉 همگام‌سازی کامل با توپولوژی سرور با موفقیت انجام شد!");
            }

            return log.ToString();
        }

        public static bool CompileClientSetupExe(NodeProfile node, string outputExePath, out string error)
        {
            error = "";
            try
            {
                string code = BuildStandaloneClientSource(node);
                using (CSharpCodeProvider provider = new CSharpCodeProvider())
                {
                    CompilerParameters cp = new CompilerParameters();
                    cp.GenerateExecutable = true;
                    cp.OutputAssembly = outputExePath;
                    cp.CompilerOptions = "/target:winexe /platform:anycpu /optimize+";
                    cp.ReferencedAssemblies.Add("System.dll");
                    cp.ReferencedAssemblies.Add("System.Core.dll");
                    cp.ReferencedAssemblies.Add("System.Drawing.dll");
                    cp.ReferencedAssemblies.Add("System.Windows.Forms.dll");

                    CompilerResults cr = provider.CompileAssemblyFromSource(cp, code);
                    if (cr.Errors.HasErrors)
                    {
                        error = cr.Errors[0].ErrorText;
                        return false;
                    }
                    return File.Exists(outputExePath);
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static string Esc(string s)
        {
            return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        private static string BuildStandaloneClientSource(NodeProfile node)
        {
            StringBuilder cs = new StringBuilder();
            cs.AppendLine("using System;");
            cs.AppendLine("using System.Collections.Generic;");
            cs.AppendLine("using System.Diagnostics;");
            cs.AppendLine("using System.Drawing;");
            cs.AppendLine("using System.Net.NetworkInformation;");
            cs.AppendLine("using System.Security.Principal;");
            cs.AppendLine("using System.Text;");
            cs.AppendLine("using System.Windows.Forms;");
            cs.AppendLine("using Microsoft.Win32;");
            cs.AppendLine("namespace Net32ClientStub {");
            cs.AppendLine("  static class Program {");
            cs.AppendLine("    [STAThread] static void Main() {");
            cs.AppendLine("      Application.EnableVisualStyles();");
            cs.AppendLine("      if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)) {");
            cs.AppendLine("        try { Process.Start(new ProcessStartInfo { FileName = Application.ExecutablePath, UseShellExecute = true, Verb = \"runas\" }); } catch {} return;");
            cs.AppendLine("      }");
            cs.AppendLine("      string label = \"" + Esc(node.NodeLabel) + "\";");
            cs.AppendLine("      string assignedIp = \"" + Esc(node.AssignedIp) + "\";");
            cs.AppendLine("      string mask = \"" + Esc(node.SubnetMask) + "\";");
            cs.AppendLine("      string gw = \"" + Esc(node.Gateway) + "\";");
            cs.AppendLine("      string dns1 = \"" + Esc(node.PrimaryDns) + "\";");
            cs.AppendLine("      string dns2 = \"" + Esc(node.SecondaryDns) + "\";");
            cs.AppendLine("      string wg = \"" + Esc(node.Workgroup) + "\";");
            cs.AppendLine("      string srvIp = \"" + Esc(node.ServerIp) + "\";");
            cs.AppendLine("      bool isStatic = " + (node.IpMode == IpModePreference.StaticRange ? "true" : "false") + ";");
            cs.AppendLine("      bool preferWifi = " + (node.UseWireless ? "true" : "false") + ";");
            cs.AppendLine("      string adapter = ChooseAdapterDialog(label, preferWifi, assignedIp, gw, wg);");
            cs.AppendLine("      if (adapter == null) return;");
            cs.AppendLine("      StringBuilder log = new StringBuilder();");
            cs.AppendLine("      if (!string.IsNullOrEmpty(adapter)) {");
            cs.AppendLine("        if (isStatic && assignedIp != \"DHCP\") {");
            cs.AppendLine("          string a = string.IsNullOrEmpty(gw) ? (\"interface ip set address name=\\\"\" + adapter + \"\\\" static \" + assignedIp + \" \" + mask) : (\"interface ip set address name=\\\"\" + adapter + \"\\\" static \" + assignedIp + \" \" + mask + \" \" + gw);");
            cs.AppendLine("          Run(\"netsh\", a);");
            cs.AppendLine("          if (!string.IsNullOrEmpty(dns1)) Run(\"netsh\", \"interface ip set dns name=\\\"\" + adapter + \"\\\" static \" + dns1 + \" primary\");");
            cs.AppendLine("          if (!string.IsNullOrEmpty(dns2)) Run(\"netsh\", \"interface ip add dns name=\\\"\" + adapter + \"\\\" \" + dns2 + \" index=2\");");
            cs.AppendLine("          log.AppendLine(\"✔ آی‌پی کارت \" + adapter + \" روی \" + assignedIp + \" تنظیم شد.\");");
            cs.AppendLine("        } else {");
            cs.AppendLine("          Run(\"netsh\", \"interface ip set address name=\\\"\" + adapter + \"\\\" dhcp\");");
            cs.AppendLine("          Run(\"netsh\", \"interface ip set dns name=\\\"\" + adapter + \"\\\" dhcp\");");
            cs.AppendLine("          Run(\"ipconfig\", \"/renew\");");
            cs.AppendLine("          log.AppendLine(\"✔ کارت \" + adapter + \" روی DHCP تنظیم شد.\");");
            cs.AppendLine("        }");
            cs.AppendLine("      }");
            cs.AppendLine("      Run(\"netsh\", \"advfirewall firewall add rule name=\\\"Net32_Allow_ICMP_Ping\\\" protocol=icmpv4:8,any dir=in action=allow profile=any\");");
            cs.AppendLine("      Run(\"netsh\", \"advfirewall firewall add rule name=\\\"Net32_Allow_SMB_445\\\" dir=in action=allow protocol=TCP localport=139,445 profile=any\");");
            cs.AppendLine("      Run(\"netsh\", \"advfirewall firewall add rule name=\\\"Net32_Peer_UDP\\\" dir=in action=allow protocol=UDP localport=43232 profile=any\");");
            cs.AppendLine("      Run(\"netsh\", \"advfirewall firewall add rule name=\\\"Net32_Peer_TCP\\\" dir=in action=allow protocol=TCP localport=43233,43234 profile=any\");");
            cs.AppendLine("      SetDword(@\"SYSTEM\\CurrentControlSet\\Services\\LanmanServer\\Parameters\", \"SMB2\", 1);");
            cs.AppendLine("      SetDword(@\"SYSTEM\\CurrentControlSet\\Services\\LanmanServer\\Parameters\", \"RequireSecuritySignature\", 0);");
            cs.AppendLine("      SetDword(@\"SYSTEM\\CurrentControlSet\\Services\\LanmanWorkstation\\Parameters\", \"AllowInsecureGuestAuth\", 1);");
            cs.AppendLine("      SetDword(@\"SYSTEM\\CurrentControlSet\\Services\\LanmanWorkstation\\Parameters\", \"RequireSecuritySignature\", 0);");
            cs.AppendLine("      SetDword(@\"SYSTEM\\CurrentControlSet\\Control\\Lsa\", \"LmCompatibilityLevel\", 3);");
            cs.AppendLine("      foreach (string s in new string[] { \"LanmanServer\", \"LanmanWorkstation\", \"fdPHost\", \"FDResPub\", \"SSDPSRV\", \"upnphost\", \"lmhosts\", \"Dnscache\", \"Dhcp\", \"NlaSvc\" }) { Run(\"sc\", \"config \" + s + \" start= auto\"); Run(\"net\", \"start \" + s); }");
            cs.AppendLine("      Run(\"wmic\", \"computersystem where name=\\\"\" + Environment.MachineName + \"\\\" call joindomainorworkgroup name=\\\"\" + wg + \"\\\"\");");
            cs.AppendLine("      Run(\"ipconfig\", \"/flushdns\"); Run(\"nbtstat\", \"-R\");");
            cs.AppendLine("      log.AppendLine(\"✔ فایروال، SMB ویندوز ۷ تا ۱۱، سرویس‌ها و Workgroup (\" + wg + \") اعمال شد.\");");
            cs.AppendLine("      if (!string.IsNullOrEmpty(srvIp) && srvIp != assignedIp) {");
            cs.AppendLine("        try { using (Ping p = new Ping()) { PingReply r = p.Send(srvIp, 2000); log.AppendLine(r.Status == IPStatus.Success ? (\"✔ پینگ سرور (\" + srvIp + \") موفق: \" + r.RoundtripTime + \"ms\") : (\"⚠ پینگ سرور ناموفق بود (\" + r.Status + \")\")); } } catch {}");
            cs.AppendLine("      }");
            cs.AppendLine("      log.AppendLine(\"\\n🎉 تنظیمات با موفقیت انجام شد! در صورت تغییر Workgroup سیستم را ریستارت کنید.\");");
            cs.AppendLine("      MessageBox.Show(log.ToString(), \"Net32 - پایان تنظیمات \" + label, MessageBoxButtons.OK, MessageBoxIcon.Information);");
            cs.AppendLine("    }");
            cs.AppendLine("    static string ChooseAdapterDialog(string label, bool preferWifi, string ip, string gw, string wg) {");
            cs.AppendLine("      List<string> names = new List<string>(); List<string> labels = new List<string>(); int bestIdx = 0; bool foundBest = false;");
            cs.AppendLine("      foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces()) {");
            cs.AppendLine("        if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;");
            cs.AppendLine("        string d = (ni.Description ?? \"\").ToLowerInvariant();");
            cs.AppendLine("        if (d.Contains(\"virtual\") || d.Contains(\"vmware\") || d.Contains(\"hyper-v\") || d.Contains(\"vpn\")) continue;");
            cs.AppendLine("        bool isWifi = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || d.Contains(\"wireless\") || ni.Name.ToLowerInvariant().Contains(\"wi-fi\");");
            cs.AppendLine("        names.Add(ni.Name); labels.Add((isWifi ? \"[Wi-Fi] \" : \"[LAN] \") + ni.Name + \" (\" + (ni.OperationalStatus == OperationalStatus.Up ? \"متصل\" : \"قطع\") + \")\");");
            cs.AppendLine("        if (!foundBest && isWifi == preferWifi && ni.OperationalStatus == OperationalStatus.Up) { bestIdx = names.Count - 1; foundBest = true; }");
            cs.AppendLine("      }");
            cs.AppendLine("      using (Form f = new Form()) {");
            cs.AppendLine("        f.Text = \"Net32 Auto Setup - \" + label; f.Size = new Size(480, 260); f.StartPosition = FormStartPosition.CenterScreen;");
            cs.AppendLine("        f.FormBorderStyle = FormBorderStyle.FixedDialog; f.MaximizeBox = false; f.MinimizeBox = false; f.BackColor = Color.FromArgb(15, 23, 42); f.ForeColor = Color.White; f.RightToLeft = RightToLeft.Yes; f.Padding = new Padding(16);");
            cs.AppendLine("        Label info = new Label { Dock = DockStyle.Top, Height = 85, Font = new Font(\"Tahoma\", 9F), TextAlign = ContentAlignment.TopRight, Text = \"تنظیم خودکار سیستم: \" + label + \"\\n• آی‌پی: \" + ip + \"   |   Gateway: \" + (string.IsNullOrEmpty(gw) ? \"-\" : gw) + \"\\n• Workgroup: \" + wg + \"   |   پیشنهاد توپولوژی: \" + (preferWifi ? \"وایرلس (Wi-Fi)\" : \"کابل لن (LAN)\") + \"\\nکارت شبکه مقصد را تایید یا تغییر دهید:\" };");
            cs.AppendLine("        ComboBox cb = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Color.FromArgb(30, 41, 59), ForeColor = Color.White, Font = new Font(\"Tahoma\", 9.5F) };");
            cs.AppendLine("        foreach (string s in labels) cb.Items.Add(s); if (cb.Items.Count > 0) cb.SelectedIndex = bestIdx;");
            cs.AppendLine("        Panel row = new Panel { Dock = DockStyle.Bottom, Height = 44 };");
            cs.AppendLine("        Button ok = new Button { Text = \"⚡ شروع تنظیم خودکار\", Dock = DockStyle.Left, Width = 175, Height = 36, BackColor = Color.FromArgb(16, 185, 129), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font(\"Tahoma\", 9F, FontStyle.Bold) };");
            cs.AppendLine("        ok.Click += delegate { f.DialogResult = DialogResult.OK; f.Close(); };");
            cs.AppendLine("        Button cancel = new Button { Text = \"انصراف\", Dock = DockStyle.Right, Width = 95, Height = 36, BackColor = Color.FromArgb(71, 85, 105), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };");
            cs.AppendLine("        cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };");
            cs.AppendLine("        row.Controls.Add(ok); row.Controls.Add(cancel); f.AcceptButton = ok; f.CancelButton = cancel;");
            cs.AppendLine("        f.Controls.Add(row); f.Controls.Add(cb); f.Controls.Add(info);");
            cs.AppendLine("        if (f.ShowDialog() != DialogResult.OK) return null;");
            cs.AppendLine("        return (cb.SelectedIndex >= 0 && cb.SelectedIndex < names.Count) ? names[cb.SelectedIndex] : \"\";");
            cs.AppendLine("      }");
            cs.AppendLine("    }");
            cs.AppendLine("    static void SetDword(string path, string name, int val) { try { using (RegistryKey k = Registry.LocalMachine.CreateSubKey(path)) if (k != null) k.SetValue(name, val, RegistryValueKind.DWord); } catch {} }");
            cs.AppendLine("    static void Run(string f, string a) { try { using (Process p = Process.Start(new ProcessStartInfo { FileName = f, Arguments = a, UseShellExecute = false, CreateNoWindow = true })) if (p != null) p.WaitForExit(12000); } catch {} }");
            cs.AppendLine("  }");
            cs.AppendLine("}");
            return cs.ToString();
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name.Replace(' ', '_');
        }
    }
}
