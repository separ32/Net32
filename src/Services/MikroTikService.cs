using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using Net32.Models;

namespace Net32.Services
{
    public class MikroTikService
    {
        public static List<string> DetectPotentialMikroTikRouters()
        {
            List<string> candidates = new List<string>();
            List<AdapterInfo> adapters = NetworkConfigService.GetNetworkAdapters();
            foreach (AdapterInfo a in adapters)
            {
                if (!string.IsNullOrEmpty(a.Gateway) && !candidates.Contains(a.Gateway))
                    candidates.Add(a.Gateway);
            }
            if (!candidates.Contains("192.168.88.1")) candidates.Add("192.168.88.1");

            List<string> found = new List<string>();
            foreach (string ip in candidates)
            {
                bool winbox = SystemInfoService.IsTcpPortOpen(ip, 8291, 900);
                bool api = SystemInfoService.IsTcpPortOpen(ip, 8728, 900);
                if (winbox || api)
                {
                    found.Add(string.Format("{0} (Winbox 8291: {1} | API 8728: {2})",
                        ip, winbox ? "باز ✔" : "بسته", api ? "باز ✔" : "بسته"));
                }
            }
            return found;
        }

        public static string RunApiCommand(string host, int port, string user, string password, string command)
        {
            StringBuilder output = new StringBuilder();
            try
            {
                using (TcpClient client = new TcpClient())
                {
                    IAsyncResult ar = client.BeginConnect(host, port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(4000, false) || !client.Connected)
                    {
                        return "✖ اتصال به پورت API میکروتیک (" + host + ":" + port + ") برقرار نشد.\nنکته: در Winbox مطمئن شوید در مسیر IP -> Services سرویس api (پورت 8728) فعال (Enabled) است.";
                    }
                    client.EndConnect(ar);
                    client.ReceiveTimeout = 6000;
                    client.SendTimeout = 6000;

                    NetworkStream stream = client.GetStream();

                    // RouterOS v6.43+ & v7.x API Login
                    SendSentence(stream, new string[]
                    {
                        "/login",
                        "=name=" + (user ?? "admin"),
                        "=password=" + (password ?? "")
                    });

                    List<List<string>> loginResp = ReadResponse(stream);
                    foreach (List<string> s in loginResp)
                    {
                        if (s.Count > 0 && s[0] == "!trap")
                        {
                            return "✖ خطای ورود به میکروتیک (نام کاربری یا رمز عبور اشتباه است):\n" + string.Join(" ", s.ToArray());
                        }
                    }

                    // Execute requested API command
                    string cleanCmd = (command ?? "/system/resource/print").Trim();
                    string[] parts = cleanCmd.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    SendSentence(stream, parts);

                    List<List<string>> resp = ReadResponse(stream);
                    int row = 0;
                    foreach (List<string> sentence in resp)
                    {
                        if (sentence.Count == 0) continue;
                        if (sentence[0] == "!re")
                        {
                            row++;
                            output.AppendLine("── مورد #" + row + " ─────────────────────────");
                            for (int i = 1; i < sentence.Count; i++)
                            {
                                string w = sentence[i].TrimStart('=');
                                int eq = w.IndexOf('=');
                                if (eq > 0)
                                    output.AppendLine("  " + w.Substring(0, eq) + ": " + w.Substring(eq + 1));
                                else
                                    output.AppendLine("  " + w);
                            }
                        }
                        else if (sentence[0] == "!trap")
                        {
                            output.AppendLine("⚠ خطای RouterOS: " + string.Join(" ", sentence.ToArray()));
                        }
                    }

                    if (row == 0 && output.Length == 0)
                        output.AppendLine("✔ دستور اجرا شد (نتیجه خالی).");
                }
            }
            catch (Exception ex)
            {
                return "✖ خطا در ارتباط با میکروتیک: " + ex.Message;
            }
            return output.ToString();
        }

        private static void SendSentence(NetworkStream stream, string[] words)
        {
            foreach (string word in words)
            {
                byte[] data = Encoding.UTF8.GetBytes(word);
                WriteLength(stream, data.Length);
                stream.Write(data, 0, data.Length);
            }
            stream.WriteByte(0);
            stream.Flush();
        }

        private static void WriteLength(NetworkStream stream, int len)
        {
            if (len < 0x80)
            {
                stream.WriteByte((byte)len);
            }
            else if (len < 0x4000)
            {
                len |= 0x8000;
                stream.WriteByte((byte)((len >> 8) & 0xFF));
                stream.WriteByte((byte)(len & 0xFF));
            }
            else if (len < 0x200000)
            {
                len |= 0xC00000;
                stream.WriteByte((byte)((len >> 16) & 0xFF));
                stream.WriteByte((byte)((len >> 8) & 0xFF));
                stream.WriteByte((byte)(len & 0xFF));
            }
            else
            {
                uint ulen = ((uint)len) | 0xE0000000u;
                stream.WriteByte((byte)((ulen >> 24) & 0xFF));
                stream.WriteByte((byte)((ulen >> 16) & 0xFF));
                stream.WriteByte((byte)((ulen >> 8) & 0xFF));
                stream.WriteByte((byte)(ulen & 0xFF));
            }
        }

        private static List<List<string>> ReadResponse(NetworkStream stream)
        {
            List<List<string>> sentences = new List<List<string>>();
            while (true)
            {
                List<string> sentence = new List<string>();
                while (true)
                {
                    int len = ReadLength(stream);
                    if (len <= 0) break;
                    byte[] buf = new byte[len];
                    int read = 0;
                    while (read < len)
                    {
                        int n = stream.Read(buf, read, len - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    sentence.Add(Encoding.UTF8.GetString(buf, 0, read));
                }
                if (sentence.Count > 0)
                {
                    sentences.Add(sentence);
                    if (sentence[0] == "!done" || sentence[0] == "!fatal")
                        break;
                }
                else
                {
                    break;
                }
            }
            return sentences;
        }

        private static int ReadLength(NetworkStream stream)
        {
            int b = stream.ReadByte();
            if (b < 0) return -1;
            if ((b & 0x80) == 0) return b;
            if ((b & 0xC0) == 0x80)
            {
                int b2 = stream.ReadByte();
                return ((b & ~0xC0) << 8) | b2;
            }
            if ((b & 0xE0) == 0xC0)
            {
                int b2 = stream.ReadByte();
                int b3 = stream.ReadByte();
                return ((b & ~0xE0) << 16) | (b2 << 8) | b3;
            }
            if ((b & 0xF0) == 0xE0)
            {
                int b2 = stream.ReadByte();
                int b3 = stream.ReadByte();
                int b4 = stream.ReadByte();
                return ((b & ~0xF0) << 24) | (b2 << 16) | (b3 << 8) | b4;
            }
            return 0;
        }
    }
}
