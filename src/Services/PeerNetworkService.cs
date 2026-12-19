using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Net32.Models;

namespace Net32.Services
{
    public class PeerNetworkService : IDisposable
    {
        private readonly AppConfig _config;
        private volatile bool _running;
        private UdpClient _udpServer;
        private TcpListener _controlListener;
        private TcpListener _fileListener;
        private readonly object _peersLock = new object();
        private readonly Dictionary<string, PeerInfo> _discoveredPeers = new Dictionary<string, PeerInfo>();
        private readonly Dictionary<string, DateTime> _lastAutoCheck = new Dictionary<string, DateTime>();

        public bool AutoPairAndHealEnabled { get; set; }

        public event Action<PeerInfo> PeerDiscovered;
        public event Action<PeerInfo, PeerDiagnosticResult, int> PeerAutoHealed;
        public event Action<string, string, long> FileReceived;

        public PeerNetworkService(AppConfig config)
        {
            _config = config;
            AutoPairAndHealEnabled = true;
        }

        public void Start()
        {
            if (_running) return;
            _running = true;

            Thread udpThread = new Thread(UdpDiscoveryLoop);
            udpThread.IsBackground = true;
            udpThread.Start();

            Thread beaconThread = new Thread(AutoBeaconLoop);
            beaconThread.IsBackground = true;
            beaconThread.Start();

            Thread ctrlThread = new Thread(ControlServerLoop);
            ctrlThread.IsBackground = true;
            ctrlThread.Start();

            Thread fileThread = new Thread(FileServerLoop);
            fileThread.IsBackground = true;
            fileThread.Start();
        }

        public void Stop()
        {
            _running = false;
            try { if (_udpServer != null) _udpServer.Close(); } catch { }
            try { if (_controlListener != null) _controlListener.Stop(); } catch { }
            try { if (_fileListener != null) _fileListener.Stop(); } catch { }
        }

        public void Dispose()
        {
            Stop();
        }

        public PeerInfo BuildLocalPeerInfo()
        {
            PeerInfo info = new PeerInfo();
            info.MachineName = Environment.MachineName;
            info.IpAddress = SystemInfoService.GetPrimaryLocalIp();
            info.OsName = SystemInfoService.GetOsFriendlyName();
            info.IsWindows7 = SystemInfoService.IsWindows7();
            info.Workgroup = SystemInfoService.GetWorkgroup();
            info.ScenarioName = AppConfig.GetScenarioTitle(_config.Scenario);
            info.AppVersion = AppInfo.Version;
            info.HasInternet = SystemInfoService.CheckInternetAccess();
            info.SmbPortOpen = SystemInfoService.IsTcpPortOpen("127.0.0.1", 445, 500);
            info.WindowsUserHint = SystemInfoService.GetCurrentLoginHint();
            info.MicrosoftAccountHint = SystemInfoService.GetMicrosoftAccountHint();
            info.LastSeen = DateTime.Now;

            List<ShareInfo> shares = ShareService.GetShares();
            foreach (ShareInfo s in shares)
            {
                info.Shares.Add(s.Name);
            }
            return info;
        }

        public List<PeerInfo> GetDiscoveredPeers()
        {
            lock (_peersLock)
            {
                return new List<PeerInfo>(_discoveredPeers.Values);
            }
        }

        public void BroadcastDiscovery()
        {
            try
            {
                PeerInfo local = BuildLocalPeerInfo();
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                byte[] beaconPayload = Encoding.UTF8.GetBytes("NET32_HELLO|" + serializer.Serialize(local));

                using (UdpClient client = new UdpClient())
                {
                    client.EnableBroadcast = true;
                    client.Send(beaconPayload, beaconPayload.Length, new IPEndPoint(IPAddress.Broadcast, AppInfo.DiscoveryUdpPort));

                    // Also send directed subnet broadcasts for every active interface (crucial for LAN+Wi-Fi multi-homed PCs!)
                    foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                    {
                        if (ni.OperationalStatus != OperationalStatus.Up) continue;
                        if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                            ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                        foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                        {
                            if (ua.Address.AddressFamily == AddressFamily.InterNetwork && ua.IPv4Mask != null)
                            {
                                byte[] ipBytes = ua.Address.GetAddressBytes();
                                byte[] maskBytes = ua.IPv4Mask.GetAddressBytes();
                                byte[] bcast = new byte[4];
                                for (int i = 0; i < 4; i++) bcast[i] = (byte)(ipBytes[i] | (~maskBytes[i]));
                                try
                                {
                                    client.Send(beaconPayload, beaconPayload.Length, new IPEndPoint(new IPAddress(bcast), AppInfo.DiscoveryUdpPort));
                                }
                                catch
                                {
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                CommandRunner.Log("BroadcastDiscovery error: " + ex.Message);
            }
        }

        private void AutoBeaconLoop()
        {
            while (_running)
            {
                try
                {
                    if (AutoPairAndHealEnabled)
                    {
                        BroadcastDiscovery();
                    }
                }
                catch
                {
                }
                for (int i = 0; i < 40 && _running; i++)
                {
                    Thread.Sleep(100);
                }
            }
        }

        private void TriggerAutoDiagnoseAndHeal(PeerInfo peer)
        {
            if (!AutoPairAndHealEnabled || peer == null || string.IsNullOrEmpty(peer.IpAddress)) return;

            lock (_peersLock)
            {
                DateTime last;
                if (_lastAutoCheck.TryGetValue(peer.IpAddress, out last) && (DateTime.Now - last).TotalSeconds < 45)
                    return;
                _lastAutoCheck[peer.IpAddress] = DateTime.Now;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    PeerDiagnosticResult diag = RunPeerDiagnostics(peer.IpAddress);
                    int fixedCount = 0;
                    bool hasProblem = !diag.PingSuccess || !diag.SmbPort445Open || !diag.WorkgroupMatched || diag.Win7To10CrossOs;

                    if (hasProblem)
                    {
                        CommandRunner.EmitTerminalLine("🔧 [Auto-Heal] مشکل ارتباط با " + peer.MachineName + " (" + peer.IpAddress + ") شناسایی شد — شروع اصلاح خودکار...");
                        List<CheckItem> items = DiagnosticsService.RunChecklist(_config);
                        foreach (CheckItem item in items)
                        {
                            if (item.Status != CheckStatus.Ok && item.CanAutoFix)
                            {
                                string msg;
                                if (DiagnosticsService.FixCheckItem(item.Id, _config.PreferredWorkgroup, out msg))
                                    fixedCount++;
                            }
                        }
                        if (fixedCount > 0)
                        {
                            diag = RunPeerDiagnostics(peer.IpAddress);
                        }
                    }

                    Action<PeerInfo, PeerDiagnosticResult, int> handler = PeerAutoHealed;
                    if (handler != null) handler(peer, diag, fixedCount);
                }
                catch
                {
                }
            });
        }

        private void UdpDiscoveryLoop()
        {
            try
            {
                _udpServer = new UdpClient();
                _udpServer.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _udpServer.Client.Bind(new IPEndPoint(IPAddress.Any, AppInfo.DiscoveryUdpPort));
                _udpServer.EnableBroadcast = true;

                JavaScriptSerializer serializer = new JavaScriptSerializer();

                while (_running)
                {
                    try
                    {
                        IPEndPoint remoteEp = new IPEndPoint(IPAddress.Any, 0);
                        byte[] data = _udpServer.Receive(ref remoteEp);
                        string msg = Encoding.UTF8.GetString(data);

                        if (msg.StartsWith("NET32_DISCOVER|"))
                        {
                            // Ignore self
                            List<string> localIps = SystemInfoService.GetAllLocalIpv4Addresses();
                            if (localIps.Contains(remoteEp.Address.ToString())) continue;

                            PeerInfo local = BuildLocalPeerInfo();
                            string reply = "NET32_HELLO|" + serializer.Serialize(local);
                            byte[] replyBytes = Encoding.UTF8.GetBytes(reply);
                            _udpServer.Send(replyBytes, replyBytes.Length, new IPEndPoint(remoteEp.Address, AppInfo.DiscoveryUdpPort));
                        }
                        else if (msg.StartsWith("NET32_HELLO|"))
                        {
                            List<string> localIps = SystemInfoService.GetAllLocalIpv4Addresses();
                            if (localIps.Contains(remoteEp.Address.ToString())) continue;

                            string json = msg.Substring("NET32_HELLO|".Length);
                            PeerInfo peer = serializer.Deserialize<PeerInfo>(json);
                            if (peer != null)
                            {
                                peer.IpAddress = remoteEp.Address.ToString();
                                peer.LastSeen = DateTime.Now;
                                bool isNew;
                                lock (_peersLock)
                                {
                                    isNew = !_discoveredPeers.ContainsKey(peer.IpAddress);
                                    _discoveredPeers[peer.IpAddress] = peer;
                                }
                                Action<PeerInfo> handler = PeerDiscovered;
                                if (handler != null) handler(peer);

                                if (isNew && AutoPairAndHealEnabled)
                                {
                                    TriggerAutoDiagnoseAndHeal(peer);
                                }
                            }
                        }
                    }
                    catch
                    {
                        if (!_running) break;
                    }
                }
            }
            catch (Exception ex)
            {
                CommandRunner.Log("UdpDiscoveryLoop error: " + ex.Message);
            }
        }

        private void ControlServerLoop()
        {
            try
            {
                _controlListener = new TcpListener(IPAddress.Any, AppInfo.ControlTcpPort);
                _controlListener.Start();

                while (_running)
                {
                    try
                    {
                        TcpClient client = _controlListener.AcceptTcpClient();
                        Thread t = new Thread(delegate() { HandleControlClient(client); });
                        t.IsBackground = true;
                        t.Start();
                    }
                    catch
                    {
                        if (!_running) break;
                    }
                }
            }
            catch (Exception ex)
            {
                CommandRunner.Log("ControlServerLoop error: " + ex.Message);
            }
        }

        private void HandleControlClient(TcpClient client)
        {
            try
            {
                using (client)
                {
                    client.ReceiveTimeout = 15000;
                    client.SendTimeout = 15000;
                    NetworkStream stream = client.GetStream();
                    StreamReader reader = new StreamReader(stream, Encoding.UTF8);
                    StreamWriter writer = new StreamWriter(stream, Encoding.UTF8);
                    writer.AutoFlush = true;

                    string cmd = reader.ReadLine();
                    if (string.IsNullOrEmpty(cmd)) return;

                    if (cmd == "PING")
                    {
                        writer.WriteLine("PONG");
                    }
                    else if (cmd == "INFO")
                    {
                        PeerInfo local = BuildLocalPeerInfo();
                        JavaScriptSerializer serializer = new JavaScriptSerializer();
                        writer.WriteLine(serializer.Serialize(local));
                    }
                    else if (cmd.StartsWith("SPEEDTEST|"))
                    {
                        long totalBytes = 0;
                        long.TryParse(cmd.Substring("SPEEDTEST|".Length), out totalBytes);
                        if (totalBytes <= 0 || totalBytes > 50 * 1024 * 1024) totalBytes = 8 * 1024 * 1024;

                        writer.WriteLine("READY");
                        byte[] buf = new byte[65536];
                        long received = 0;
                        Stopwatch sw = Stopwatch.StartNew();
                        while (received < totalBytes)
                        {
                            int toRead = (int)Math.Min(buf.Length, totalBytes - received);
                            int n = stream.Read(buf, 0, toRead);
                            if (n <= 0) break;
                            received += n;
                        }
                        sw.Stop();
                        writer.WriteLine(string.Format("DONE|{0}|{1}", received, Math.Max(1, sw.ElapsedMilliseconds)));
                    }
                }
            }
            catch
            {
            }
        }

        private void FileServerLoop()
        {
            try
            {
                _fileListener = new TcpListener(IPAddress.Any, AppInfo.FileTransferTcpPort);
                _fileListener.Start();

                while (_running)
                {
                    try
                    {
                        TcpClient client = _fileListener.AcceptTcpClient();
                        Thread t = new Thread(delegate() { HandleIncomingFile(client); });
                        t.IsBackground = true;
                        t.Start();
                    }
                    catch
                    {
                        if (!_running) break;
                    }
                }
            }
            catch (Exception ex)
            {
                CommandRunner.Log("FileServerLoop error: " + ex.Message);
            }
        }

        private void HandleIncomingFile(TcpClient client)
        {
            try
            {
                using (client)
                {
                    client.ReceiveTimeout = 60000;
                    NetworkStream stream = client.GetStream();

                    // Read header line manually byte-by-byte so we don't over-buffer binary payload
                    List<byte> headerBytes = new List<byte>();
                    int b;
                    while ((b = stream.ReadByte()) != -1)
                    {
                        if (b == '\n') break;
                        if (b != '\r') headerBytes.Add((byte)b);
                        if (headerBytes.Count > 4096) return;
                    }

                    string headerJson = Encoding.UTF8.GetString(headerBytes.ToArray());
                    JavaScriptSerializer serializer = new JavaScriptSerializer();
                    Dictionary<string, object> meta = serializer.Deserialize<Dictionary<string, object>>(headerJson);
                    if (meta == null || !meta.ContainsKey("FileName") || !meta.ContainsKey("FileSize")) return;

                    string rawName = Path.GetFileName(Convert.ToString(meta["FileName"]));
                    long fileSize = Convert.ToInt64(meta["FileSize"]);
                    string senderName = meta.ContainsKey("SenderName") ? Convert.ToString(meta["SenderName"]) : "Peer";

                    string downloadDir = _config.DefaultDownloadFolder;
                    if (!Directory.Exists(downloadDir)) Directory.CreateDirectory(downloadDir);

                    string destPath = Path.Combine(downloadDir, rawName);
                    int counter = 1;
                    while (File.Exists(destPath))
                    {
                        string nameOnly = Path.GetFileNameWithoutExtension(rawName);
                        string ext = Path.GetExtension(rawName);
                        destPath = Path.Combine(downloadDir, string.Format("{0}_{1}{2}", nameOnly, counter++, ext));
                    }

                    byte[] okBytes = Encoding.UTF8.GetBytes("OK\n");
                    stream.Write(okBytes, 0, okBytes.Length);

                    byte[] buffer = new byte[65536];
                    long received = 0;
                    using (FileStream fs = new FileStream(destPath, FileMode.Create, FileAccess.Write))
                    {
                        while (received < fileSize)
                        {
                            int toRead = (int)Math.Min(buffer.Length, fileSize - received);
                            int n = stream.Read(buffer, 0, toRead);
                            if (n <= 0) break;
                            fs.Write(buffer, 0, n);
                            received += n;
                        }
                    }

                    byte[] doneBytes = Encoding.UTF8.GetBytes("RECEIVED\n");
                    stream.Write(doneBytes, 0, doneBytes.Length);

                    Action<string, string, long> handler = FileReceived;
                    if (handler != null) handler(senderName, destPath, received);
                }
            }
            catch (Exception ex)
            {
                CommandRunner.Log("HandleIncomingFile error: " + ex.Message);
            }
        }

        public PeerInfo QueryPeerInfo(string peerIp, int timeoutMs)
        {
            try
            {
                using (TcpClient client = new TcpClient())
                {
                    IAsyncResult ar = client.BeginConnect(peerIp, AppInfo.ControlTcpPort, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(timeoutMs, false) || !client.Connected)
                        return null;
                    client.EndConnect(ar);
                    client.ReceiveTimeout = timeoutMs;
                    client.SendTimeout = timeoutMs;

                    NetworkStream stream = client.GetStream();
                    StreamWriter writer = new StreamWriter(stream, Encoding.UTF8);
                    writer.AutoFlush = true;
                    StreamReader reader = new StreamReader(stream, Encoding.UTF8);

                    writer.WriteLine("INFO");
                    string json = reader.ReadLine();
                    if (!string.IsNullOrEmpty(json))
                    {
                        JavaScriptSerializer serializer = new JavaScriptSerializer();
                        PeerInfo peer = serializer.Deserialize<PeerInfo>(json);
                        if (peer != null)
                        {
                            peer.IpAddress = peerIp;
                            peer.LastSeen = DateTime.Now;
                            return peer;
                        }
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public PeerDiagnosticResult RunPeerDiagnostics(string peerIp)
        {
            PeerDiagnosticResult res = new PeerDiagnosticResult();

            // 1. Ping test
            try
            {
                using (Ping ping = new Ping())
                {
                    PingReply reply = ping.Send(peerIp, 2500);
                    if (reply != null && reply.Status == IPStatus.Success)
                    {
                        res.PingSuccess = true;
                        res.PingMs = reply.RoundtripTime;
                        res.PingMessage = string.Format("پینگ موفق بود! زمان پاسخ: {0} میلی‌ثانیه", reply.RoundtripTime);
                    }
                    else
                    {
                        res.PingSuccess = false;
                        res.PingMessage = "پینگ ناموفق بود (" + (reply != null ? reply.Status.ToString() : "Timeout") + ").";
                        res.Recommendations.Add("در هر دو سیستم از تب «چک‌لیست و رفع مشکل» گزینه «مجوز پاسخ به پینگ (ICMP)» را فعال کنید و از یکسان بودن رنج IP (مثلاً 192.168.1.x یا 192.168.137.x) مطمئن شوید.");
                    }
                }
            }
            catch (Exception ex)
            {
                res.PingSuccess = false;
                res.PingMessage = "خطا در اجرای پینگ: " + ex.Message;
            }

            // 2. Net32 Control Port handshake
            PeerInfo peer = QueryPeerInfo(peerIp, 3500);
            if (peer != null)
            {
                res.ControlPortSuccess = true;
                res.RemoteInfo = peer;
                res.ControlMessage = string.Format("اتصال به Net32 سیستم مقابل برقرار شد ({0} - {1})", peer.MachineName, peer.OsName);
            }
            else
            {
                res.ControlPortSuccess = false;
                res.ControlMessage = "نرم‌افزار Net32 روی سیستم مقابل پاسخ نداد (مطمئن شوید Net32 روی سیستم مقابل باز است و پورت 43233 در فایروال باز است).";
                res.Recommendations.Add("نرم‌افزار Net32 را روی سیستم مقابل اجرا کنید و در تب چک‌لیست، «پورت‌های ارتباطی Net32» را اصلاح نمایید.");
            }

            // 3. Internet check
            res.LocalInternetOk = SystemInfoService.CheckInternetAccess();
            res.RemoteInternetOk = peer != null && peer.HasInternet;
            if (res.LocalInternetOk && res.RemoteInternetOk)
            {
                res.InternetMessage = "هر دو سیستم به اینترنت متصل هستند.";
            }
            else if (res.LocalInternetOk && !res.RemoteInternetOk)
            {
                res.InternetMessage = "این سیستم اینترنت دارد، اما سیستم مقابل اینترنت ندارد (یا Net32 متصل نشد).";
                if (_config.Scenario == ScenarioType.Server)
                    res.Recommendations.Add("برای اشتراک اینترنت به سیستم مقابل، از تب «آی‌پی و اشتراک اینترنت» گزینه ICS را فعال کنید و Gateway سیستم مقابل را روی آی‌پی این سیستم تنظیم کنید.");
            }
            else if (!res.LocalInternetOk && res.RemoteInternetOk)
            {
                res.InternetMessage = "سیستم مقابل اینترنت دارد اما این سیستم اینترنت ندارد.";
                res.Recommendations.Add("در تب «آی‌پی و اشتراک اینترنت»، Default Gateway این سیستم را روی آی‌پی سیستم مقابل (" + peerIp + ") و DNS را روی 8.8.8.8 تنظیم کنید.");
            }
            else
            {
                res.InternetMessage = "این سیستم دسترسی به اینترنت ندارد.";
            }

            // 4. SMB Port 445 & Win7 <-> Win10/11 compatibility check
            res.SmbPort445Open = SystemInfoService.IsTcpPortOpen(peerIp, 445, 2500);
            string localWg = SystemInfoService.GetWorkgroup();
            res.WorkgroupMatched = peer == null || string.Equals(localWg, peer.Workgroup, StringComparison.OrdinalIgnoreCase);

            bool localWin7 = SystemInfoService.IsWindows7();
            bool remoteWin7 = peer != null && peer.IsWindows7;
            res.Win7To10CrossOs = (peer != null) && (localWin7 != remoteWin7);

            if (res.SmbPort445Open)
            {
                CommandResult viewTest = CommandRunner.Run("net", "view \\\\" + peerIp, 5000);
                if (viewTest.Success)
                {
                    res.SmbMessage = "پورت اشتراک فایل (SMB 445) باز است و لیست پوشه‌های سیستم مقابل بدون خطای رمز قابل دسترسی است ✔";
                }
                else
                {
                    string hint = (peer != null && !string.IsNullOrEmpty(peer.WindowsUserHint)) ? peer.WindowsUserHint : (peerIp + "\\Username");
                    res.SmbMessage = "پورت 445 باز است و سیستم مقابل در حالت امن (نیازمند نام کاربری/رمز عبور) قرار دارد.";
                    res.Recommendations.Add("حالت امن (پیشنهادی): روی دکمه «🔐 اتصال امن با یوزر/رمز» کلیک کنید و با نام کاربری «" + hint + "» و رمز اصلی ویندوز مقابل (نه پین ۴ رقمی) متصل شوید.");
                    res.Recommendations.Add("حالت عمومی بدون رمز (اختیاری): اگر می‌خواهید بدون رمز متصل شوید، در تب «اشتراک پوشه» روی سیستم مقابل گزینه «فعال‌سازی دسترسی عمومی (Guest)» را بزنید.");
                }
            }
            else
            {
                res.SmbMessage = "پورت اشتراک فایل (SMB 445) سیستم مقابل بسته است یا توسط فایروال مسدود شده.";
                res.Recommendations.Add("روی سیستم مقابل در Net32 گزینه «مجوز اشتراک فایل (SMB 445)» و «سرویس‌های حیاتی شبکه» را در چک‌لیست رفع مشکل کنید.");
            }

            if (!res.WorkgroupMatched && peer != null)
            {
                res.Recommendations.Add(string.Format("نام Workgroup دو سیستم متفاوت است (این سیستم: {0} / سیستم مقابل: {1}). هر دو را روی WORKGROUP تنظیم کنید.", localWg, peer.Workgroup));
            }

            if (res.Win7To10CrossOs)
            {
                res.Recommendations.Add("ارتباط بین ویندوز 7 و ویندوز 10/11 شناسایی شد! حتماً در هر دو سیستم دکمه «رفع خودکار همه موارد» در تب چک‌لیست را بزنید (فعال‌سازی SMBv2، AllowInsecureGuestAuth و NTLMv2).");
            }

            return res;
        }

        public bool SendFileToPeer(string peerIp, string filePath, Action<int, double> progressCallback, out string message)
        {
            message = "";
            try
            {
                FileInfo fi = new FileInfo(filePath);
                if (!fi.Exists)
                {
                    message = "فایل انتخاب شده وجود ندارد.";
                    return false;
                }

                using (TcpClient client = new TcpClient())
                {
                    IAsyncResult ar = client.BeginConnect(peerIp, AppInfo.FileTransferTcpPort, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(5000, false) || !client.Connected)
                    {
                        message = "امکان اتصال به پورت انتقال فایل سیستم مقابل (43234) وجود ندارد. مطمئن شوید Net32 روی سیستم مقابل باز است.";
                        return false;
                    }
                    client.EndConnect(ar);
                    client.SendTimeout = 60000;
                    client.ReceiveTimeout = 60000;

                    NetworkStream stream = client.GetStream();
                    JavaScriptSerializer serializer = new JavaScriptSerializer();
                    Dictionary<string, object> meta = new Dictionary<string, object>();
                    meta["FileName"] = fi.Name;
                    meta["FileSize"] = fi.Length;
                    meta["SenderName"] = Environment.MachineName;

                    string header = serializer.Serialize(meta) + "\n";
                    byte[] headerBytes = Encoding.UTF8.GetBytes(header);
                    stream.Write(headerBytes, 0, headerBytes.Length);

                    StreamReader reader = new StreamReader(stream, Encoding.UTF8);
                    string ack = reader.ReadLine();
                    if (ack != "OK")
                    {
                        message = "سیستم مقابل آماده دریافت فایل نبود.";
                        return false;
                    }

                    byte[] buffer = new byte[65536];
                    long sent = 0;
                    Stopwatch sw = Stopwatch.StartNew();

                    using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read))
                    {
                        int n;
                        while ((n = fs.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            stream.Write(buffer, 0, n);
                            sent += n;
                            if (progressCallback != null && fi.Length > 0)
                            {
                                int pct = (int)((sent * 100L) / fi.Length);
                                double mbps = (sent / (1024.0 * 1024.0)) / Math.Max(0.05, sw.Elapsed.TotalSeconds);
                                progressCallback(pct, mbps);
                            }
                        }
                    }
                    sw.Stop();
                    double finalSpeed = (sent / (1024.0 * 1024.0)) / Math.Max(0.05, sw.Elapsed.TotalSeconds);
                    message = string.Format("فایل «{0}» با موفقیت ارسال شد! (سرعت میانگین: {1:0.0} MB/s)", fi.Name, finalSpeed);
                    return true;
                }
            }
            catch (Exception ex)
            {
                message = "خطا در ارسال فایل: " + ex.Message;
                return false;
            }
        }

        public bool RunSpeedTest(string peerIp, out double megabytesPerSec, out double megabitsPerSec, out string message)
        {
            megabytesPerSec = 0;
            megabitsPerSec = 0;
            message = "";

            const int testSize = 8 * 1024 * 1024; // 8 MB
            try
            {
                using (TcpClient client = new TcpClient())
                {
                    IAsyncResult ar = client.BeginConnect(peerIp, AppInfo.ControlTcpPort, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(4000, false) || !client.Connected)
                    {
                        message = "اتصال به Net32 سیستم مقابل برای تست سرعت برقرار نشد.";
                        return false;
                    }
                    client.EndConnect(ar);
                    client.ReceiveTimeout = 30000;
                    client.SendTimeout = 30000;

                    NetworkStream stream = client.GetStream();
                    StreamWriter writer = new StreamWriter(stream, Encoding.UTF8);
                    writer.AutoFlush = true;
                    StreamReader reader = new StreamReader(stream, Encoding.UTF8);

                    writer.WriteLine("SPEEDTEST|" + testSize);
                    string ready = reader.ReadLine();
                    if (ready != "READY")
                    {
                        message = "سیستم مقابل آماده تست سرعت نبود.";
                        return false;
                    }

                    byte[] chunk = new byte[65536];
                    for (int i = 0; i < chunk.Length; i++) chunk[i] = (byte)(i % 251);

                    Stopwatch sw = Stopwatch.StartNew();
                    int sent = 0;
                    while (sent < testSize)
                    {
                        int toSend = Math.Min(chunk.Length, testSize - sent);
                        stream.Write(chunk, 0, toSend);
                        sent += toSend;
                    }
                    string done = reader.ReadLine();
                    sw.Stop();

                    double secs = Math.Max(0.01, sw.Elapsed.TotalSeconds);
                    megabytesPerSec = (testSize / (1024.0 * 1024.0)) / secs;
                    megabitsPerSec = megabytesPerSec * 8.0;

                    message = string.Format("سرعت واقعی شبکه محلی: {0:0.0} Mbps ({1:0.0} MB/s)", megabitsPerSec, megabytesPerSec);
                    return true;
                }
            }
            catch (Exception ex)
            {
                message = "خطا در تست سرعت: " + ex.Message;
                return false;
            }
        }
    }
}
