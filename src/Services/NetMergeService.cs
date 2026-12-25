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

namespace Net32.Services
{
    public class MergeAdapterInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string IpAddress { get; set; }
        public string Gateway { get; set; }
        public string TypeLabel { get; set; }
        public bool Enabled { get; set; }
        public long ActiveConnections;
        public long TotalConnections;
        public double DownloadMbps { get; set; }
        public double UploadMbps { get; set; }
        public long LastBytesReceived { get; set; }
        public long LastBytesSent { get; set; }
        public DateTime LastSampleTime { get; set; }
    }

    public static class NetMergeService
    {
        public const int DefaultListenPort = 1089;
        private const string OfficialNetMergeApi = "https://api.github.com/repos/net-merge/net-merge/releases/latest";

        private static readonly object _lock = new object();
        private static readonly List<MergeAdapterInfo> _adapters = new List<MergeAdapterInfo>();
        private static TcpListener _listener;
        private static volatile bool _running;
        private static int _rrIndex;
        private static long _totalRequests;
        private static Process _officialProc;

        public static bool IsRunning { get { return _running; } }
        public static long TotalRequests { get { return Interlocked.Read(ref _totalRequests); } }

        public static string OfficialDir
        {
            get
            {
                string d = Path.Combine(AppInfo.DataDirectory, "NetMerge");
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
                return d;
            }
        }

        public static List<MergeAdapterInfo> RefreshAdapters()
        {
            Dictionary<string, MergeAdapterInfo> prev = new Dictionary<string, MergeAdapterInfo>();
            lock (_lock)
            {
                foreach (MergeAdapterInfo a in _adapters) prev[a.Id] = a;
            }

            List<MergeAdapterInfo> fresh = new List<MergeAdapterInfo>();
            DateTime now = DateTime.UtcNow;

            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                string descLower = (nic.Description ?? "").ToLowerInvariant();
                if (descLower.Contains("virtual") || descLower.Contains("vmware") ||
                    descLower.Contains("vbox") || descLower.Contains("hyper-v") ||
                    descLower.Contains("loopback") || descLower.Contains("vethernet"))
                    continue;

                IPInterfaceProperties props = nic.GetIPProperties();
                string ipv4 = null;
                foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                {
                    if (ua.Address.AddressFamily == AddressFamily.InterNetwork &&
                        !IPAddress.IsLoopback(ua.Address) &&
                        !ua.Address.ToString().StartsWith("169.254."))
                    {
                        ipv4 = ua.Address.ToString();
                        break;
                    }
                }
                if (string.IsNullOrEmpty(ipv4)) continue;

                string gw = "";
                foreach (GatewayIPAddressInformation g in props.GatewayAddresses)
                {
                    if (g.Address != null && g.Address.AddressFamily == AddressFamily.InterNetwork &&
                        g.Address.ToString() != "0.0.0.0")
                    {
                        gw = g.Address.ToString();
                        break;
                    }
                }
                if (string.IsNullOrEmpty(gw)) continue;

                long rx = 0, tx = 0;
                try
                {
                    IPv4InterfaceStatistics stats = nic.GetIPv4Statistics();
                    rx = stats.BytesReceived;
                    tx = stats.BytesSent;
                }
                catch { }

                string typeLabel = "Ethernet / LAN";
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) typeLabel = "Wi-Fi";
                else if (descLower.Contains("usb") || descLower.Contains("rndis") || descLower.Contains("apple mobile") || descLower.Contains("android")) typeLabel = "USB Phone Tether";
                else if (descLower.Contains("mobile") || descLower.Contains("cellular") || descLower.Contains("wwan")) typeLabel = "Cellular / Modem";

                MergeAdapterInfo item = new MergeAdapterInfo
                {
                    Id = nic.Id,
                    Name = nic.Name,
                    Description = nic.Description,
                    IpAddress = ipv4,
                    Gateway = gw,
                    TypeLabel = typeLabel,
                    Enabled = true,
                    LastBytesReceived = rx,
                    LastBytesSent = tx,
                    LastSampleTime = now
                };

                if (prev.ContainsKey(nic.Id))
                {
                    MergeAdapterInfo old = prev[nic.Id];
                    item.Enabled = old.Enabled;
                    item.ActiveConnections = old.ActiveConnections;
                    item.TotalConnections = old.TotalConnections;
                    double secs = (now - old.LastSampleTime).TotalSeconds;
                    if (secs >= 0.3)
                    {
                        long drx = Math.Max(0, rx - old.LastBytesReceived);
                        long dtx = Math.Max(0, tx - old.LastBytesSent);
                        item.DownloadMbps = (drx * 8.0) / (secs * 1000000.0);
                        item.UploadMbps = (dtx * 8.0) / (secs * 1000000.0);
                    }
                    else
                    {
                        item.DownloadMbps = old.DownloadMbps;
                        item.UploadMbps = old.UploadMbps;
                    }
                }

                fresh.Add(item);
            }

            lock (_lock)
            {
                _adapters.Clear();
                _adapters.AddRange(fresh);
                return new List<MergeAdapterInfo>(_adapters);
            }
        }

        public static void SetAdapterEnabled(string adapterId, bool enabled)
        {
            lock (_lock)
            {
                foreach (MergeAdapterInfo a in _adapters)
                {
                    if (a.Id == adapterId)
                    {
                        a.Enabled = enabled;
                        break;
                    }
                }
            }
        }

        public static bool StartMerging(int port, bool setSystemProxy, Action<string> onLog, out string error)
        {
            error = "";
            if (_running) return true;

            List<MergeAdapterInfo> current = RefreshAdapters();
            int enabledCount = 0;
            foreach (MergeAdapterInfo a in current) if (a.Enabled) enabledCount++;

            if (enabledCount == 0)
            {
                error = "هیچ کارت شبکه فعالی با Gateway اینترنت پیدا نشد.";
                return false;
            }

            try
            {
                _listener = new TcpListener(IPAddress.Loopback, port);
                _listener.Start(128);
                _running = true;

                Thread acceptThread = new Thread(delegate() { AcceptLoop(onLog); });
                acceptThread.IsBackground = true;
                acceptThread.Start();

                if (setSystemProxy)
                {
                    string pMsg;
                    FreeAccessService.SetWindowsSystemProxy(true, "127.0.0.1:" + port, true, out pMsg);
                    if (onLog != null) onLog("✔ " + pMsg);
                }

                if (onLog != null)
                {
                    onLog(string.Format("✔ ادغام اتصال‌ها (NetMerge) روی 127.0.0.1:{0} با {1} کارت شبکه فعال شد.", port, enabledCount));
                    if (enabledCount < 2)
                    {
                        onLog("نکته: برای چندبرابر شدن سرعت دانلود، یک اینترنت دوم هم وصل کنید (مثلاً Wi-Fi + کابل LAN یا USB Tethering گوشی) و لیست را بروزرسانی کنید.");
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                _running = false;
                error = "خطا در راه‌اندازی سرور ادغام اتصال: " + ex.Message;
                return false;
            }
        }

        public static void StopMerging(bool disableSystemProxy, Action<string> onLog)
        {
            _running = false;
            try
            {
                if (_listener != null)
                {
                    _listener.Stop();
                    _listener = null;
                }
            }
            catch { }

            if (disableSystemProxy)
            {
                string pMsg;
                FreeAccessService.SetWindowsSystemProxy(false, "", true, out pMsg);
                if (onLog != null) onLog("✔ " + pMsg);
            }
            if (onLog != null) onLog("ادغام اتصال‌ها متوقف شد.");
        }

        private static void AcceptLoop(Action<string> onLog)
        {
            while (_running)
            {
                try
                {
                    TcpClient client = _listener.AcceptTcpClient();
                    client.NoDelay = true;
                    ThreadPool.QueueUserWorkItem(delegate { HandleClient(client); });
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        private static List<MergeAdapterInfo> GetOrderedCandidates()
        {
            List<MergeAdapterInfo> enabled = new List<MergeAdapterInfo>();
            lock (_lock)
            {
                foreach (MergeAdapterInfo a in _adapters)
                {
                    if (a.Enabled) enabled.Add(a);
                }
            }
            if (enabled.Count <= 1) return enabled;

            int start = Math.Abs(Interlocked.Increment(ref _rrIndex)) % enabled.Count;
            List<MergeAdapterInfo> ordered = new List<MergeAdapterInfo>(enabled.Count);
            for (int i = 0; i < enabled.Count; i++)
            {
                ordered.Add(enabled[(start + i) % enabled.Count]);
            }
            return ordered;
        }

        private static TcpClient ConnectBound(string host, int port, out MergeAdapterInfo chosen)
        {
            chosen = null;
            List<MergeAdapterInfo> candidates = GetOrderedCandidates();
            if (candidates.Count == 0) return null;

            IPAddress[] ips = null;
            IPAddress parsed;
            if (IPAddress.TryParse(host, out parsed))
            {
                ips = new IPAddress[] { parsed };
            }
            else
            {
                try
                {
                    IPAddress[] all = Dns.GetHostAddresses(host);
                    List<IPAddress> v4 = new List<IPAddress>();
                    foreach (IPAddress ip in all)
                    {
                        if (ip.AddressFamily == AddressFamily.InterNetwork) v4.Add(ip);
                    }
                    ips = v4.Count > 0 ? v4.ToArray() : all;
                }
                catch
                {
                    return null;
                }
            }
            if (ips == null || ips.Length == 0) return null;

            foreach (MergeAdapterInfo adapter in candidates)
            {
                try
                {
                    IPAddress localIp = IPAddress.Parse(adapter.IpAddress);
                    TcpClient remote = new TcpClient(new IPEndPoint(localIp, 0));
                    remote.NoDelay = true;
                    IAsyncResult ar = remote.BeginConnect(ips[0], port, null, null);
                    if (ar.AsyncWaitHandle.WaitOne(4500, false) && remote.Connected)
                    {
                        remote.EndConnect(ar);
                        chosen = adapter;
                        Interlocked.Increment(ref adapter.ActiveConnections);
                        Interlocked.Increment(ref adapter.TotalConnections);
                        Interlocked.Increment(ref _totalRequests);
                        return remote;
                    }
                    try { remote.Close(); } catch { }
                }
                catch { }
            }
            return null;
        }

        private static void HandleClient(TcpClient client)
        {
            MergeAdapterInfo used = null;
            TcpClient remote = null;
            try
            {
                client.ReceiveTimeout = 15000;
                NetworkStream cs = client.GetStream();

                int firstByte = cs.ReadByte();
                if (firstByte < 0) return;

                if (firstByte == 0x05)
                {
                    // SOCKS5 handshake
                    HandleSocks5(cs, out remote, out used);
                    return;
                }

                // HTTP / HTTPS CONNECT
                List<byte> headerBytes = new List<byte>(512);
                headerBytes.Add((byte)firstByte);
                int b;
                while (headerBytes.Count < 16384 && (b = cs.ReadByte()) >= 0)
                {
                    headerBytes.Add((byte)b);
                    int n = headerBytes.Count;
                    if (n >= 4 && headerBytes[n - 4] == '\r' && headerBytes[n - 3] == '\n' &&
                        headerBytes[n - 2] == '\r' && headerBytes[n - 1] == '\n')
                        break;
                }

                string headerText = Encoding.ASCII.GetString(headerBytes.ToArray());
                int crlf = headerText.IndexOf("\r\n");
                if (crlf <= 0) return;
                string firstLine = headerText.Substring(0, crlf);
                string[] parts = firstLine.Split(' ');
                if (parts.Length < 3) return;

                string method = parts[0].ToUpperInvariant();
                string target = parts[1];

                if (method == "CONNECT")
                {
                    string host = target;
                    int port = 443;
                    int colon = target.LastIndexOf(':');
                    if (colon > 0)
                    {
                        host = target.Substring(0, colon);
                        int.TryParse(target.Substring(colon + 1), out port);
                    }

                    remote = ConnectBound(host, port, out used);
                    if (remote == null)
                    {
                        byte[] errResp = Encoding.ASCII.GetBytes("HTTP/1.1 502 Bad Gateway\r\n\r\n");
                        cs.Write(errResp, 0, errResp.Length);
                        return;
                    }

                    byte[] okResp = Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established\r\n\r\n");
                    cs.Write(okResp, 0, okResp.Length);
                    RelayBidirectional(client, remote);
                }
                else
                {
                    // Plain HTTP request
                    Uri uri;
                    string host = "";
                    int port = 80;
                    if (Uri.TryCreate(target, UriKind.Absolute, out uri))
                    {
                        host = uri.Host;
                        port = uri.Port;
                    }
                    else
                    {
                        string[] lines = headerText.Split(new string[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                        foreach (string ln in lines)
                        {
                            if (ln.StartsWith("Host:", StringComparison.OrdinalIgnoreCase))
                            {
                                string hv = ln.Substring(5).Trim();
                                int c = hv.IndexOf(':');
                                if (c > 0) { host = hv.Substring(0, c); int.TryParse(hv.Substring(c + 1), out port); }
                                else host = hv;
                                break;
                            }
                        }
                    }

                    if (string.IsNullOrEmpty(host)) return;
                    remote = ConnectBound(host, port, out used);
                    if (remote == null)
                    {
                        byte[] errResp = Encoding.ASCII.GetBytes("HTTP/1.1 502 Bad Gateway\r\n\r\n");
                        cs.Write(errResp, 0, errResp.Length);
                        return;
                    }

                    NetworkStream rs = remote.GetStream();
                    byte[] raw = headerBytes.ToArray();
                    rs.Write(raw, 0, raw.Length);
                    RelayBidirectional(client, remote);
                }
            }
            catch { }
            finally
            {
                if (used != null) Interlocked.Decrement(ref used.ActiveConnections);
                try { if (remote != null) remote.Close(); } catch { }
                try { client.Close(); } catch { }
            }
        }

        private static void HandleSocks5(NetworkStream cs, out TcpClient remote, out MergeAdapterInfo used)
        {
            remote = null;
            used = null;
            int nMethods = cs.ReadByte();
            if (nMethods <= 0) return;
            byte[] methods = new byte[nMethods];
            ReadExact(cs, methods, nMethods);
            cs.Write(new byte[] { 0x05, 0x00 }, 0, 2);

            byte[] req = new byte[4];
            if (!ReadExact(cs, req, 4) || req[1] != 0x01) return; // CONNECT only

            string host = "";
            if (req[3] == 0x01)
            {
                byte[] ipb = new byte[4];
                if (!ReadExact(cs, ipb, 4)) return;
                host = new IPAddress(ipb).ToString();
            }
            else if (req[3] == 0x03)
            {
                int len = cs.ReadByte();
                if (len <= 0) return;
                byte[] db = new byte[len];
                if (!ReadExact(cs, db, len)) return;
                host = Encoding.ASCII.GetString(db);
            }
            else return;

            byte[] pb = new byte[2];
            if (!ReadExact(cs, pb, 2)) return;
            int port = (pb[0] << 8) | pb[1];

            remote = ConnectBound(host, port, out used);
            if (remote == null)
            {
                cs.Write(new byte[] { 0x05, 0x05, 0x00, 0x01, 0, 0, 0, 0, 0, 0 }, 0, 10);
                return;
            }

            cs.Write(new byte[] { 0x05, 0x00, 0x00, 0x01, 0, 0, 0, 0, 0, 0 }, 0, 10);
            RelayStreams(cs, remote.GetStream());
        }

        private static bool ReadExact(Stream s, byte[] buf, int count)
        {
            int off = 0;
            while (off < count)
            {
                int r = s.Read(buf, off, count - off);
                if (r <= 0) return false;
                off += r;
            }
            return true;
        }

        private static void RelayBidirectional(TcpClient a, TcpClient b)
        {
            a.ReceiveTimeout = 0;
            b.ReceiveTimeout = 0;
            RelayStreams(a.GetStream(), b.GetStream());
        }

        private static void RelayStreams(NetworkStream s1, NetworkStream s2)
        {
            ManualResetEvent done = new ManualResetEvent(false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { CopyStream(s1, s2); }
                catch { }
                finally { try { done.Set(); } catch { } }
            });
            try { CopyStream(s2, s1); }
            catch { }
            done.WaitOne(1500);
        }

        private static void CopyStream(Stream src, Stream dst)
        {
            byte[] buf = new byte[16384];
            int n;
            while ((n = src.Read(buf, 0, buf.Length)) > 0)
            {
                dst.Write(buf, 0, n);
            }
        }

        // ============================================================
        // Windows Route Metric Equalizer + Official net-merge Portable
        // ============================================================

        public static string EqualizeAdapterMetrics(bool equalize)
        {
            StringBuilder sb = new StringBuilder();
            List<MergeAdapterInfo> list = RefreshAdapters();
            foreach (MergeAdapterInfo a in list)
            {
                if (equalize && !a.Enabled) continue;
                string cmd = equalize
                    ? string.Format("interface ipv4 set interface \"{0}\" metric=10", a.Name)
                    : string.Format("interface ipv4 set interface \"{0}\" metric=automatic", a.Name);
                CommandResult r = CommandRunner.Run("netsh", cmd, 6000);
                sb.AppendLine(string.Format("{0} {1}: {2}", r.ExitCode == 0 ? "✔" : "⚠", a.Name, equalize ? "Metric=10 (تراز شد)" : "Metric=Automatic (بازگردانده شد)"));
            }
            return sb.Length > 0 ? sb.ToString().Trim() : "کارت شبکه فعالی یافت نشد.";
        }

        public static bool DownloadAndLaunchOfficialNetMerge(Action<string> onStatus, out string error)
        {
            error = "";
            try
            {
                string exePath = Path.Combine(OfficialDir, "net-merge.exe");
                if (!File.Exists(exePath))
                {
                    UpdateService.EnsureTls12();
                    if (onStatus != null) onStatus("در حال دریافت آخرین نسخه رسمی net-merge-portable.zip از گیت‌هاب...");

                    string url = null;
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(OfficialNetMergeApi);
                    req.UserAgent = "Net32/" + AppInfo.Version;
                    req.Timeout = 15000;
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (StreamReader sr = new StreamReader(resp.GetResponseStream()))
                    {
                        JavaScriptSerializer ser = new JavaScriptSerializer();
                        Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(sr.ReadToEnd());
                        if (root != null && root.ContainsKey("assets") && root["assets"] is System.Collections.ArrayList)
                        {
                            foreach (object o in (System.Collections.ArrayList)root["assets"])
                            {
                                Dictionary<string, object> a = o as Dictionary<string, object>;
                                if (a == null) continue;
                                string name = a.ContainsKey("name") && a["name"] != null ? a["name"].ToString() : "";
                                if (name.Equals("net-merge-portable.zip", StringComparison.OrdinalIgnoreCase))
                                {
                                    url = a["browser_download_url"].ToString();
                                    break;
                                }
                            }
                        }
                    }

                    if (string.IsNullOrEmpty(url))
                    {
                        error = "فایل net-merge-portable.zip در ریلیز گیت‌هاب یافت نشد.";
                        return false;
                    }

                    string zip = Path.Combine(OfficialDir, "net-merge-portable.zip");
                    if (File.Exists(zip)) File.Delete(zip);
                    using (WebClient wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "Net32/" + AppInfo.Version);
                        wc.DownloadFile(url, zip);
                    }

                    if (onStatus != null) onStatus("در حال استخراج net-merge...");
                    string ps = string.Format("Expand-Archive -Path '{0}' -DestinationPath '{1}' -Force",
                        zip.Replace("'", "''"), OfficialDir.Replace("'", "''"));
                    CommandRunner.Run("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps + "\"", 20000);
                    try { File.Delete(zip); } catch { }
                }

                if (!File.Exists(exePath))
                {
                    string[] exes = Directory.GetFiles(OfficialDir, "*net-merge*.exe", SearchOption.AllDirectories);
                    if (exes.Length > 0) exePath = exes[0];
                }

                if (!File.Exists(exePath))
                {
                    error = "فایل اجرایی net-merge.exe پس از استخراج یافت نشد.";
                    return false;
                }

                _officialProc = Process.Start(new ProcessStartInfo(exePath) { WorkingDirectory = Path.GetDirectoryName(exePath), UseShellExecute = true });
                if (onStatus != null) onStatus("✔ موتور رسمی net-merge اجرا شد (کنار ساعت ویندوز قابل مشاهده است).");
                return true;
            }
            catch (Exception ex)
            {
                error = "خطا در اجرای net-merge رسمی: " + ex.Message;
                return false;
            }
        }
    }
}
