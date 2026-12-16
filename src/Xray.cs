using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Threading;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Row = System.Collections.Generic.Dictionary<string, string>;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace QZ
{
    class Node
    {
        public string Name, Key, Skip, HostKey;
        public object Outbound;
        public int Port;
        public string Tag => "n" + Key.Substring(0, 24);

        static Row Extra(string s) => string.IsNullOrEmpty(s) ? new Row() : J.Parse<Row>(s);
        public static List<Node> Read(List<Row> rows)
        {
            var list = new List<Node>();
            foreach (var r in rows)
            {
                var node = new Node
                {
                    Name = r.Get("Remarks"),
                    HostKey = J.Hash(r.Get("Address")),
                    Key = J.Hash(r.Get("IndexId"))
                };
                try
                {
                    node.Outbound = Build(r);
                    node.Key = J.Hash(J.Text(node.Outbound));
                }
                catch (Hint e)
                {
                    node.Skip = e.Message;
                }
                catch
                {
                    node.Skip = "配置格式不兼容";
                }

                if (!list.Any(x => x.Key == node.Key))
                    list.Add(node);
            }

            return list;
        }

        static object Build(Row r)
        {
            int type = r.Int("ConfigType"), port = r.Int("Port");
            string address = r.Get("Address"), pass = r.Get("Password"), security = r.Get("StreamSecurity"), net = r.Get("Network");
            if (type != 5 && type != 6 && type != 7)
                throw new Hint("暂不支持此协议");
            if (port < 1 || port > 65535 || pass.Length < 2 || string.IsNullOrWhiteSpace(address) || address == "localhost" || (IPAddress.TryParse(address, out var ip) && IPAddress.IsLoopback(ip)))
                throw new Hint("信息行或无效节点");
            if (new[]
            {
                "Cert",
                "CertSha",
                "EchConfigList",
                "Finalmask",
                "VerifyPeerCertByName",
                "Ports"
            }.Any(k => r.Get(k) != "") || r.Get("AllowInsecure").Equals("true", StringComparison.OrdinalIgnoreCase))
                throw new Hint("需额外的证书或传输设置");
            var p = Extra(r.Get("ProtoExtra"));
            var t = Extra(r.Get("TransportExtra"));
            string protocol = type == 5 ? "vless" : type == 6 ? "trojan" : "hysteria";
            var settings = new Map
            {
                {
                    "address",
                    address
                },
                {
                    "port",
                    port
                }
            };
            var stream = new Map();
            object mux = new
            {
                enabled = false,
                concurrency = -1
            };
            if (type == 5)
            {
                settings["id"] = pass;
                settings["email"] = "t@t.tt";
                settings["encryption"] = p.Get("VlessEncryption") == "" ? "none" : p.Get("VlessEncryption");
                if (p.Get("Flow") != "")
                    settings["flow"] = p["Flow"];
            }
            else if (type == 6)
            {
                settings["password"] = pass;
                settings["level"] = 1;
                settings["ota"] = false;
            }
            else
            {
                if (p.Get("Ports") != "" || security != "tls")
                    throw new Hint("暂不支持跳端口或非 TLS");
                net = "hysteria";
                settings["version"] = 2;
                mux = new
                {
                    enabled = false
                };
                stream["hysteriaSettings"] = new
                {
                    version = 2,
                    auth = pass
                };
                var fm = new Map();
                if (p.Get("SalamanderPass") != "")
                    fm["udp"] = new[]
                    {
                        new
                        {
                            type = "salamander",
                            settings = new
                            {
                                password = p["SalamanderPass"]
                            }
                        }
                    };
                fm["quicParams"] = new
                {
                    congestion = "brutal",
                    brutalUp = "100mbps",
                    brutalDown = "100mbps"
                };
                stream["finalmask"] = fm;
            }

            if (net == "tcp" || net == "")
                net = "raw";
            stream["network"] = net;
            stream["security"] = security;
            if (security == "tls")
            {
                var tls = new Map();
                if (r.Get("Sni") != "")
                    tls["serverName"] = r["Sni"];
                if (r.Get("Alpn") != "")
                    tls["alpn"] = r["Alpn"].Split(',');
                if (r.Get("Fingerprint") != "")
                    tls["fingerprint"] = r["Fingerprint"];
                stream["tlsSettings"] = tls;
            }
            else if (security == "reality")
            {
                stream["realitySettings"] = new
                {
                    serverName = r.Get("Sni"),
                    fingerprint = r.Get("Fingerprint"),
                    show = false,
                    publicKey = r.Get("PublicKey"),
                    shortId = r.Get("ShortId"),
                    spiderX = r.Get("SpiderX"),
                    mldsa65Verify = r.Get("Mldsa65Verify")
                };
            }
            else
                throw new Hint("仅支持 TLS 或 Reality");
            if (net == "xhttp")
            {
                if (t.Get("XhttpExtra") != "")
                    throw new Hint("含自定义 XHTTP 参数");
                stream["xhttpSettings"] = new
                {
                    path = t.Get("Path"),
                    host = t.Get("Host"),
                    mode = t.Get("XhttpMode") == "" ? "auto" : t["XhttpMode"]
                };
            }
            else if (net == "raw" && t.Get("RawHeaderType") == "http")
            {
                var headers = new Map
                {
                    {
                        "Host",
                        t.Get("Host").Split(',')
                    },
                    {
                        "User-Agent",
                        new string[0]
                    },
                    {
                        "Accept-Encoding",
                        new[]
                        {
                            "gzip, deflate"
                        }
                    },
                    {
                        "Connection",
                        new[]
                        {
                            "keep-alive"
                        }
                    },
                    {
                        "Pragma",
                        "no-cache"
                    }
                };
                stream["rawSettings"] = new
                {
                    header = new
                    {
                        type = "http",
                        request = new
                        {
                            version = "1.1",
                            method = "GET",
                            path = t.Get("Path").Split(','),
                            headers
                        }
                    }
                };
            }
            else if (net == "raw" && t.Get("RawHeaderType") != "" && t.Get("RawHeaderType") != "none")
                throw new Hint("不支持此 TCP 头");
            else if (net != "raw" && net != "hysteria")
                throw new Hint("暂不支持该传输方式");
            return new
            {
                protocol,
                settings,
                streamSettings = stream,
                mux
            };
        }
    }

    // 只管理自己创建的内核。宿主进程被意外结束时由 Windows 回收子进程。
    sealed class Core : IDisposable
    {
        [DllImport("kernel32.dll")]
        static extern IntPtr CreateJobObject(IntPtr attr, string name);
        [DllImport("kernel32.dll")]
        static extern bool SetInformationJobObject(IntPtr job, int info, byte[] data, int length);
        [DllImport("kernel32.dll")]
        static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr h);
        IntPtr job;
        Process child;
        public int Pid => child.Id;
        public bool Alive => child != null && !child.HasExited;
        public long Memory => Alive ? child.WorkingSet64 : 0;

        public static string Version(string exe)
        {
            using (var p = Process.Start(Info(exe, "version")))
            {
                if (!p.WaitForExit(3500))
                {
                    p.Kill();
                    throw new Hint("内核启动超时，请检查 Xray。");
                }

                string s = p.StandardOutput.ReadLine() ?? "";
                var m = Regex.Match(s, @"^Xray (\d+\.\d+\.\d+)");
                if (!m.Success || new System.Version(m.Groups[1].Value) < new System.Version(26, 11, 9))
                    throw new Hint("需要 Xray 26.11.9 或更高版本，建议在 v2rayN 内更新。");
                return m.Value;
            }
        }

        static ProcessStartInfo Info(string exe, string args) => new ProcessStartInfo(exe, args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(exe),
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        public static object Config(List<Node> nodes, string user, string pass)
        {
            var ins = new List<object>();
            var outs = new List<object>
            {
                new
                {
                    protocol = "blackhole",
                    tag = "blocked"
                }
            };
            var rules = new List<object>();
            var taken = new HashSet<int>();
            foreach (var n in nodes)
            {
                do
                {
                    n.Port = J.FreePort();
                }
                while (!taken.Add(n.Port));
                ins.Add(new { tag = "in" + n.Tag, listen = "127.0.0.1", port = n.Port, protocol = "socks", settings = new { auth = "password", accounts = new[] { new { user, pass } }, udp = true, ip = "127.0.0.1" } });
                var o = J.Parse<Map>(J.Text(n.Outbound));
                o["tag"] = n.Tag;
                outs.Add(o);
                rules.Add(new { type = "field", inboundTag = new[] { "in" + n.Tag }, outboundTag = n.Tag });
            }

            return new
            {
                log = new
                {
                    loglevel = "none"
                },
                inbounds = ins,
                outbounds = outs,
                routing = new
                {
                    rules
                }
            };
        }

        public Core(string exe, object config)
        {
            try
            {
                job = CreateJobObject(IntPtr.Zero, null);
                var limits = new byte[144];
                limits[17] = 32;
                if (job == IntPtr.Zero || !SetInformationJobObject(job, 9, limits, limits.Length))
                    throw new Hint("无法建立独立的内核进程组。");
                child = Process.Start(Info(exe, "run -format json -c stdin:"));
                if (!AssignProcessToJobObject(job, child.Handle))
                    throw new Hint("无法安全管理子进程，请在普通桌面中打开助手。");
                child.BeginOutputReadLine();
                child.BeginErrorReadLine();
                byte[] input = Encoding.UTF8.GetBytes(J.Text(config));
                child.StandardInput.BaseStream.Write(input, 0, input.Length);
                child.StandardInput.Close();
                if (child.WaitForExit(350))
                    throw new Hint("独立内核未能启动。请检查端口，排除配置不兼容的节点后重试。");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            if (job != IntPtr.Zero)
            {
                CloseHandle(job);
                job = IntPtr.Zero;
            }

            if (child != null)
            {
                try
                {
                    if (!child.WaitForExit(700))
                        child.Kill();
                }
                catch
                {
                }

                child.Dispose();
                child = null;
            }
        }
    }

    // TCP 握手和账号认证由 Xray 完成。UDP ASSOCIATE 返回的临时端口也在本机。
    // 接受连接时固定目标。以后改选只会影响下一条新连接。
    sealed class Relay : IDisposable
    {
        TcpListener listener;
        volatile bool closed;
        public volatile int Target;
        public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

        readonly Dictionary<TcpClient, int> clients = new Dictionary<TcpClient, int>();
        public bool Used(IEnumerable<Node> nodes)
        {
            lock (clients)
                return nodes.Any(n => clients.ContainsValue(n.Port));
        }

        public Relay(int port)
        {
            listener = new TcpListener(IPAddress.Loopback, port);
            listener.ExclusiveAddressUse = true;
            listener.Start(128);
            _ = Accept();
        }

        async Task Accept()
        {
            while (!closed)
            {
                try
                {
                    var c = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    lock (clients)
                    {
                        int target = Target;
                        if (closed || target == 0 || clients.Count >= 2048)
                        {
                            c.Close();
                            continue;
                        }

                        clients[c] = target;
                        _ = Bridge(c, target);
                    }
                }
                catch
                {
                    if (!closed)
                        await Task.Delay(100).ConfigureAwait(false);
                }
            }
        }

        async Task Bridge(TcpClient c, int port)
        {
            using (var dest = new TcpClient())
            using (c)
            {
                try
                {
                    c.NoDelay = dest.NoDelay = true;
                    await dest.ConnectAsync(IPAddress.Loopback, port).ConfigureAwait(false);
                    var a = c.GetStream();
                    var b = dest.GetStream();
                    var up = a.CopyToAsync(b, 32768);
                    var down = b.CopyToAsync(a, 32768);
                    var first = await Task.WhenAny(up, down).ConfigureAwait(false);
                    if (!first.IsFaulted)
                    {
                        (first == up ? dest : c).Client.Shutdown(SocketShutdown.Send);
                        await Task.WhenAny(first == up ? down : up, Task.Delay(30000)).ConfigureAwait(false);
                    }
                }
                catch
                {
                }
                finally
                {
                    lock (clients)
                        clients.Remove(c);
                }
            }
        }

        public void Dispose()
        {
            closed = true;
            listener.Stop();
            lock (clients)
                foreach (var c in clients.Keys.ToList())
                    c.Close();
        }
    }
}
