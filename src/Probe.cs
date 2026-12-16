using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Authentication;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace QZ
{
    class Result
    {
        public bool Ok;
        public double Ms, Speed;
        public int Bytes;
        public string Detail = "";
    }

    static class Probe
    {
        static byte[] Exact(Stream s, int n)
        {
            var data = new byte[n];
            int pos = 0;
            while (pos < n)
            {
                int k = s.Read(data, pos, n - pos);
                if (k == 0)
                    throw new EndOfStreamException();
                pos += k;
            }

            return data;
        }

        public static void Tunnel(Stream s, string user, string pass, string host, int port, int command = 1)
        {
            var u = Encoding.UTF8.GetBytes(user);
            var p = Encoding.UTF8.GetBytes(pass);
            s.Write(new byte[] { 5, 1, 2 }, 0, 3);
            var a = Exact(s, 2);
            if (a[0] != 5 || a[1] != 2)
                throw new IOException();
            var req = new byte[]
            {
                1,
                (byte)u.Length
            }.Concat(u).Concat(new[] { (byte)p.Length }).Concat(p).ToArray();
            s.Write(req, 0, req.Length);
            if (Exact(s, 2)[1] != 0)
                throw new IOException();
            var h = Encoding.ASCII.GetBytes(host);
            req = new byte[]
            {
                5,
                (byte)command,
                0,
                3,
                (byte)h.Length
            }.Concat(h).Concat(new[] { (byte)(port >> 8), (byte)port }).ToArray();
            s.Write(req, 0, req.Length);
            var head = Exact(s, 4);
            if (head[1] != 0)
                throw new IOException();
            Exact(s, (head[3] == 1 ? 4 : head[3] == 4 ? 16 : Exact(s, 1)[0]) + 2);
        }

        static string Line(Stream s)
        {
            var data = new List<byte>();
            for (int i = 0; i < 8192; i++)
            {
                int b = s.ReadByte();
                if (b < 0)
                    throw new IOException();
                if (b == 10)
                    return Encoding.ASCII.GetString(data.ToArray()).Trim();
                if (b != 13)
                    data.Add((byte)b);
            }

            throw new IOException();
        }

        // 只请求指定字节数。计量实际读到的响应体，不保存正文，也不跟随重定向。
        public static Result Run(int port, string user, string pass, int bytes, CancellationToken cancel, bool alternate = false, int timeout = 4500)
        {
            var r = new Result();
            using (var c = new TcpClient
            {
                NoDelay = true,
                ReceiveTimeout = timeout,
                SendTimeout = timeout
            }

            )
            using (var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                limit.CancelAfter(timeout);
                using (limit.Token.Register(() => c.Close()))
                    try
                    {
                        string host = bytes > 0 ? "speed.cloudflare.com" : alternate ? "cp.cloudflare.com" : "www.google.com";
                        string path = bytes > 0 ? "/__down?bytes=" + bytes : "/generate_204";
                        var watch = Stopwatch.StartNew();
                        c.Connect(IPAddress.Loopback, port);
                        var s = c.GetStream();
                        Tunnel(s, user, pass, host, 443);
                        using (var ssl = new SslStream(s, false))
                        {
                            ssl.AuthenticateAsClient(host, null, SslProtocols.Tls12, false);
                            var req = Encoding.ASCII.GetBytes("GET " + path + " HTTP/1.1\r\nHost: " + host + "\r\nUser-Agent: Qingzhou/1.0.1\r\nAccept-Encoding: identity\r\nConnection: close\r\n\r\n");
                            ssl.Write(req, 0, req.Length);
                            var input = new BufferedStream(ssl, 16384);
                            var status = Line(input).Split(' ');
                            if (status.Length < 2 || status[1] != (bytes > 0 ? "200" : "204"))
                            {
                                r.Detail = status.Length > 1 ? "HTTP " + status[1] : "HTTP";
                                return r;
                            }

                            bool chunk = false;
                            for (int i = 0; i < 128; i++)
                            {
                                string line = Line(input);
                                if (line == "")
                                    break;
                                if (line.ToLowerInvariant().StartsWith("transfer-encoding:") && line.ToLowerInvariant().Contains("chunked"))
                                    chunk = true;
                            }

                            r.Ms = watch.Elapsed.TotalMilliseconds;
                            if (bytes == 0)
                            {
                                r.Ok = true;
                                return r;
                            }

                            int remain = bytes;
                            byte[] block = new byte[32768];
                            watch.Restart();
                            while (r.Bytes < bytes)
                            {
                                if (chunk)
                                {
                                    remain = Convert.ToInt32(Line(input).Split(';')[0], 16);
                                    if (remain <= 0)
                                        break;
                                }

                                while (remain > 0 && r.Bytes < bytes)
                                {
                                    int n = input.Read(block, 0, Math.Min(Math.Min(block.Length, remain), bytes - r.Bytes));
                                    if (n <= 0)
                                        throw new EndOfStreamException();
                                    r.Bytes += n;
                                    remain -= n;
                                }

                                if (chunk && r.Bytes < bytes)
                                    Line(input);
                            }

                            if (r.Bytes == bytes)
                            {
                                r.Speed = bytes / 1000000.0 / Math.Max(.01, watch.Elapsed.TotalSeconds);
                                r.Ok = true;
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        r.Detail = limit.IsCancellationRequested ? "超时" : e.GetType().Name;
                    }
            }

            return r;
        }
    }
}
