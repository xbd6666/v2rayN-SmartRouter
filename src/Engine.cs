using System;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace QZ
{
    class Metric
    {
        public List<double> Pings = new List<double>(), Rates = new List<double>();
        public DateTime Check, SpeedAt;
        public int Fails, Passes;
        public bool Down;
        // 已积累三次时用中位数，单次突发高峰无法直接压过日常表现。
        public double Speed() => Rates.Count == 0 ? 0 : Rates.OrderBy(v => v).Skip((Rates.Count - 1) / 2).Take(Rates.Count % 2 == 0 ? 2 : 1).Average();
        public double Delay() => Pings.Where(v => v > 0).DefaultIfEmpty(0).Average();
        public double Jitter()
        {
            double mean = Delay();
            return Math.Sqrt(Pings.Where(v => v > 0).Select(v => (v - mean) * (v - mean)).DefaultIfEmpty(0).Average());
        }

        public double Stability() => Pings.Count == 0 ? 0 : 100d * Pings.Count(v => v > 0) / Pings.Count / (1 + Jitter() / 250);
        public void Ping(Result r, Options o, DateTime now)
        {
            Pings.Add(r.Ok ? Math.Max(1, r.Ms) : 0);
            if (Pings.Count > 8)
                Pings.RemoveAt(0);
            Check = now;
            if (r.Ok)
            {
                Fails = 0;
                Passes++;
                if (Passes >= o.Good)
                    Down = false;
            }
            else
            {
                Passes = 0;
                Fails++;
                if (Fails >= o.Bad)
                    Down = true;
            }
        }

        public void Record(Result r, DateTime now)
        {
            Rates.Add(r.Ok ? r.Speed : 0);
            if (Rates.Count > 3)
                Rates.RemoveAt(0);
            SpeedAt = now;
        }

        public bool Ready(DateTime now, Options o) => !Down && Delay() > 0 && (now - Check).TotalSeconds < Math.Max(120, o.Seconds * 5);
        public double FreshSpeed(DateTime now, Options o) => (now - SpeedAt).TotalMinutes > o.Minutes * 2.5 ? 0 : Speed();
        public double Score(DateTime now, Options o, double max)
        {
            if (!Ready(now, o))
                return 0;
            double speed = max > 0 ? Math.Min(1, FreshSpeed(now, o) / max) : 0;
            return speed * o.Rate + o.Delay * 400 / (400 + Delay()) + o.Steady * Stability() / 100;
        }
    }

    class Event
    {
        public DateTime Time;
        public string Kind, Text, Key;
        public int Bytes;
    }

    class History
    {
        public Dictionary<string, Metric> Stats = new Dictionary<string, Metric>();
        public List<Event> Events = new List<Event>();
        public string Pick;
        public DateTime Change, Last, Next;
        public long Bytes;
        public Metric Get(string key)
        {
            if (!Stats.ContainsKey(key))
                Stats[key] = new Metric();
            return Stats[key];
        }

        public void Add(string kind, string msg, string key = null, int bytes = 0)
        {
            Events.Insert(0, new Event { Time = DateTime.Now, Kind = kind, Text = msg, Key = key, Bytes = bytes });
            if (Events.Count > 2400)
                Events.RemoveRange(2400, Events.Count - 2400);
        }

        public double Max(IEnumerable<Node> nodes, Options o, DateTime now) => nodes.Where(n => Get(n.Key).Ready(now, o)).Select(n => Get(n.Key).FreshSpeed(now, o)).DefaultIfEmpty(0).Max();
        // 测速期间不让先测完的节点占便宜。故障可以越过冷却期。
        public Node Choose(List<Node> nodes, Options o, DateTime now, bool measuring = false)
        {
            double max = Max(nodes, o, now);
            var current = nodes.FirstOrDefault(n => n.Key == Pick);
            var best = nodes.Where(n => Get(n.Key).Ready(now, o) && Get(n.Key).Fails == 0).OrderByDescending(n => Get(n.Key).Score(now, o, max)).FirstOrDefault();
            bool usable = current != null && Get(Pick).Ready(now, o);
            if (usable)
            {
                if (best == null || best == current || measuring || (now - Change).TotalSeconds < o.Hold)
                    return current;
                double before = Get(Pick).Score(now, o, max), after = Get(best.Key).Score(now, o, max);
                if (after <= before * (1 + o.Gain / 100d))
                    return current;
            }

            if (Pick != best?.Key)
            {
                var reason = Pick == null ? "首次可用" : !usable ? "原节点不可用" : "评分提升";
                Add("选路", best == null ? "无可用节点，等待恢复" : reason + " → " + best.Name, best?.Key);
                Pick = best?.Key;
                Change = now;
            }

            return best;
        }
    }

    class Pool : IDisposable
    {
        public List<Node> Nodes;
        public Core Core;
        public DateTime End;
        public void Dispose() => Core?.Dispose();
    }

    class Engine : IDisposable
    {
        public readonly Policy P;
        readonly Source source;
        public readonly object Gate = new object ();
        public History H;
        public List<Node> All = new List<Node>();
        public string Status = "已停用", Issue = "";
        public volatile bool Measuring, Running;
        public bool Once => Running && temporary;
        public volatile EntryProblem EntryFailure;

        // 自动检测只读。仅用户确认修复时才写入 v2rayN。
        public void InspectEntry()
        {
            if (Running)
                return;
            try
            {
                source.VerifyEntry(P);
                EntryFailure = null;
            }
            catch (EntryProblem problem)
            {
                EntryFailure = problem;
            }
        }

        public int Progress, Total;
        public long Memory => pool?.Core?.Alive == true ? pool.Core.Memory : 0;
        public string FileName => Path.Combine(Local.Dir, "history-" + J.Hash(P.Id).Substring(0, 20) + ".json");

        public bool Dirty;
        public DateTime LastSync;
        public ISet<string> Excluded => new HashSet<string>(P.Excluded);

        Relay relay;
        Pool pool;
        readonly List<Pool> retired = new List<Pool>();
        CancellationTokenSource stop;
        Task loop;
        string pass;
        volatile bool manual;
        bool temporary;
        Options O => P.Settings;

        public Engine(Source s, Policy p)
        {
            source = s;
            P = p;
            try
            {
                if (File.Exists(FileName))
                    H = J.Parse<History>(File.ReadAllText(FileName));
            }
            catch
            {
            }

            if (H == null)
                H = new History();
            // JavaScriptSerializer 将时间读回为 UTC。调度、界面及历史统一为本机时间。
            H.Change = LocalTime(H.Change);
            H.Last = LocalTime(H.Last);
            H.Next = LocalTime(H.Next);
            foreach (var metric in H.Stats.Values)
            {
                metric.Check = LocalTime(metric.Check);
                metric.SpeedAt = LocalTime(metric.SpeedAt);
            }

            foreach (var item in H.Events)
                item.Time = LocalTime(item.Time);
            ReloadStopped();
        }

        static DateTime LocalTime(DateTime d) => d.Year < 2000 ? DateTime.MinValue : d.ToLocalTime();
        public void ReloadStopped()
        {
            if (Running)
                return;
            try
            {
                InspectEntry();
                All = Node.Read(source.Rows(P.Sub));
                LastSync = DateTime.Now;
                Issue = "";
            }
            catch (Exception e)
            {
                Issue = J.Error(e);
            }
        }

        public List<Node> Candidates() => All.Where(n => n.Skip == null && !P.Excluded.Contains(n.Key)).ToList();
        public void Save()
        {
            lock (Gate)
            {
                try
                {
                    J.Save(FileName, H);
                    Dirty = false;
                }
                catch
                {
                    Issue = "记录保存失败，请检查磁盘空间。";
                }
            }
        }

        public void Start(bool once = false)
        {
            if (Running)
            {
                if (once && !Measuring)
                    manual = true;
                return;
            }

            P.Settings.Validate();
            source.Check();
            try
            {
                using (var db = new Db(source.Database))
                    pass = source.Entry(P, db)["Password"];
            }
            catch (EntryProblem problem)
            {
                EntryFailure = problem;
                throw;
            }
            All = Node.Read(source.Rows(P.Sub));
            LastSync = DateTime.Now;
            if (Candidates().Count == 0)
                throw new Hint("没有可用候选。请更新订阅，或在「节点」中恢复至少一项。");
            try
            {
                relay = new Relay(once ? 0 : P.Port);
            }
            catch (System.Net.Sockets.SocketException) when (!once)
            {
                EntryFailure = Source.PortProblem(P);
                throw EntryFailure;
            }

            EntryFailure = null;
            manual = temporary = once;
            Running = true;
            Status = "准备检测";
            Issue = "";
            // 重新启动先验证上次优选，用已有测速数据启动，避免随机锁定首个响应者。
            H.Change = DateTime.MinValue;
            foreach (var m in H.Stats.Values)
            {
                m.Check = DateTime.MinValue;
                m.Fails = m.Passes = 0;
                m.Pings.Clear();
                m.Down = false;
            }

            stop = new CancellationTokenSource();
            loop = Task.Run(() => Loop(stop.Token));
        }

        public void Stop()
        {
            if (!Running)
                return;
            stop.Cancel();
            if (loop != null && !loop.Wait(12000))
                throw new Hint("正在结束网络检测，请稍后再试。");
        }

        public void Dispose() => Stop();
        public void Sync()
        {
            using (var db = new Db(source.Database))
            {
                if (source.Entry(P, db)["Password"] != pass)
                    throw new EntryProblem("本机入口的密码已更改。请核对后重新启动策略。");
            }

            if (!source.Subs().Any(x => x["Id"] == P.Sub))
                throw new EntryProblem("订阅已停用或删除，请先检查 v2rayN。");
            var all = Node.Read(source.Rows(P.Sub));
            var nodes = all.Where(n => n.Skip == null && !P.Excluded.Contains(n.Key)).ToList();
            if (nodes.Count == 0)
                throw new Hint("订阅没有可用节点，请检查更新或排除列表。");

            if (pool != null && pool.Core.Alive && nodes.Select(n => n.Key).OrderBy(k => k).SequenceEqual(pool.Nodes.Select(n => n.Key).OrderBy(k => k)))
            {
                lock (Gate)
                {
                    foreach (var n in pool.Nodes)
                        n.Name = nodes.First(x => x.Key == n.Key).Name;
                    All = all;
                    LastSync = DateTime.Now;
                }

                return;
            }

            var next = new Pool
            {
                Nodes = nodes,
                Core = new Core(source.Xray, Core.Config(nodes, P.Owner, pass))
            };
            lock (Gate)
            {
                if (pool != null)
                {
                    pool.End = DateTime.Now.AddMinutes(15);
                    retired.Add(pool);
                }

                pool = next;
                All = all;
                LastSync = DateTime.Now;
                H.Add("同步", "已载入 " + nodes.Count + " 个候选，跳过 " + (all.Count - nodes.Count) + " 项");
                foreach (var n in nodes)
                    if (n.Key != H.Pick)
                        H.Get(n.Key).Check = DateTime.MinValue;
                if (temporary || H.Last.Year < 2000)
                    H.Next = DateTime.Now;
                relay.Target = nodes.FirstOrDefault(n => n.Key == H.Pick && H.Get(n.Key).Ready(DateTime.Now, O))?.Port ?? 0;
            }
        }

        void Retire()
        {
            foreach (var previous in retired.ToArray())
                if (!relay.Used(previous.Nodes) || DateTime.Now >= previous.End || retired.Count > 2)
                {
                    previous.Dispose();
                    retired.Remove(previous);
                }
        }

        void Select()
        {
            var chosen = H.Choose(pool.Nodes, O, DateTime.Now, Measuring);
            relay.Target = chosen?.Port ?? 0;
            Status = chosen == null ? "正在寻找可用节点" : "正在运行";
            Dirty = true;
        }

#if TESTS
    internal void TestCrash(){pool?.Core.Dispose();}
    internal string SimulatedFailure;
    internal volatile bool FastRefresh;
#endif
        public int Target => relay?.Target ?? 0;
        public int Listen => relay?.Port ?? 0;

        async Task Ping(Node n, CancellationToken token)
        {
#if TESTS
        bool fault=SimulatedFailure==n.Key;
#else
            const bool fault = false;
#endif
            var r = fault ? new Result() : await Task.Run(() => Probe.Run(n.Port, P.Owner, pass, 0, token));
            if (!r.Ok && !fault && !token.IsCancellationRequested)
                r = await Task.Run(() => Probe.Run(n.Port, P.Owner, pass, 0, token, true, 3000));
            token.ThrowIfCancellationRequested();
            lock (Gate)
            {
                var m = H.Get(n.Key);
                bool old = m.Down;
                m.Ping(r, O, DateTime.Now);
                if (old != m.Down)
                    H.Add(m.Down ? "故障" : "恢复", n.Name + (m.Down ? " 连续探测失败" : " 已恢复"), n.Key);
                Select();
            }
        }

        // 首轮覆盖全组。平时优先检查当前节点和热备，其他节点轮流复核。
        async Task Health(CancellationToken token)
        {
            var nodes = pool.Nodes;
            while (true)
            {
                var start = DateTime.Now;
                List<Node> top;
                lock (Gate)
                {
                    double max = H.Max(nodes, O, start);
                    top = nodes.OrderByDescending(n => n.Key == H.Pick).ThenByDescending(n => H.Get(n.Key).Score(start, O, max)).Take(3).ToList();
                    top.AddRange(nodes.Except(top).OrderBy(n => H.Get(n.Key).Check).Take(4));
                }

                await Task.WhenAll(top.Distinct().Select(n => Ping(n, token)));
                int wait = Math.Max(500, (int)(O.Seconds * 1000 - (DateTime.Now - start).TotalMilliseconds));
                await Task.Delay(wait, token);
            }
        }

        async Task Warm(CancellationToken token)
        {
            var nodes = pool.Nodes.OrderByDescending(n => n.Key == H.Pick).ThenByDescending(n => H.Get(n.Key).FreshSpeed(DateTime.Now, O)).ToList();
            for (int i = 0; i < nodes.Count; i += 5)
                await Task.WhenAll(nodes.Skip(i).Take(5).Select(n => Ping(n, token)));
            lock (Gate)
            {
                H.Change = DateTime.MinValue;
                Select();
            }
        }

        async Task Measure(CancellationToken token)
        {
            var nodes = pool.Nodes.OrderBy(n => Guid.NewGuid()).ToList();
            lock (Gate)
            {
                Measuring = true;
                Progress = 0;
                Total = nodes.Count;
                manual = false;
                H.Next = DateTime.Now.AddMinutes(O.Minutes);
            }

            int success = 0;
            try
            {
                foreach (var n in nodes)
                {
                    token.ThrowIfCancellationRequested();
                    bool down;
                    lock (Gate)
                        down = H.Get(n.Key).Down;
                    var r = down ? new Result
                    {
                        Detail = "节点离线"
                    }

                    : await Task.Run(() => Probe.Run(n.Port, P.Owner, pass, O.MB * 1000000, token, false, 15000));
                    lock (Gate)
                    {
                        H.Bytes += r.Bytes;
                        if (!token.IsCancellationRequested)
                        {
                            H.Get(n.Key).Record(r, DateTime.Now);
                            H.Add("测速", n.Name + "   " + (r.Ok ? r.Speed.ToString("0.00") + " MB/s" : "未完成 " + r.Detail), n.Key, r.Bytes);
                            if (r.Ok)
                                success++;
                            Progress++;
                            Dirty = true;
                        }
                    }

                    await Task.Delay(350, token);
                }

                lock (Gate)
                {
                    H.Last = DateTime.Now;
                    if (H.Next <= H.Last)
                        H.Next = H.Last.AddMinutes(O.Minutes);
                    H.Add("汇总", "本轮 " + success + " / " + Total + " 个测速成功");
                    if (success > 0)
                        Issue = "";
                    else
                        Issue = "测速站暂不可用或节点超时，按健康数据选路。";
                    // 首轮完整带宽数据产生后立即评估一次。
                    if (H.Events.Count(e => e.Kind == "汇总") == 1)
                        H.Change = DateTime.MinValue;
                }
            }
            finally
            {
                lock (Gate)
                {
                    Measuring = false;
                    if (!token.IsCancellationRequested)
                        Select();
                }

                Save();
            }
        }

        async Task Loop(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    using (var session = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        Task health = null, measure = null;
                        try
                        {
                            Sync();
                            Issue = "";
                            await Warm(session.Token);
                            health = Health(session.Token);
                            DateTime refresh = DateTime.Now.AddSeconds(60), save = DateTime.Now.AddSeconds(30);
                            while (!token.IsCancellationRequested)
                            {
                                if (!pool.Core.Alive)
                                    throw new Hint("独立内核已退出，正在自动恢复。");
                                if (health.IsCompleted)
                                    await health;
                                if (measure != null && measure.IsCompleted)
                                {
                                    await measure;
                                    measure = null;
                                    if (temporary)
                                        return;
                                }

#if TESTS
                            if(FastRefresh){refresh=DateTime.MinValue;FastRefresh=false;}
#endif
                                if (DateTime.Now >= refresh)
                                {
                                    var old = pool;
                                    // 先结束本轮任务，再启用新订阅，避免混用两代端口。
                                    var fresh = Node.Read(source.Rows(P.Sub)).Where(n => n.Skip == null && !P.Excluded.Contains(n.Key)).Select(n => n.Key).OrderBy(k => k);
                                    if (!fresh.SequenceEqual(old.Nodes.Select(n => n.Key).OrderBy(k => k)))
                                    {
                                        break;
                                    }

                                    Sync();
                                    refresh = DateTime.Now.AddSeconds(60);
                                }

                                if (measure == null && (manual || DateTime.Now >= H.Next))
                                    measure = Measure(session.Token);
                                if (DateTime.Now >= save)
                                {
                                    if (Dirty)
                                        Save();
                                    save = DateTime.Now.AddSeconds(30);
                                }

                                Retire();
                                await Task.Delay(500, token);
                            }
                        }
                        catch (OperationCanceledException)when (token.IsCancellationRequested)
                        {
                            break;
                        }
                        catch (EntryProblem problem)
                        {
                            // 不再每隔 5 秒重试一个已不存在的入口。只停止当前策略。
                            lock (Gate)
                            {
                                relay.Target = 0;
                                EntryFailure = problem;
                                H.Add("异常", problem.Message);
                            }
                            return;
                        }
                        catch (Exception e)
                        {
                            lock (Gate)
                            {
                                Issue = J.Error(e);
                                Status = "等待重试";
                                H.Add("异常", Issue);
                                relay.Target = 0;
                            }

                            session.Cancel();
                            if (temporary)
                                return;
                            await Task.Delay(5000, token);
                        }
                        finally
                        {
                            session.Cancel();
                            foreach (var task in new[]
                            {
                                health,
                                measure
                            }

                            )
                                if (task != null)
                                    try
                                    {
                                        await task;
                                    }
                                    catch
                                    {
                                    }
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                relay?.Dispose();
                relay = null;
                pool?.Dispose();
                pool = null;
                foreach (var p in retired)
                    p.Dispose();
                retired.Clear();
                Status = "已停用";
                Save();
                Running = false;
            }
        }
    }
}
