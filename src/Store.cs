using System;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using Row = System.Collections.Generic.Dictionary<string, string>;

namespace QZ
{
    class Hint : Exception
    {
        public Hint(string s) : base(s)
        {
        }
    }

    // 入口问题需要用户处理，重试网络请求无法修复。
    class EntryProblem : Hint
    {
        public EntryProblem(string message) : base(message) { }
    }

    sealed class MissingEntry : EntryProblem
    {
        public MissingEntry() : base("v2rayN 中的本机入口已丢失。请在「策略管理」点「修复入口」。") { }
    }

    static class J
    {
        public static string Text(object v) => new JavaScriptSerializer
        {
            MaxJsonLength = 16777216
        }.Serialize(v);
        public static T Parse<T>(string s) => new JavaScriptSerializer
        {
            MaxJsonLength = 16777216
        }.Deserialize<T>(s);
        public static string Hash(string s)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "");
        }

        public static string Random(int n)
        {
            var bytes = new byte[n];
            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(bytes);
            return BitConverter.ToString(bytes).Replace("-", "");
        }

        public static string Get(this Row r, string k) => r.TryGetValue(k, out var v) ? v ?? "" : "";
        public static int Int(this Row r, string k) => int.TryParse(r.Get(k), out int i) ? i : 0;
        public static string Error(Exception e)
        {
            if (e is Hint)
                return e.Message;
            if (e is UnauthorizedAccessException)
                return "没有写入权限。请把程序放到自己能写入的文件夹，并检查 v2rayN 目录权限。";
            if (e is SocketException)
                return "端口忙或网络未连通。检查其他运行中的助手，稍后重试。";
            if (e is IOException)
                return "无法读写文件。请查看剩余空间及文件占用情况。";
            return "未能完成操作（" + e.GetType().Name + "）。请在「工具」中检查环境。";
        }

        public static void PrivateDir(string path)
        {
            if (Directory.Exists(path))
                return;
            var acl = new DirectorySecurity();
            acl.SetAccessRuleProtection(true, false);
            foreach (var sid in new[]
            {
                WindowsIdentity.GetCurrent().User,
                new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
                new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null)
            }

            )
                acl.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            Directory.CreateDirectory(path, acl);
        }

        public static void Save(string path, object value)
        {
            string temp = path + "." + Random(5) + ".tmp";
            File.WriteAllText(temp, Text(value), new UTF8Encoding(false));
            if (File.Exists(path))
                File.Replace(temp, path, null);
            else
                File.Move(temp, path);
        }

        public static int EntryPort()
        {
            // 避开 Windows 默认的临时端口段，重启后更少出现端口占用。
            var random = new Random(Guid.NewGuid().GetHashCode());
            for (int i = 0; i < 30; i++)
            {
                int port = random.Next(20000, 44000);
                var listener = new TcpListener(IPAddress.Loopback, port);
                try
                {
                    listener.ExclusiveAddressUse = true;
                    listener.Start();
                    return port;
                }
                catch (SocketException)
                {
                }
                finally
                {
                    listener.Stop();
                }
            }

            throw new Hint("未找到空闲的本机端口，请关闭不需要的应用后重试。");
        }

        public static int FreePort()
        {
            var t = new TcpListener(IPAddress.Loopback, 0);
            t.Start();
            try
            {
                return ((IPEndPoint)t.LocalEndpoint).Port;
            }
            finally
            {
                t.Stop();
            }
        }
    }

    // 通过 Windows 自带的 SQLite，日常只读。仅在用户确认后增删、修复或改名本程序的入口。
    sealed class Db : IDisposable
    {
        const string D = "winsqlite3.dll";
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_open_v2(byte[] file, out IntPtr db, int flags, IntPtr vfs);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_close(IntPtr db);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_busy_timeout(IntPtr db, int ms);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int sqlite3_prepare16_v2(IntPtr db, string sql, int len, out IntPtr st, IntPtr tail);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int sqlite3_bind_text16(IntPtr st, int i, string v, int len, IntPtr destructor);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_step(IntPtr st);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_finalize(IntPtr st);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_column_count(IntPtr st);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr sqlite3_column_text16(IntPtr st, int i);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr sqlite3_column_name16(IntPtr st, int i);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr sqlite3_backup_init(IntPtr dst, byte[] name, IntPtr src, byte[] from);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_backup_step(IntPtr b, int pages);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_backup_finish(IntPtr b);
        IntPtr handle;
        static void Check(int result)
        {
            if (result == 0)
                return;
            if (result == 5 || result == 6)
                throw new Hint("v2rayN 正在保存配置。请等几秒再试。");
            throw new Hint("无法读取或写入 v2rayN 配置（SQLite " + result + "）。请检查目录、版本和文件权限。");
        }

        public Db(string path, bool write = false, bool create = false)
        {
            var rc = sqlite3_open_v2(Encoding.UTF8.GetBytes(path + "\0"), out handle, create ? 6 : write ? 2 : 1, IntPtr.Zero);
            if (rc != 0)
                Dispose();
            Check(rc);
            sqlite3_busy_timeout(handle, 1400);
        }

        public void Dispose()
        {
            if (handle != IntPtr.Zero)
            {
                sqlite3_close(handle);
                handle = IntPtr.Zero;
            }
        }

        public List<Row> Q(string sql, params string[] args)
        {
            Check(sqlite3_prepare16_v2(handle, sql, -1, out var st, IntPtr.Zero));
            var rows = new List<Row>();
            try
            {
                for (int i = 0; i < args.Length; i++)
                    Check(sqlite3_bind_text16(st, i + 1, args[i], -1, new IntPtr(-1)));
                int rc;
                while ((rc = sqlite3_step(st)) == 100)
                {
                    var row = new Row(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < sqlite3_column_count(st); i++)
                        row[Marshal.PtrToStringUni(sqlite3_column_name16(st, i))] = Marshal.PtrToStringUni(sqlite3_column_text16(st, i)) ?? "";
                    rows.Add(row);
                }

                if (rc != 101)
                    Check(rc);
                return rows;
            }
            finally
            {
                sqlite3_finalize(st);
            }
        }

        public void Backup(string file)
        {
            using (var dst = new Db(file, true, true))
            {
                var main = Encoding.ASCII.GetBytes("main\0");
                var b = sqlite3_backup_init(dst.handle, main, handle, main);
                if (b == IntPtr.Zero)
                    throw new Hint("无法创建备份，已取消修改。");
                int rc = sqlite3_backup_step(b, -1);
                Check(sqlite3_backup_finish(b));
                if (rc != 101)
                    throw new Hint("未能完成备份。请稍后重试。");
                if (dst.Q("pragma integrity_check").Single().Values.First() != "ok")
                    throw new Hint("备份校验失败，已取消修改。");
            }
        }
    }

    class Policy
    {
        public string Id, Sub, Name, Owner;
        public int Port;
        public bool Enabled;
        public Options Settings = new Options();
        public List<string> Excluded = new List<string>();
    }

    class Local
    {
        public string Root = "";
        public List<Policy> Policies = new List<Policy>();
        public static string Dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Local");
        public static string FileName => Path.Combine(Dir, "settings.json");

        public static Local Load()
        {
            J.PrivateDir(Dir);
            if (!File.Exists(FileName))
                return new Local();
            try
            {
                return J.Parse<Local>(File.ReadAllText(FileName)) ?? throw new FormatException();
            }
            catch
            {
                throw new Hint("本地设置损坏。请保留 Local 文件夹，用其中的 settings.previous 还原 settings.json 后重试。");
            }
        }

        public void Save()
        {
            J.PrivateDir(Dir);
            if (File.Exists(FileName))
                File.Copy(FileName, Path.Combine(Dir, "settings.previous"), true);
            J.Save(FileName, this);
        }
    }

    class Source
    {
        public string Root;
        public string Database => Path.Combine(Root, @"guiConfigs\guiNDB.db");
        public string Gui => Path.Combine(Root, @"guiConfigs\guiNConfig.json");
#if TESTS
    public string TestCore;
    public string Xray=>TestCore??Path.Combine(Root,@"bin\xray\xray.exe");
#else
        public string Xray => Path.Combine(Root, @"bin\xray\xray.exe");
#endif
        public string Exe => Path.Combine(Root, "v2rayN.exe");
        public string BackupDir => Path.Combine(Root, "backups");

        public Source(string root)
        {
            Root = Path.GetFullPath(root);
        }

        public bool Exists => File.Exists(Exe) && File.Exists(Database) && File.Exists(Gui) && File.Exists(Xray);

        public string Active()
        {
            try
            {
                return Convert.ToString(J.Parse<Dictionary<string, object>>(File.ReadAllText(Gui))["IndexId"]);
            }
            catch
            {
                throw new Hint("暂时读不到当前节点，请等 v2rayN 保存完毕后重试。");
            }
        }

        [DllImport("kernel32.dll")]
        static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder path, ref int count);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr h);
        public static Source Detect()
        {
            var dirs = new List<string>
            {
                AppDomain.CurrentDomain.BaseDirectory,
                Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."))
            };
            foreach (var p in Process.GetProcessesByName("v2rayN"))
            {
                try
                {
                    var h = OpenProcess(0x1000, false, p.Id);
                    if (h != IntPtr.Zero)
                    {
                        try
                        {
                            int size = 4096;
                            var path = new StringBuilder(size);
                            if (QueryFullProcessImageName(h, 0, path, ref size))
                                dirs.Insert(0, Path.GetDirectoryName(path.ToString()));
                        }
                        finally
                        {
                            CloseHandle(h);
                        }
                    }
                }
                catch
                {
                }
                finally
                {
                    p.Dispose();
                }
            }

            foreach (var folder in new[]
            {
                Environment.SpecialFolder.DesktopDirectory,
                Environment.SpecialFolder.Programs,
                Environment.SpecialFolder.CommonPrograms,
                Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolder.ProgramFiles
            }

            )
            {
                var path = Environment.GetFolderPath(folder);
                dirs.Add(Path.Combine(path, "v2rayN"));
                dirs.Add(Path.Combine(path, "Programs", "v2rayN"));
                try
                {
                    foreach (var file in Directory.EnumerateFiles(path, "*v2ray*.lnk"))
                    {
                        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                        string target = shell.CreateShortcut(file).TargetPath;
                        if (File.Exists(target))
                            dirs.Add(Path.GetDirectoryName(target));
                    }
                }
                catch
                {
                }
            }

            return dirs.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().Select(x => new Source(x)).FirstOrDefault(x => x.Exists);
        }

        public string Check()
        {
            if (!Exists)
                throw new Hint("请选包含 v2rayN.exe、guiConfigs 和 bin\\xray 的完整目录，先运行一次 v2rayN。");
            var v = FileVersionInfo.GetVersionInfo(Exe);
            if (v.FileMajorPart != 7 || v.FileMinorPart != 25)
                throw new Hint("为保护原配置，目前只对 v2rayN 7.25.x 开放写入。请使用兼容的便携版。");
            using (var db = new Db(Database))
            {
                db.Q("select IndexId,Subid,Remarks,Username,Password,ProtoExtra,TransportExtra,ConfigVersion from ProfileItem limit 0");
                db.Q("select IndexId,Delay,Speed,Sort from ProfileExItem limit 0");
                if (db.Q("select 1 from ProfileItem where ConfigVersion>4 limit 1").Count != 0)
                    throw new Hint("节点格式已升级，请先更新轻舟。");
            }

            Active();
            return "v2rayN " + v.FileVersion + "   ·   " + Core.Version(Xray);
        }

        public List<Row> Subs()
        {
            using (var db = new Db(Database))
                return db.Q("select Id,Remarks from SubItem where Enabled=1 order by Sort,Remarks");
        }

        public List<Row> Rows(string sub)
        {
            using (var db = new Db(Database))
                return db.Q("select * from ProfileItem where Subid=? and IsSub=1 and ConfigType<100 order by Remarks,IndexId", sub);
        }

        public Row Entry(Policy p, Db db)
        {
            // 按 ID 区分「已删除」和「仍存在但身份不符」。后者绝不能当空位重建。
            var row = db.Q("select * from ProfileItem where IndexId=?", p.Id).SingleOrDefault();
            if (row == null)
                throw new MissingEntry();
            if (row.Get("Subid") != p.Sub || row.Get("IsSub") != "0" || row.Get("ConfigType") != "4"
                || row.Get("Address") != "127.0.0.1" || row.Get("Username") != p.Owner
                || row.Int("Port") != p.Port || p.Port < 1 || p.Port > 65535
                || !(p.Owner?.StartsWith("qz_", StringComparison.Ordinal) ?? false) || row.Get("Password").Length < 24)
                throw new EntryProblem("同一编号的入口与轻舟记录不符。请核对 v2rayN 目录、订阅、端口和账号，轻舟不会覆盖该记录。");
            return row;
        }

        public void VerifyEntry(Policy p)
        {
            using (var db = new Db(Database))
                Entry(p, db);
        }

        static void RequireSubscription(Policy p, Db db)
        {
            if (!db.Q("select 1 from SubItem where Id=? and Enabled=1", p.Sub).Any())
                throw new EntryProblem("原订阅已停用或删除。请先在 v2rayN 中恢复原订阅。");
            if (db.Q("select 1 from SubItem where Id=? and (coalesce(PrevProfile,'')<>'' or coalesce(NextProfile,'')<>'')", p.Sub).Any())
                throw new EntryProblem("这个订阅已配置前置或后置代理，暂时不能使用独立选路。");
        }

        static void CheckVacancy(Policy p, Db db)
        {
            if (db.Q("select 1 from ProfileItem where IndexId=? or Username=?", p.Id, p.Owner).Any())
                throw new EntryProblem("该编号或账号已有记录。请重新检查入口，轻舟不会覆盖现有配置。");
            if (db.Q("select 1 from ProfileItem where Subid=? and Remarks=?", p.Sub, p.Name).Any())
                throw new EntryProblem("订阅中已有同名配置。请先在 v2rayN 中核对名称，再修复。");
            if (db.Q("select 1 from ProfileItem where Address in ('127.0.0.1','localhost','::1') and Port=?", p.Port.ToString()).Any())
                throw new EntryProblem("端口 " + p.Port + " 已被其他本机入口使用。请先检查 v2rayN 配置。");
        }

        // 仅重建轻舟签发且确实缺失的本机入口。保留 ID，历史和排除项仍属于原策略。
        public void Repair(Policy p)
        {
            Check();
            if (!Regex.IsMatch(p.Id ?? "", @"\A[45][0-9]{18}\z")
                || !Regex.IsMatch(p.Owner ?? "", @"\Aqz_[0-9A-F]{16}\z")
                || string.IsNullOrWhiteSpace(p.Sub) || p.Port < 20000 || p.Port >= 44000)
                throw new EntryProblem("策略标识或端口异常，无法确认入口归属。请检查原来的本机设置。");
            using (var db = new Db(Database))
            {
                RequireSubscription(p, db);
                CheckVacancy(p, db);
            }
            using (var reservation = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
            {
                try
                {
                    reservation.ExclusiveAddressUse = true;
                    reservation.Bind(new IPEndPoint(IPAddress.Loopback, p.Port));
                }
                catch (SocketException)
                {
                    throw PortProblem(p);
                }

                WriteEntry(p, "repair", p.Name);
            }
        }

        public static EntryProblem PortProblem(Policy p) =>
            new EntryProblem("本机端口 " + p.Port + " 被占用或不可用。请关闭占用该端口的程序后重试。");

        public List<Row> Orphans()
        {
            using (var db = new Db(Database))
                return db.Q("select IndexId,Subid,Remarks,Username,Port from ProfileItem where ConfigType=4 and IsSub=0 and Address='127.0.0.1' and Username glob 'qz_*'");
        }

        public string Backup()
        {
            Directory.CreateDirectory(BackupDir);
            var dir = Path.Combine(BackupDir, "Qingzhou-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + J.Random(3));
            J.PrivateDir(dir);
            using (var db = new Db(Database))
                db.Backup(Path.Combine(dir, "guiNDB.db"));
            File.Copy(Gui, Path.Combine(dir, "guiNConfig.json"));
            return dir;
        }

        public Policy Create(string sub, string name, Options options, List<string> excluded)
        {
            var p = new Policy
            {
                Id = (4000000000000000000UL + BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0) % 2000000000000000000UL).ToString(),
                Sub = sub,
                Name = name.Trim(),
                Settings = options,
                Excluded = excluded,
                Owner = "qz_" + J.Random(8)
            };
            var used = Orphans().Select(r => r.Int("Port")).ToList();
            do
            {
                p.Port = J.EntryPort();
            }
            while (used.Contains(p.Port));
            Change(p, "create", p.Name);
            return p;
        }

        public void Change(Policy p, string op, string name)
        {
            Check();
            if (op != "create" && op != "delete" && op != "rename")
                throw new ArgumentException();
            WriteEntry(p, op, name);
        }

        void WriteEntry(Policy p, string op, string name)
        {
            bool insert = op == "create" || op == "repair";
            if (string.IsNullOrWhiteSpace(name) || name.Length > 80 || name.Any(char.IsControl))
                throw new Hint("请为策略起一个 1 到 80 字的名称。");
            if (op == "delete" && Active() == p.Id)
                throw new Hint("请先在 v2rayN 切到其他节点，再删除这个策略。");
            Backup();
            using (var db = new Db(Database, true))
            {
                db.Q("begin immediate");
                try
                {
                    if (!insert)
                        Entry(p, db);
                    if (op == "rename" && db.Q("select 1 from ProfileItem where Subid=? and Remarks=? and IndexId<>?", p.Sub, name, p.Id).Count != 0)
                        throw new Hint("名称已存在，换个名字试试。");
                    if (insert)
                    {
                        // 备份与写入之间可能发生订阅更新，必须在写锁内再次核对。
                        RequireSubscription(p, db);
                        CheckVacancy(p, db);
                        db.Q(@"insert into ProfileItem(IndexId,ConfigType,CoreType,ConfigVersion,Subid,IsSub,DisplayLog,Remarks,Address,Port,Password,Username,Network,StreamSecurity,AllowInsecure,Sni,Alpn,Fingerprint,ProtoExtra,MuxEnabled,AlterId)
                    values(?,4,2,4,?,0,1,?,'127.0.0.1',?,?,?,'raw','','','','','','{}',0,0)", p.Id, p.Sub, name, p.Port.ToString(), J.Random(24), p.Owner);
                        // v2rayN 删除节点后有时会保留统计记录。已有记录原样保留。
                        if (op != "repair" || !db.Q("select 1 from ProfileExItem where IndexId=?", p.Id).Any())
                            db.Q("insert into ProfileExItem(IndexId,Delay,Speed,Sort) values(?,0,0,0)", p.Id);
                        Entry(p, db);
                    }
                    else if (op == "rename")
                        db.Q("update ProfileItem set Remarks=? where IndexId=?", name, p.Id);
                    else
                    {
                        if (Active() == p.Id)
                            throw new Hint("请先切到其他节点，再删除此入口。");
                        db.Q("delete from ProfileExItem where IndexId=?", p.Id);
                        db.Q("delete from ProfileItem where IndexId=?", p.Id);
                    }

                    if (db.Q("pragma integrity_check").Single().Values.First() != "ok")
                        throw new Hint("数据校验失败，已取消修改。");
                    db.Q("commit");
                }
                catch
                {
                    try
                    {
                        db.Q("rollback");
                    }
                    catch
                    {
                    }

                    throw;
                }
            }
        }
    }
}
