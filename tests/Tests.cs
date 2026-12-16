using System;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QZ
{
    partial class Desk
    {
        internal Func<string, bool> TestConfirm;
        internal Engine TestCurrent => E;
        internal void TestToggle() => Toggle();
        internal void TestDelete() => Delete(E);
        internal void TestRecover() => Recover();
        internal void TestNotify() => NotifyEntryFailures();

        // Render only synthetic data. Never auto-detect v2rayN or read a user's profile.
        public static void Demo(string folder)
        {
            Directory.CreateDirectory(folder);
            var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Local.Dir = root;
            var view = new Desk(new Local { Root = root }, true);
            var policy = new Policy { Id = "example", Sub = "example", Name = "示例订阅 · 智能优选" };
            var engine = new Engine(new Source(root), policy) { Issue = "" };
            var now = DateTime.Now;
            var labels = new[] { "VLESS XHTTP", "Hysteria2", "Trojan TLS", "VLESS Reality", "Trojan XHTTP", "VLESS TLS" };
            var delays = new[] { 142, 179, 98, 203, 168, 224 };
            var speeds = new[] { 8.72, 9.31, 6.42, 4.65, 5.15, 3.91 };
            for (int i = 0; i < labels.Length; i++)
            {
                var key = "example-" + i;
                engine.All.Add(new Node { Name = "线路 " + (i + 1).ToString("00") + " · " + labels[i], Key = key, HostKey = key });
                var samples = engine.H.Get(key);
                foreach (int delta in new[] { -8, 4, 8, -4, 0, 8, -8, 0 })
                    samples.Ping(new Result { Ok = true, Ms = delays[i] + delta * (i == 1 ? 22 : i + 1) }, policy.Settings, now);
                samples.Record(new Result { Ok = true, Speed = speeds[i] }, now);
            }
            engine.H.Choose(engine.All, policy.Settings, now);
            engine.H.Last = now;
            engine.H.Next = now.AddMinutes(policy.Settings.Minutes);
            engine.H.Bytes = engine.All.Count * policy.Settings.MB * 1000000;
            engine.H.Add("汇总", "本轮 6 / 6 个测速成功");
            view.engines.Add(engine);
            view.Capture(folder, "overview", 0, 1080, 730, 120);
            engine.Running = true;
            engine.Status = "正在运行";
            view.Capture(folder, "ranking", 2, 1080, 648, 120);
            engine.Running = false;
        }

        public void Capture(string folder, string label, int target, int width, int height, int dpi)
        {
            page = target;
            Render();
            var root = (FrameworkElement)Content;
            root.Width = width;
            root.Height = height;
            root.Measure(new Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));
            root.UpdateLayout();
            var image = new RenderTargetBitmap(width * dpi / 96, height * dpi / 96, dpi, dpi, PixelFormats.Pbgra32);
            image.Render(root);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using (var f = File.Create(System.IO.Path.Combine(folder, label + ".png")))
                encoder.Save(f);
            Console.WriteLine("render " + label + " scroll " + scroll.ExtentWidth + "/" + scroll.ViewportWidth + " y=" + scroll.ExtentHeight);
        }
    }

    class Tests
    {
        static int count;
        static void OK(bool pass, string desc)
        {
            if (!pass)
                throw new Exception(desc);
            Console.WriteLine("PASS " + (++count) + " " + desc);
        }

        static void Echo(TcpListener l, byte id)
        {
            _ = Task.Run(async () =>
            {
                using (var sock = await l.AcceptTcpClientAsync())
                {
                    var stream = sock.GetStream();
                    var b = new byte[1];
                    while (await stream.ReadAsync(b, 0, 1) > 0)
                        stream.WriteByte(id);
                }
            });
        }

        static void Algorithms()
        {
            var o = new Options();
            var t = DateTime.Now;
            var h = new History();
            var a = new Node
            {
                Key = "A",
                Name = "A"
            };
            var b = new Node
            {
                Key = "B",
                Name = "B"
            };
            var pair = new List<Node>
            {
                a,
                b
            };
            var x = h.Get("A");
            var y = h.Get("B");
            var good = new Result
            {
                Ok = true,
                Ms = 200
            };
            var bad = new Result();
            x.Ping(good, o, t);
            y.Ping(new Result { Ok = true, Ms = 400 }, o, t);
            foreach (int i in new[]
            {
                2,
                20,
                2
            }

            )
                x.Record(new Result { Ok = true, Speed = i }, t);
            y.Record(new Result { Ok = true, Speed = 8 }, t);
            OK(x.Speed() == 2, "median suppresses outlier");
            OK(h.Choose(pair, o, t) == b, "bandwidth priority");
            x.Rates = new List<double>
            {
                15
            };
            OK(h.Choose(pair, o, t.AddSeconds(1)) == b, "cooldown");
            h.Change = t.AddMinutes(-8);
            x.Rates = new List<double>
            {
                8.01
            };
            OK(h.Choose(pair, o, t) == b, "gain threshold");
            y.Ping(bad, o, t);
            OK(h.Choose(pair, o, t) == b, "single failure");
            y.Ping(bad, o, t);
            OK(h.Choose(pair, o, t, true) == a, "failover during measurement");
            y.Ping(good, o, t);
            OK(y.Down, "recovery debounce");
            y.Ping(good, o, t);
            OK(!y.Down, "two successes restore");
            x.Ping(bad, o, t);
            x.Ping(bad, o, t);
            y.Ping(bad, o, t);
            y.Ping(bad, o, t);
            OK(h.Choose(pair, o, t) == null, "all down");
            x.Ping(good, o, t);
            x.Ping(good, o, t);
            OK(h.Choose(pair, o, t) == a, "automatic recovery");
            OK(h.Choose(pair, o, t.AddMinutes(5)) == null, "discard stale observations");
            var l1 = new TcpListener(IPAddress.Loopback, 0);
            var l2 = new TcpListener(IPAddress.Loopback, 0);
            l1.Start();
            l2.Start();
            Echo(l1, 11);
            Echo(l2, 22);
            using (var relay = new Relay(0))
            {
                relay.Target = ((IPEndPoint)l1.LocalEndpoint).Port;
                using (var c1 = new TcpClient("127.0.0.1", relay.Port))
                {
                    c1.ReceiveTimeout = 3000;
                    var s = c1.GetStream();
                    s.WriteByte(1);
                    OK(s.ReadByte() == 11, "route A");
                    relay.Target = ((IPEndPoint)l2.LocalEndpoint).Port;
                    using (var c2 = new TcpClient("127.0.0.1", relay.Port))
                    {
                        c2.ReceiveTimeout = 3000;
                        var u = c2.GetStream();
                        u.WriteByte(1);
                        OK(u.ReadByte() == 22, "new connection B");
                        s.WriteByte(1);
                        OK(s.ReadByte() == 11, "old connection still A");
                    }
                }
            }

            l1.Stop();
            l2.Stop();
        }

        static void RepairChecks(Source src, string sub, string tmp)
        {
            var policy = src.Create(sub, "Repair example", Options.Preset(2), new List<string> { "excluded" });
            var second = src.Create(sub, "Other policy", new Options(), new List<string>());
            var config = new Local { Root = src.Root, Policies = new List<Policy> { policy, second } };
            config.Save();
            var active = src.Active();
            var desk = new Desk(config, true);
            var engine = desk.TestCurrent;
            engine.H.Bytes = 123456;
            engine.Save();
            var history = File.ReadAllBytes(engine.FileName);
            string password, other;
            using (var db = new Db(src.Database))
            {
                password = src.Entry(policy, db)["Password"];
                other = J.Text(src.Entry(second, db));
            }

            void Execute(string sql, params string[] values)
            {
                using (var db = new Db(src.Database, true))
                    db.Q(sql, values);
            }

            void Drop()
            {
                Execute("delete from ProfileItem where IndexId=?", policy.Id);
            }

            void ExpectFailure(Action action, string expected)
            {
                try
                {
                    action();
                }
                catch (Hint ex)
                {
                    OK(ex.Message.Contains(expected), "blocked " + expected);
                    return;
                }
                throw new Exception("Expected failure for " + expected);
            }

            Drop();
            Execute("update ProfileExItem set Delay=175,Speed=1.23,Sort=9 where IndexId=?", policy.Id);
            engine.InspectEntry();
            OK(engine.EntryFailure is MissingEntry && !engine.Running, "missing profile is distinguished from a mismatched profile");
            desk.Capture(tmp, "missing", 1, 925, 720, 96);
            var before = File.ReadAllBytes(src.Database);
            desk.TestConfirm = text => false;
            desk.TestToggle();
            OK(!engine.Running && File.ReadAllBytes(src.Database).SequenceEqual(before), "cancelled start leaves database untouched");
            var original = J.Text(policy);
            string blockedBackup = Path.Combine(src.Root, "backups-held");
            Directory.Move(src.BackupDir, blockedBackup);
            try
            {
                File.WriteAllText(src.BackupDir, "temporary test file");
                bool failed = false;
                try
                {
                    src.Repair(policy);
                }
                catch (IOException)
                {
                    failed = true;
                }
                OK(failed && File.ReadAllBytes(src.Database).SequenceEqual(before), "backup failure prevents any database changes");
            }
            finally
            {
                File.Delete(src.BackupDir);
                Directory.Move(blockedBackup, src.BackupDir);
            }
            int backups = Directory.GetDirectories(src.BackupDir).Length;
            desk.TestConfirm = text => text.Contains("重建入口");
            desk.TestRecover();
            OK(Directory.GetDirectories(src.BackupDir).Length == backups + 1, "repair creates one backup");
            OK(!engine.Running && engine.EntryFailure == null && J.Text(policy) == original, "repair through rebind keeps port, ID, preferences and exclusions");
            OK(File.ReadAllBytes(engine.FileName).SequenceEqual(history), "repair preserves history file");
            using (var db = new Db(src.Database))
            {
                var repaired = src.Entry(policy, db);
                var stats = db.Q("select Delay,Sort from ProfileExItem where IndexId=?", policy.Id).Single();
                OK(repaired["Password"] != password && repaired["Remarks"] == policy.Name && stats.Int("Sort") == 9 && stats.Int("Delay") == 175,
                    "new authentication and existing statistics");
                OK(J.Text(src.Entry(second, db)) == other && src.Active() == active, "unrelated policy and selected node unchanged");
            }
            ExpectFailure(() => src.Repair(policy), "已有记录");
            Execute("update ProfileItem set Address='example.org' where IndexId=?", policy.Id);
            engine.InspectEntry();
            OK(engine.EntryFailure != null && !(engine.EntryFailure is MissingEntry), "foreign row with matching ID is never repairable");
            ExpectFailure(() => desk.TestToggle(), "不符");
            ExpectFailure(() => src.Change(policy, "delete", policy.Name), "不符");
            Drop();
            using (var occupied = new Relay(policy.Port))
                ExpectFailure(() => src.Repair(policy), "被占用");
            Execute("update ProfileItem set Remarks=? where IndexId=?", policy.Name, second.Id);
            ExpectFailure(() => src.Repair(policy), "同名");
            Execute("update ProfileItem set Remarks=?,Username=? where IndexId=?", second.Name, policy.Owner, second.Id);
            ExpectFailure(() => src.Repair(policy), "已有记录");
            Execute("update ProfileItem set Username=?,Port=? where IndexId=?", second.Owner, policy.Port.ToString(), second.Id);
            ExpectFailure(() => src.Repair(policy), "其他本机入口");
            Execute("update ProfileItem set Port=? where IndexId=?", second.Port.ToString(), second.Id);
            Execute("update SubItem set Enabled=0 where Id=?", sub);
            ExpectFailure(() => src.Repair(policy), "停用或删除");
            Execute("update SubItem set Enabled=1,PrevProfile='chain' where Id=?", sub);
            ExpectFailure(() => src.Repair(policy), "前置");
            Execute("update SubItem set PrevProfile='' where Id=?", sub);
            var invalid = J.Parse<Policy>(J.Text(policy));
            invalid.Owner = "foreign";
            ExpectFailure(() => src.Repair(invalid), "归属");

            Execute("delete from ProfileExItem where IndexId=?", policy.Id);
            Execute("create trigger test_fail before insert on ProfileExItem begin select raise(abort,'test'); end");
            ExpectFailure(() => src.Repair(policy), "SQLite");
            Execute("drop trigger test_fail");
            using (var db = new Db(src.Database))
                OK(db.Q("select 1 from ProfileItem where IndexId=?", policy.Id).Count == 0, "failed statistics insert rolls back main row");
            src.Repair(policy);
            using (var db = new Db(src.Database))
                OK(db.Q("select 1 from ProfileExItem where IndexId=?", policy.Id).Count == 1, "repair creates missing statistics");
            using (var occupied = new Relay(policy.Port))
                ExpectFailure(() => engine.Start(), "被占用");
            Drop();
            var savedGui = File.ReadAllBytes(src.Gui);
            J.Save(src.Gui, new { IndexId = policy.Id });
            desk.TestConfirm = text => true;
            ExpectFailure(() => desk.TestDelete(), "其他节点");
            File.WriteAllBytes(src.Gui, savedGui);
            desk.TestConfirm = text => text.Contains("只移除");
            before = File.ReadAllBytes(src.Database);
            desk.TestDelete();
            OK(File.ReadAllBytes(src.Database).SequenceEqual(before) && Local.Load().Policies.Single().Id == second.Id
               && !File.Exists(engine.FileName), "local-only deletion leaves v2rayN intact");
            src.Change(second, "delete", second.Name);
            OK(src.Orphans().Count == 0 && src.Active() == active, "all test profiles cleaned up");
        }

        static Source Clone(Source src, string target)
        {
            var root = Path.GetFullPath(target);
            J.PrivateDir(root);
            var dst = new Source(root);
            Directory.CreateDirectory(Path.GetDirectoryName(dst.Database));
            Directory.CreateDirectory(Path.GetDirectoryName(dst.Xray));
            File.Copy(src.Gui, dst.Gui);
            File.Copy(src.Exe, dst.Exe);
            File.Copy(src.Xray, dst.Xray);
            using (var db = new Db(src.Database))
                db.Backup(dst.Database);
            return dst;
        }

        [STAThread]
        public static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            try
            {
                if (args.Length == 1 && args[0] == "unit")
                {
                    Algorithms();
                    return 0;
                }
                if (args.Length == 2 && args[0] == "demo")
                {
                    Desk.Demo(Path.GetFullPath(args[1]));
                    return 0;
                }
                if (args.Length < 4 || !new[] { "ui", "full", "net", "preview", "deploy" }.Contains(args[0]))
                {
                    Console.Error.WriteLine("Usage: Tests.exe unit | demo <output-directory> | see docs/DEVELOPMENT.md");
                    return 2;
                }

                var src = new Source(args[1]);
                var sub = src.Subs().Single(x => x["Remarks"] == args[2]);
                string sid = sub["Id"];
                if (args[0] == "preview")
                {
                    Local.Dir = Path.GetFullPath(args[3]);
                    var w = new Desk(Local.Load(), true);
                    w.Capture(args[4], "home", 0, 1080, 716, 120);
                    return 0;
                }

                if (args[0] == "deploy")
                {
                    Local.Dir = Path.GetFullPath(args[3]);
                    var current = Local.Load();
                    if (current.Policies.Count != 0)
                        throw new Hint("已存在配置，取消重复部署。");
                    var policy = src.Create(sid, args[4], new Options(), new List<string>());
                    current.Root = src.Root;
                    current.Policies.Add(policy);
                    current.Save();
                    Console.WriteLine("created disabled, port " + policy.Port);
                    return 0;
                }

                Algorithms();
                string tmp = Path.GetFullPath(args[3]);
                if (Directory.Exists(tmp))
                    throw new Hint("请为测试指定一个新的空目录。");
                Local.Dir = Path.Combine(tmp, "Local");
                J.PrivateDir(tmp);
                J.PrivateDir(Local.Dir);
                var other = Clone(src, Path.Combine(tmp, "目录 有空格"));
                other.TestCore = src.Xray;
                Console.WriteLine("Automatic detection: " + (Source.Detect()?.Root == src.Root));
                using (var sandbox = new Db(other.Database, true))
                {
                    foreach (var row in other.Orphans())
                    {
                        sandbox.Q("delete from ProfileExItem where IndexId=?", row["IndexId"]);
                        sandbox.Q("delete from ProfileItem where IndexId=?", row["IndexId"]);
                    }
                }

                OK(other.Check().StartsWith("v2rayN"), "movable directory");
                using (var db = new Db(other.Database, true))
                    db.Q("update SubItem set Remarks='Example' where Id=?", sid);
                OK(other.Subs().Any(x => x["Remarks"] == "Example"), "changed subscription name");
                string old = other.Active();
                var p = other.Create(sid, "Sample - 智能优选", new Options(), new List<string>());
                OK(other.Active() == old && other.Orphans().Count == 1, "create inactive + backup");
                var l = new Local
                {
                    Root = other.Root
                };
                l.Policies.Add(p);
                l.Save();
                OK(Local.Load().Policies.First().Port == p.Port, "reload");
                string exp = Path.Combine(tmp, "pref.json");
                J.Save(exp, new Portable { Settings = p.Settings });
                OK(Portable.Open(exp).Rate == 65 && !File.ReadAllText(exp).Contains(p.Owner), "clean preference transfer");
                other.Change(p, "rename", "Demo");
                p.Name = "Demo";
                using (var db = new Db(other.Database, true))
                {
                    OK(other.Entry(p, db)["Remarks"] == "Demo", "rename entry");
                    var all = Node.Read(other.Rows(sid));
                    int before = all.Count;
                    var one = other.Rows(sid).First(x => x.Int("ConfigType") == 5);
                    db.Q("delete from ProfileItem where IndexId=?", one["IndexId"]);
                    OK(Node.Read(other.Rows(sid)).Count == before - 1, "node removal");
                    db.Q("update ProfileItem set Remarks='changed' where Subid=? and ConfigType=7", sid);
                    OK(Node.Read(other.Rows(sid)).Any(n => n.Name == "changed"), "node change");
                    db.Q("insert into ProfileItem(IndexId,Subid,Remarks,ConfigType,IsSub,Address,Port,Password,StreamSecurity) values('sample',?,'new',6,1,'example.org',443,'example','tls')", sid);
                    OK(Node.Read(other.Rows(sid)).Count == before, "node insertion");
                }

                other.Change(p, "delete", p.Name);
                OK(other.Orphans().Count == 0 && old == other.Active(), "delete only owned entry");
                var nodes = Node.Read(src.Rows(sid)).Where(n => n.Skip == null).ToList();
                using (var db = new Db(other.Database, true))
                {
                    db.Q("insert into SubItem(Id,Remarks,Enabled) values('fictional','Test independent',1)");
                }

                var p2 = other.Create("fictional", "Second", Options.Preset(2), new List<string>());
                var p1 = other.Create(sid, "First", new Options(), new List<string>());
                OK(p1.Port != p2.Port && p1.Sub != p2.Sub && p1.Settings.Rate != p2.Settings.Rate, "independent subscription preferences");
                var originalGui = File.ReadAllBytes(other.Gui);
                J.Save(other.Gui, new { IndexId = p1.Id });
                bool blocked = false;
                try
                {
                    other.Change(p1, "delete", p1.Name);
                }
                catch (Hint)
                {
                    blocked = true;
                }

                OK(blocked && other.Orphans().Count() == 2, "protect active profile");
                File.WriteAllBytes(other.Gui, originalGui);
                other.Change(p2, "delete", p2.Name);
                other.Change(p1, "delete", p1.Name);
                var badOpts = new Options
                {
                    Rate = 2
                };
                bool rejected = false;
                try
                {
                    badOpts.Validate();
                }
                catch (Hint)
                {
                    rejected = true;
                }

                OK(rejected, "invalid weights rejected");
                using (var db = new Db(other.Database, true))
                    db.Q("delete from SubItem where Id='fictional'");
                OK(nodes.Count > 1, "compatible candidates " + nodes.Count);
                if (args[0] == "ui" || args[0] == "full")
                {
                    RepairChecks(other, sid, tmp);
                    var empty = new Desk(new Local { Root = other.Root }, true);
                    empty.Capture(tmp, "welcome", 1, 930, 650, 96);
                    var sample = other.Create(sid, "示例 - 智能优选", new Options(), new List<string>());
                    using (var db = new Db(other.Database, true))
                    {
                        db.Q("delete from ProfileItem where IndexId='sample'");
                        db.Q("update ProfileItem set Remarks='Hysteria2' where Subid=? and ConfigType=7", sid);
                    }

                    var config = new Local
                    {
                        Root = other.Root
                    };
                    config.Policies.Add(sample);
                    config.Save();
                    var desk = new Desk(config, true);
                    for (int i = 0; i < 6; i++)
                        desk.Capture(tmp, "page" + i, i, 1060, 700, 96);
                    desk.Capture(tmp, "small", 0, 840, 540, 144);
                    OK(true, "WPF rendered 8 views");
                    var aWindow = new Desk(config, false);
                    aWindow.ShowInTaskbar = false;
                    aWindow.Opacity = 0;
                    aWindow.ShowActivated = false;
                    aWindow.Show();
                    aWindow.Hide();
                    aWindow.Close();
                    OK(!aWindow.IsVisible, "open, initialize tray and exit");
                    var sampleEngine = new Engine(other, sample);
                    sampleEngine.P.Excluded.Add(sampleEngine.All.First(n => n.Skip == null).Key);
                    OK(sampleEngine.Candidates().Count == sampleEngine.All.Count(n => n.Skip == null) - 1, "candidate exclusion");
                    sampleEngine.P.Excluded.Clear();
                    if (args[0] == "full")
                    {
                        var includes = Node.Read(other.Rows(sid)).Where(n => n.Skip == null).ToList();
                        var active = includes.Where(n => n.Name == "Hysteria2" || n.Name.EndsWith("XHTTP H1")).Take(3).ToList();
                        sample.Excluded = includes.Except(active).Select(x => x.Key).ToList();
                        sample.Settings.MB = 1;
                        sample.Settings.Seconds = 8;
                        using (var engine = new Engine(other, sample))
                        {
                            engine.Start();
                            bool Wait(Func<bool> f, int ms = 60000) => SpinWait.SpinUntil(() =>
                            {
                                lock (engine.Gate)
                                    return f();
                            }, ms);
                            OK(Wait(() => engine.H.Last.Year > 2000), "initial auto sweep");
                            lock (engine.Gate)
                            {
                                OK(engine.H.Pick != null && engine.H.Bytes >= 1000000, "real automatic selection + accounting");
                                OK(engine.H.Next > DateTime.Now.AddMinutes(55), "hourly next deadline");
                                Console.WriteLine("first sweep bytes=" + engine.H.Bytes + " port=" + engine.Listen + " MB=" + engine.Memory / 1000000);
                            }

                            string pass;
                            using (var db = new Db(other.Database))
                                pass = other.Entry(sample, db)["Password"];
                            var endpoint = new Node
                            {
                                Key = J.Hash("socks-client"),
                                Outbound = new
                                {
                                    protocol = "socks",
                                    settings = new
                                    {
                                        address = "127.0.0.1",
                                        port = sample.Port,
                                        user = sample.Owner,
                                        pass,
                                        level = 1,
                                        email = "t@t.tt"
                                    },
                                    streamSettings = new
                                    {
                                        network = "raw"
                                    },
                                    mux = new
                                    {
                                        enabled = false,
                                        concurrency = -1
                                    }
                                }
                            };
                            using (var client = new Core(other.Xray, Core.Config(new List<Node> { endpoint }, "verify", "client")))
                            {
                                var result = Probe.Run(endpoint.Port, "verify", "client", 0, CancellationToken.None, false, 9000);
                                OK(result.Ok, "second independent Xray -> actual entry -> selected Xray -> HTTPS");
                            }

                            DateTime last = engine.H.Last;
                            lock (engine.Gate)
                                engine.H.Next = DateTime.Now.AddSeconds(1);
                            OK(Wait(() => engine.H.Last > last), "accelerated scheduled sweep");
                            var at = engine.H.Last;
                            engine.Start(true);
                            OK(Wait(() => engine.H.Last > at), "manual sweep while active");
                            string failed = engine.H.Pick;
                            engine.SimulatedFailure = failed;
                            OK(Wait(() => engine.H.Get(failed).Down && engine.H.Pick != null && engine.H.Pick != failed, 45000), "scheduled failure -> new candidate");
                            engine.SimulatedFailure = null;
                            OK(Wait(() => !engine.H.Get(failed).Down, 45000), "scheduled health recovery");
                            var removed = engine.H.Pick;
                            var row = other.Rows(sid).First(r => Node.Read(new List<Dictionary<string, string>> { r })[0].Key == removed);
                            using (var db = new Db(other.Database, true))
                                db.Q("delete from ProfileItem where IndexId=?", row["IndexId"]);
                            engine.FastRefresh = true;
                            OK(Wait(() => engine.Candidates().Count == 2 && engine.H.Pick != null && engine.H.Pick != removed && engine.Target != 0, 30000), "reload after current node removed");
                            var beforeCrash = engine.LastSync;
                            engine.TestCrash();
                            OK(Wait(() => engine.LastSync > beforeCrash && engine.Target != 0, 30000), "isolated child crash and recovery");
                            engine.Stop();
                            OK(!engine.Running, "stop and flush");

                            // 模拟启动前意外移除，复用图形界面的确认与启动流程。
                            using (var db = new Db(other.Database, true))
                                db.Q("delete from ProfileItem where IndexId=?", sample.Id);
                            var repairDesk = new Desk(config, true);
                            repairDesk.TestConfirm = text => text.Contains("重建入口") && text.Contains("继续");
                            using (var restored = repairDesk.TestCurrent)
                            {
                                repairDesk.TestToggle();
                                OK(restored.P.Enabled && SpinWait.SpinUntil(() => restored.Target > 0, 45000),
                                    "confirm missing entry and continue real startup");
                                string auth;
                                using (var db = new Db(other.Database))
                                    auth = other.Entry(sample, db)["Password"];
                                OK(Probe.Run(sample.Port, sample.Owner, auth, 0, CancellationToken.None, false, 9000).Ok
                                    || Probe.Run(sample.Port, sample.Owner, auth, 0, CancellationToken.None, true, 9000).Ok,
                                    "recreated profile accepts authenticated HTTPS");
                                int failures;
                                lock (restored.Gate)
                                    failures = restored.H.Events.Count(ev => ev.Kind == "异常");
                                using (var db = new Db(other.Database, true))
                                    db.Q("delete from ProfileItem where IndexId=?", sample.Id);
                                restored.FastRefresh = true;
                                OK(SpinWait.SpinUntil(() => !restored.Running, 20000) && restored.EntryFailure is MissingEntry
                                    && restored.Listen == 0 && restored.H.Events.Count(ev => ev.Kind == "异常") == failures + 1,
                                    "runtime removal closes affected listener and records one actionable error");
                                repairDesk.TestNotify();
                                repairDesk.TestNotify();
                                OK(!Local.Load().Policies.Single().Enabled && !restored.P.Enabled && other.Active() == old,
                                    "runtime failure clears resume once and preserves v2rayN selection");
                                repairDesk.TestConfirm = text => text.Contains("重建入口");
                                repairDesk.TestRecover();
                                OK(!restored.Running && restored.EntryFailure == null, "recover after runtime failure");
                            }
                            Console.WriteLine("test bytes=" + engine.H.Bytes);
                        }

                        var fresh = new Engine(other, sample);
                        OK(fresh.H.Bytes > 0 && fresh.H.Events.Count > 0, "persist statistics");
                        OK(Math.Abs((fresh.H.Next - DateTime.Now).TotalMinutes - 60) < 3, "local time persisted correctly");
                        fresh.Start(true);
                        OK(SpinWait.SpinUntil(() => !fresh.Running, 65000) && fresh.H.Bytes > 3000000, "one-shot test while disabled");
                        OK(!fresh.P.Enabled, "single test does not enable policy");
                        new Desk(config, true).Capture(tmp, "after", 0, 1060, 700, 96);
                    }

                    Console.WriteLine("UI memory MB=" + Process.GetCurrentProcess().WorkingSet64 / 1000000);
                }

                if (args[0] == "net")
                {
                    var pass = J.Random(24);
                    using (var core = new Core(src.Xray, Core.Config(nodes, "test", pass)))
                    using (var relay = new Relay(0))
                    {
                        int hits = 0;
                        long bytes = 0;
                        int k = 0;
                        foreach (var n in nodes)
                        {
                            relay.Target = n.Port;
                            var r = Probe.Run(relay.Port, "test", pass, 0, CancellationToken.None);
                            var d = r.Ok ? Probe.Run(relay.Port, "test", pass, 2000000, CancellationToken.None, false, 15000) : new Result();
                            if (d.Ok)
                                hits++;
                            bytes += d.Bytes;
                            Console.WriteLine((++k) + " ping " + r.Ok + " " + Math.Round(r.Ms) + " speed " + d.Ok + " " + d.Speed.ToString("0.00") + " " + d.Detail);
                            Thread.Sleep(350);
                        }

                        Console.WriteLine("hits " + hits + " bytes " + bytes + " memory " + core.Memory);
                        OK(hits > 0, "real download through loopback relay");
                        OK(!Probe.Run(relay.Port, "test", "incorrect", 0, CancellationToken.None).Ok, "wrong local auth rejected");
                    }
                }

                return 0;
            }
            catch (Exception e)
            {
                Console.WriteLine(e.ToString());
                return 1;
            }
        }
    }
}
