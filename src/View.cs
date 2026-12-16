using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Threading;
using System.Text;
using System.Globalization;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using IO = System.IO.Path;
using Row = System.Collections.Generic.Dictionary<string, string>;

[assembly: System.Reflection.AssemblyTitle("轻舟 · 智能选路助手")]
[assembly: System.Reflection.AssemblyProduct("Qingzhou")]
[assembly: System.Reflection.AssemblyVersion("1.0.1.0")]
namespace QZ
{
    partial class Desk : Window
    {
        const string Ink = "#142E39", Green = "#007863", Soft = "#61737D", Gray = "#F4F7F8", Line = "#DFE7EA", Mint = "#E3F5EE", Red = "#B94834", White = "#FFFFFF";
        static SolidColorBrush B(string s)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(s);
            b.Freeze();
            return b;
        }

        static Thickness M(double l = 0, double t = 0, double r = 0, double b = 0) => new Thickness(l, t, r, b);
        static TextBlock T(string text, double size = 14, string color = Ink, bool bold = false)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = size,
                Foreground = B(color),
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        new static TextBlock Icon(string code, int size = 17, string color = Soft)
        {
            var t = T(code, size, color);
            t.FontFamily = new FontFamily("Segoe MDL2 Assets");
            t.Width = size + 4;
            return t;
        }

        static StackPanel S(params UIElement[] elements)
        {
            var x = new StackPanel();
            foreach (var e in elements)
                if (e != null)
                    x.Children.Add(e);
            return x;
        }

        static StackPanel H(params UIElement[] elements)
        {
            var x = S(elements);
            x.Orientation = Orientation.Horizontal;
            x.VerticalAlignment = VerticalAlignment.Center;
            return x;
        }

        static TType Pad<TType>(TType el, double l = 0, double t = 0, double r = 0, double b = 0)
            where TType : FrameworkElement
        {
            el.Margin = M(l, t, r, b);
            return el;
        }

        static Border Box(UIElement e, string color = White, int padding = 18, int radius = 13, string outline = Line)
        {
            return new Border
            {
                Child = e,
                Background = B(color),
                Padding = new Thickness(padding),
                CornerRadius = new CornerRadius(radius),
                BorderBrush = B(outline),
                BorderThickness = new Thickness(1)
            };
        }

        static Grid Cols(double[] sizes, params UIElement[] elements)
        {
            var g = new Grid();
            for (int i = 0; i < sizes.Length; i++)
            {
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = sizes[i] > 0 ? new GridLength(sizes[i]) : sizes[i] == 0 ? GridLength.Auto : new GridLength(-sizes[i], GridUnitType.Star) });
                if (i < elements.Length && elements[i] != null)
                {
                    Grid.SetColumn(elements[i], i);
                    g.Children.Add(elements[i]);
                }
            }

            return g;
        }

        static Grid Pair(UIElement left, UIElement right) => Cols(new double[] { -1, 0 }, left, right);
        static Button Btn(string text, Action action, bool primary = false, string icon = "", bool danger = false)
        {
            var c = primary ? White : danger ? Red : Ink;
            var label = T(text, 13, c, true);
            var btn = new Button
            {
                Content = icon == "" ? (object)label : H(Pad(Icon(icon, 15, c), 0, 0, 7), label),
                Background = B(primary ? Green : White),
                BorderBrush = B(primary ? Green : Line),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Padding = M(14, 9, 14, 9),
                VerticalAlignment = VerticalAlignment.Center,
                MinHeight = 36
            };
            btn.Click += (s, e) =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(J.Error(ex), "轻舟", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            };
            return btn;
        }

        static TextBox Field(string value)
        {
            var e = new TextBox
            {
                Text = value,
                Padding = M(9, 7, 9, 7),
                MinHeight = 34,
                VerticalContentAlignment = VerticalAlignment.Center,
                BorderBrush = B("#CBD8DC"),
                Foreground = B(Ink)
            };
            e.GotKeyboardFocus += (s, a) => e.SelectAll();
            return e;
        }

        static ComboBox Combo(IEnumerable<string> values, int selected = 0)
        {
            var c = new ComboBox
            {
                MinHeight = 36,
                Padding = M(8, 6, 8, 6),
                VerticalContentAlignment = VerticalAlignment.Center,
                Background = B(White),
                Foreground = B(Ink),
                BorderBrush = B(Line)
            };
            foreach (var v in values)
                c.Items.Add(v);
            c.SelectedIndex = c.Items.Count > 0 ? selected : -1;
            return c;
        }

        static Border Pill(string text, bool ok = false)
        {
            var b = Box(T(text, 12, ok ? Green : Soft, true), ok ? Mint : Gray, 0, 12, ok ? Mint : Gray);
            b.Padding = M(10, 4, 10, 4);
            b.HorizontalAlignment = HorizontalAlignment.Left;
            b.VerticalAlignment = VerticalAlignment.Center;
            return b;
        }

        static Border Rule() => Pad(new Border { Height = 1, Background = B(Line) }, 0, 12, 0, 12);
        static UIElement Mark()
        {
            var c = new Canvas
            {
                Width = 36,
                Height = 36
            };
            c.Children.Add(new Rectangle { Height = 36, Width = 36, RadiusX = 11, RadiusY = 11, Fill = B(Green) });
            c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M6,20 L20,6 L19,18 Z M20,18 L22,11 L28,18 Z M6,23 L30,20 L25,27 L12,28 Z"), Fill = B(White) });
            return c;
        }

        static FrameworkElement Graphic()
        {
            var c = new Canvas
            {
                Width = 200,
                Height = 104,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            Action<string, string, string, double> path = (s, fill, stroke, w) => c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse(s), Fill = fill == null ? null : B(fill), Stroke = stroke == null ? null : B(stroke), StrokeThickness = w });
            c.Children.Add(Pad(new Ellipse { Width = 72, Height = 72, Fill = B("#C3ECDD") }, 93, 6));
            path("M0,86 Q43,65 100,78 T200,72 M38,99 Q84,83 138,92 T193,90", null, "#89CDB9", 2);
            path("M18,67 C30,40 64,63 77,37 Q88,15 64,16 Q45,18 57,32 C67,44 118,8 179,8", null, "#89CDB9", 1.7);
            path("M85,63 L131,12 L125,57 Z", "#008571", null, 0);
            path("M132,56 L137,26 L158,52 Z", "#50B29C", null, 0);
            path("M76,69 L171,57 L152,77 L98,81 Z", "#134A4B", null, 0);
            foreach (var point in new[]
            {
                new Point(14, 64),
                new Point(175, 4)
            }

            )
                c.Children.Add(Pad(new Ellipse { Width = 8, Height = 8, Fill = B(Green) }, point.X, point.Y));
            return c;
        }

        Local local;
        Source src;
        readonly List<Engine> engines = new List<Engine>();
        Engine E => engines.Count == 0 ? null : engines[Math.Min(index, engines.Count - 1)];

        int index, page;
        string message = "";
        bool exiting;
        ComboBox choice;
        StackPanel nav, body;
        ScrollViewer scroll;
        TextBlock foot;
        Forms.NotifyIcon tray;
        readonly DispatcherTimer timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        readonly string[] pages =
        {
            "概览",
            "策略管理",
            "节点排名",
            "运行记录",
            "高级设置",
            "工具"
        };
        readonly string[] glyphs =
        {
            "\uE80F",
            "\uE9D5",
            "\uE9D9",
            "\uE81C",
            "\uE713",
            "\uE90F"
        };
        bool test;
        string filterKey;
        int logFilter;
        public Desk(Local config, bool testing = false)
        {
            test = testing;
            local = config;
            Title = "轻舟   ·   v2rayN 智能选路助手";
            FontFamily = new FontFamily("Microsoft YaHei UI");
            FontSize = 14;
            Foreground = B(Ink);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = B(Gray);
            Width = Math.Min(1110, SystemParameters.WorkArea.Width);
            Height = Math.Min(758, SystemParameters.WorkArea.Height);
            MinWidth = Math.Min(840, Width);
            MinHeight = Math.Min(540, Height);
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            Resources.Add(typeof(Button), XamlReader.Parse(@"<Style TargetType='Button' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border x:Name='bg' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
        Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8' Padding='{TemplateBinding Padding}'>
        <ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Border>
        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter Property='Opacity' Value='0.78'/><Setter Property='BorderBrush' Value='#41AC91'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter Property='BorderBrush' Value='#208FDB'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Setter Property='Opacity' Value='0.65'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>"));
            var side = new DockPanel
            {
                Margin = M(15, 27, 15, 18)
            };
            var brand = Pad(H(Mark(), Pad(S(T("轻舟", 20, Ink, true), T("智能选路助手", 11, Soft)), 10)), 7, 0, 0, 38);
            DockPanel.SetDock(brand, Dock.Top);
            side.Children.Add(brand);
            foot = T("", 12, Soft);
            var bottom = Pad(S(foot, Rule(), Pair(T("轻舟   1.0.1", 12, Soft), Btn("退出", Exit))), 5);
            DockPanel.SetDock(bottom, Dock.Bottom);
            side.Children.Add(bottom);
            nav = S();
            side.Children.Add(nav);
            body = S();
            scroll = new ScrollViewer
            {
                Background = B(Gray),
                Content = body,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = M(29, 26, 29, 28)
            };
            Content = Cols(new double[] { 181, -1 }, new Border { Background = B(White), Child = side, BorderBrush = B(Line), BorderThickness = M(0, 0, 1) }, scroll);
            try
            {
                src = string.IsNullOrEmpty(local.Root) ? Source.Detect() : new Source(local.Root);
                if (src != null && src.Exists)
                {
                    foreach (var p in local.Policies)
                    {
                        var engine = new Engine(src, p);
                        engines.Add(engine);
                        if (p.Enabled && !test)
                            try
                            {
                                engine.Start();
                            }
                            catch (EntryProblem problem)
                            {
                                engine.EntryFailure = problem;
                            }
                            catch (Exception ex)
                            {
                                engine.Issue = J.Error(ex);
                            }
                    }
                }
                else
                    src = null;
            }
            catch (Exception ex)
            {
                message = J.Error(ex);
            }

            page = E == null ? 1 : 0;
            if (src != null && E == null && local.Policies.Count > 0)
                message = "原 v2rayN 目录已变化。请选择同一份 v2rayN，或用全新便携包匹配新电脑。";
            if (!test)
            {
                SetupTray();
                Closing += (s, a) =>
                {
                    if (!exiting && engines.Any(e => e.Running))
                    {
                        a.Cancel = true;
                        Hide();
                        tray.ShowBalloonTip(2000, "轻舟仍在运行", "双击托盘图标返回。要完全关闭，请选择退出。", Forms.ToolTipIcon.Info);
                    }
                };
                Closed += (s, a) =>
                {
                    timer.Stop();
                    tray.Dispose();
                    foreach (var e in engines)
                        e.Dispose();
                };
                timer.Tick += (s, a) =>
                {
                    try
                    {
                        NotifyEntryFailures();
                        if (!IsVisible || !IsActive || choice?.IsDropDownOpen == true)
                            return;
                        if (E != null && (page == 0 || page == 2 || page == 3))
                        {
                            if (E != null && !E.Running && DateTime.Now - E.LastSync > TimeSpan.FromMinutes(1))
                                E.ReloadStopped();
                            else if (engines.All(x => !x.Running) && previousTick == E.H.Last && previousStatus == E.Status)
                                return;
                            previousTick = E.H.Last;
                            previousStatus = E.Status;
                            if (!Mouse.LeftButton.Equals(MouseButtonState.Pressed) && !openCombo() && !(Keyboard.FocusedElement is Button && Keyboard.Modifiers != ModifierKeys.None))
                                Render(false);
                        }
                    }
                    catch (Exception ex)
                    {
                        message = J.Error(ex);
                    }
                };
                timer.Start();
            }

            Render();
        }

        void NotifyEntryFailures()
        {
            bool changed = false;
            foreach (var engine in engines)
            {
                var problem = engine.EntryFailure;
                if (engine.Running || !engine.P.Enabled || problem == null)
                    continue;
                engine.P.Enabled = false;
                changed = true;
                tray?.ShowBalloonTip(5000, "轻舟 · " + engine.P.Name + " 已停用", problem.Message, Forms.ToolTipIcon.Warning);
            }
            if (!changed)
                return;
            local.Save();
            if (page == 0 || page == 2 || page == 3 || (page == 1 && showingPolicies))
                Render(false);
        }

        bool showingPolicies;
        DateTime previousTick;
        string previousStatus;
        bool openCombo() => Keyboard.FocusedElement is ComboBox c && c.IsDropDownOpen;
        void SetupTray()
        {
            tray = new Forms.NotifyIcon
            {
                Icon = System.Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath),
                Text = "轻舟 · 智能选路助手",
                Visible = true
            };
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("打开轻舟", null, (s, a) => Bring());
            menu.Items.Add("启动当前策略", null, (s, a) => Safe(() =>
            {
                if (E != null && !E.Running)
                    Toggle();
                else
                    Bring();
            }));
            menu.Items.Add("停止当前策略", null, (s, a) => Safe(() =>
            {
                if (E != null && E.Running)
                    Toggle();
                else
                    Bring();
            }));
            menu.Items.Add("退出", null, (s, a) => Safe(Exit));
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += (s, a) => Bring();
        }

        public void Bring()
        {
            Show();
            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;
            Activate();
        }

        void Safe(Action a)
        {
            try
            {
                a();
            }
            catch (Exception e)
            {
                MessageBox.Show(J.Error(e), "轻舟");
            }
        }

        bool Ask(string text)
        {
#if TESTS
            if (test)
                return TestConfirm?.Invoke(text) ?? false;
#endif
            return MessageBox.Show(text, "轻舟", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
        }
        void Exit()
        {
            if (engines.Any(x => x.Running) && !Ask("退出会断开经过轻舟的连接。请先在 v2rayN 切到普通节点。确定退出？"))
                return;
            exiting = true;
            Close();
        }

        void Go(int n, string msg = "")
        {
            page = E == null && n != 5 ? 1 : n;
            logPage = 0;
            message = msg;
            filterKey = null;
            logFilter = 0;
            Render();
        }

        void Note(string msg)
        {
            message = msg;
            Render();
        }

        void Add(UIElement e)
        {
            if (e is FrameworkElement f)
                f.Margin = M(0, 0, 0, 15);
            body.Children.Add(e);
        }

        void Render(bool reset = true)
        {
            if (reset)
                scroll.ScrollToTop();
            nav.Children.Clear();
            body.Children.Clear();
            for (int i = 0; i < pages.Length; i++)
            {
                int j = i;
                var btn = Btn("", () => Go(j));
                bool active = page == i;
                btn.Content = H(Icon(glyphs[i], 17, active ? Green : Soft), Pad(T(pages[i], 14, active ? Green : Ink, active), 12));
                btn.HorizontalContentAlignment = HorizontalAlignment.Left;
                btn.Padding = M(14, 12, 8, 12);
                btn.Background = btn.BorderBrush = B(active ? Mint : White);
                btn.IsEnabled = E != null || i == 1 || i == 5;
                nav.Children.Add(Pad(btn, 0, 0, 0, 5));
            }

            foot.Text = engines.Count == 0 ? "还没有策略" : engines.Count(e => e.Running) + " 个运行中  /  共 " + engines.Count + " 个";
            choice = Combo(engines.Select(x => x.P.Name), index);
            choice.Width = 216;
            choice.SelectionChanged += (s, a) =>
            {
                if (choice.SelectedIndex >= 0)
                {
                    index = choice.SelectedIndex;
                    Go(page);
                }
            };
            Add(Pair(T(pages[page], 25, Ink, true), E == null ? Pill("首次设置") : (UIElement)choice));
            if (!string.IsNullOrEmpty(message))
                Add(Box(Pair(T(message, 13, Green), Btn("知道了", () => Note(""))), Mint, 12, 10, Mint));
            if (page != 1 && E != null && !E.Running && E.EntryFailure != null)
                Add(EntryWarning(E));
            if (E != null && !string.IsNullOrEmpty(E.Issue))
                Add(Box(T(E.Issue, 13, Red), "#FFF3ED", 12, 10, "#F5E6D7"));
            if (page == 5)
            {
                Tools();
                return;
            }

            if (E == null || page == 1)
            {
                Manage();
                return;
            }

            lock (E.Gate)
            {
                switch (page)
                {
                    case 0:
                        Home();
                        break;
                    case 2:
                        Ranking();
                        break;
                    case 3:
                        Logs();
                        break;
                    case 4:
                        Advanced();
                        break;
                }
            }
        }

        static string When(DateTime d) => d.Year < 2000 ? "暂无" : d.ToString("MM-dd HH:mm");
        static string Num(double d, string fmt = "0") => d > 0 ? d.ToString(fmt) : "—";
        static Border Card(string label, string value, string unit, string icon)
        {
            var x = Box(S(H(Icon(icon, 16, Green), Pad(T(label, 13, Soft), 6)), Pad(H(T(value, 25, Ink, true), Pad(T(unit, 12, Soft), 7, 6)), 0, 10)), White, 16);
            return x;
        }

        void Home()
        {
            var e = E;
            var h = e.H;
            var p = e.P;
            var o = p.Settings;
            var n = e.All.FirstOrDefault(v => v.Key == h.Pick);
            var m = n == null ? new Metric() : h.Get(n.Key);
            bool active = false;
            try
            {
                active = src.Active() == p.Id;
            }
            catch
            {
            }

            var start = Btn(e.Once ? "取消测速" : e.Running ? "停止策略" : "启动策略", Toggle, true, e.Running ? "\uE71A" : "\uE768");
            var speed = Btn(e.Measuring ? "测速中 " + e.Progress + "/" + e.Total : "立即测速", Measure, false, "\uE9D9");
            speed.IsEnabled = !e.Measuring && !e.Once;
            var title = e.Running ? n?.Name ?? "正在检测可用节点" : h.Last.Year > 2000 ? "上次优选 · " + (n?.Name ?? "暂无可用节点") : "策略已就绪";
            var desc = e.Once ? "单次测速结束后将自动停止，不会接管你的代理。" : e.Running && e.Target == 0 ? "等待检测成功后再到 v2rayN 选择此入口。" : !e.Running ? (active ? "v2rayN 正在使用此入口，请启动策略以恢复代理。" : "先启动，等显示优选节点后，在 v2rayN 选择「" + p.Name + "」。") : active ? "v2rayN 已选择本策略。" : "已选好线路。在 v2rayN 选择「" + p.Name + "」即可接入。";
            if (!e.Running && e.EntryFailure != null)
            {
                title = e.EntryFailure is MissingEntry ? "需要修复本机入口" : "请检查本机入口";
                desc = "处理上方提示后即可重新启动。其他策略可以继续运行。";
            }
            var head = S(H(Pill(e.Status, e.Running), Pad(T("每 " + o.Minutes + " 分钟测速", 12, Green), 10)), Pad(T(title, 21, Ink, true), 0, 14, 0, 6), T(desc, 13, Soft), Pad(H(start, Pad(speed, 10)), 0, 19));
            Add(Box(Cols(new double[] { -1, 0 }, head, Graphic()), "#E9F7F1", 22, 15, "#D6EDE4"));
            Add(Cols(new double[] { -1, -1, -1 }, Pad(Card("下载速度", Num(m.Speed(), "0.00"), "MB/s", "\uE896"), 0, 0, 7), Pad(Card("平均响应", Num(m.Delay()), "毫秒", "\uE945"), 6, 0, 6), Pad(Card("稳定评分", Num(m.Stability()), "/ 100", "\uE73E"), 7)));
            var k = e.Candidates().Count;
            var detail = Box(S(Pair(T("测速计划", 16, Ink, true), Btn("调整计划", () => Go(4))), Rule(), Pair(T("上次完成", 13, Soft), T(When(h.Last), 13, Ink, true)), Pad(Pair(T("下次自动测速", 13, Soft), T(!e.Running || e.Once ? "启动后安排" : h.Next < DateTime.Now ? "准备中" : When(h.Next), 13, Ink, true)), 0, 12), Pad(Pair(T("累计测速下载", 13, Soft), T((h.Bytes / 1e6).ToString("0.0") + " MB", 13, Ink, true)), 0, 12)));
            var right = Box(S(Pair(T("候选节点", 16, Ink, true), Btn("查看排名", () => Go(2))), Rule(), H(T(k.ToString(), 26, Green, true), Pad(T("个参与优选", 13, Soft), 8, 7)), Pad(T(k > 0 && e.Candidates().Select(v => v.HostKey).Distinct().Count() == 1 ? "这些节点共用一个服务器地址，整台服务器离线时无法互相接替。" : "正常改选只影响新连接。原节点故障时，应用可能需要重连。", 12, Soft), 0, 8)));
            Add(Cols(new double[] { -1, -1 }, Pad(detail, 0, 0, 7), Pad(right, 7)));
            Add(Pair(T("最近动态", 16, Ink, true), Btn("全部记录", () => Go(3))));
            var ev = h.Events.FirstOrDefault();
            Add(T(ev == null ? "启动或测速后，这里会显示选路和网络变化。" : When(ev.Time) + "    " + ev.Text, 13, Soft));
        }

        Border EntryWarning(Engine engine)
        {
            var problem = engine.EntryFailure;
            var detail = T(problem.Message, 13, Red);
            if (problem is MissingEntry)
                return Box(Pair(detail, Btn("修复入口", () => RepairEntry(engine), true)), "#FFF3ED", 12, 10, "#F5E6D7");
            return Box(detail, "#FFF3ED", 12, 10, "#F5E6D7");
        }

        bool RepairEntry(Engine engine, bool startAfter = false)
        {
            if (engine.Running)
                throw new Hint("请先停止此策略，再修复入口。");
            engine.InspectEntry();
            if (engine.EntryFailure == null)
            {
                Note("本机入口已存在，未修改配置。");
                return false;
            }
            if (!(engine.EntryFailure is MissingEntry))
                throw engine.EntryFailure;
            var p = engine.P;
            string action = startAfter ? "修复后继续本次操作" : "只修复入口，暂不启动";
            if (!Ask("「" + p.Name + "」在 v2rayN 中的本机入口已丢失。\n\n将先备份配置，再用原端口 "
                + p.Port + " 重建入口，保留偏好和历史。不会切换 v2rayN 当前节点。\n\n" + action + "，是否继续？"))
                return false;

            src.Repair(p);
            engine.ReloadStopped();
            if (engine.EntryFailure != null)
                throw engine.EntryFailure;
            if (p.Enabled)
            {
                p.Enabled = false;
                local.Save();
            }
            if (!startAfter)
                Go(1, "已修复「" + p.Name + "」。如需刷新 v2rayN 列表，请切换一次订阅标签。");
            return true;
        }

        bool StartWithRepair(Engine engine, bool once)
        {
            try
            {
                engine.Start(once);
            }
            catch (MissingEntry)
            {
                if (!RepairEntry(engine, true))
                {
                    Render(false);
                    return false;
                }
                engine.Start(once);
            }
            return true;
        }

        void Toggle()
        {
            var e = E;
            if (e.Running)
            {
                if (!e.Once && src.Active() == e.P.Id && !Ask("此入口正在使用，停止可能断网。确定要停止吗？"))
                    return;
                e.Stop();
                e.P.Enabled = false;
            }
            else
            {
                if (!StartWithRepair(e, false))
                    return;
                e.P.Enabled = true;
            }

            local.Save();
            Go(0);
        }

        void Measure()
        {
            if (E.Measuring || E.Once)
                throw new Hint("正在测速，请等待本轮完成。");
            if (!Ask("将逐个测试 " + E.Candidates().Count + " 个节点，预计最多下载 " + E.P.Settings.MB * E.Candidates().Count + " MB 测试数据，另有连接开销。继续吗？"))
                return;
            if (StartWithRepair(E, true))
                Go(0);
        }

        string SubName(string id) => src.Subs().FirstOrDefault(x => x["Id"] == id)?.Get("Remarks") ?? "订阅未启用";
        void Manage()
        {
            showingPolicies = true;
            bool first = E == null;
            var found = src != null && src.Exists;
            Add(Box(S(Pair(T(first ? "1   找到 v2rayN" : "当前 v2rayN", 16, Ink, true), Btn(found ? "更换目录" : "选择程序", Browse, !found, "\uE8B7")), Pad(T(found ? src.Root : "选择电脑里的 v2rayN.exe，轻舟会自动读取可用订阅。", 13, Soft), 0, 7))));
            if (!found)
                return;
            if (first)
            {
                var subs = src.Subs();
                if (subs.Count == 0)
                {
                    Add(T("先在 v2rayN 添加并更新一个订阅，再回到这里刷新。"));
                    Add(Btn("刷新", () => Go(1)));
                    return;
                }

                var candidates = src.Orphans();
                if (candidates.Count > 0)
                    Add(Box(Pair(T("发现已有的轻舟入口。可从 v2rayN 恢复关联。"), Btn("重新绑定", Recover, true))));
                Setup(subs);
                return;
            }

            Add(Pair(T("我的策略", 17, Ink, true), Btn("新建策略", () =>
            {
                showingPolicies = false;
                body.Children.Clear();
                Add(Pair(T("新建策略", 22, Ink, true), Btn("返回", () => Go(1))));
                Setup(src.Subs());
            }, true, "\uE710")));
            foreach (var e in engines)
            {
                var p = e.P;
                int num = engines.IndexOf(e);
                if (!e.Running)
                {
                    try
                    {
                        e.InspectEntry();
                    }
                    catch (Exception ex)
                    {
                        // 读库失败不等于入口丢失，不提供重建或删除操作。
                        Add(Box(S(T(p.Name, 17, Ink, true), T(J.Error(ex), 13, Red))));
                        continue;
                    }
                }
                bool broken = !e.Running && e.EntryFailure != null;
                var warning = broken ? Pad(EntryWarning(e), 0, 10) : null;
                Add(Box(S(Pair(T(p.Name, 17, Ink, true), Pill(broken ? "入口异常" : e.Status, e.Running)), warning, Pad(T(SubName(p.Sub) + "    ·    " + e.Candidates().Count + " 个候选    ·    本机端口 " + p.Port + "    ·    每 " + p.Settings.Minutes + " 分钟测速", 13, Soft), 0, 9), Rule(), Pair(H(Btn(e.Running ? "停止" : "启动", () =>
                {
                    index = num;
                    Toggle();
                }, true), Pad(Btn("候选节点", () =>
                {
                    index = num;
                    Go(2);
                }), 8), Pad(Btn("设置", () =>
                {
                    index = num;
                    Go(4);
                }), 8)), H(Btn("改名", () => Rename(e)), Pad(Btn("删除", () => Delete(e), false, "", true), 8))))));
            }

            Add(T("启动策略后，还要在 v2rayN 选中同名入口。关闭窗口会保留正在运行的策略。", 13, Soft));
        }

        void Setup(List<Row> subs)
        {
            if (subs.Count == 0)
            {
                Add(T("请先在 v2rayN 启用订阅。"));
                return;
            }

            var select = Combo(subs.Select(s => s["Remarks"]));
            var name = Field("");
            name.MaxLength = 80;
            var info = T("", 13, Soft);
            var preset = Combo(new[] { "下载优先   ·   适合大文件与视频", "均衡   ·   适合日常浏览", "响应优先   ·   适合交互操作", "稳定优先   ·   适合长连接" });
            var create = Btn("创建策略", () =>
            {
                string sid = subs[select.SelectedIndex]["Id"];
                string label = name.Text.Trim();
                if (!Ask("将在所选订阅添加「" + label + "」本机入口，先备份配置。不会改变当前节点。确定创建？"))
                    return;
                var p = src.Create(sid, label, Options.Preset(preset.SelectedIndex), new List<string>());
                engines.Add(new Engine(src, p));
                local.Root = src.Root;
                local.Policies.Add(p);
                local.Save();
                index = engines.Count - 1;
                Go(0, "创建成功。启动策略后，在 v2rayN 切换一次订阅标签即可查找新入口。");
            }, true, "\uE710");
            Action fill = () =>
            {
                var sub = subs[select.SelectedIndex];
                name.Text = sub["Remarks"] + " - 智能优选";
                var list = Node.Read(src.Rows(sub["Id"]));
                int k = list.Count(n => n.Skip == null);
                info.Text = k == 0 ? "没有可用节点。请在 v2rayN 更新订阅，或试试其他订阅。" : k + " 个兼容节点。每小时一轮，每轮最多下载 " + (2 * k) + " MB 测试数据。";
                create.IsEnabled = k > 0;
            };
            select.SelectionChanged += (s, a) => Safe(fill);
            fill();
            Add(Box(S(T(E == null ? "2   选择订阅" : "选择订阅", 16, Ink, true), Pad(select, 0, 12), Pad(info, 0, 8))));
            Add(Box(S(T(E == null ? "3   创建智能优选" : "策略偏好", 16, Ink, true), Pad(Cols(new double[] { -1, -1 }, Pad(S(T("名称", 13, Soft), Pad(name, 0, 7)), 0, 0, 7), Pad(S(T("使用偏好", 13, Soft), Pad(preset, 0, 7)), 7)), 0, 13), Rule(), Pair(T("只创建入口。何时启动，由你决定。", 13, Soft), create))));
        }

        void Browse()
        {
            if (engines.Any(x => x.Running))
                throw new Hint("请先停用所有策略，再更换目录。");
            var dlg = new OpenFileDialog
            {
                Filter = "v2rayN 程序|v2rayN.exe",
                Title = "选择 v2rayN.exe"
            };
            if (dlg.ShowDialog() != true)
                return;
            var s = new Source(IO.GetDirectoryName(dlg.FileName));
            string v = s.Check();
            if (local.Policies.Count != 0)
            {
                using (var db = new Db(s.Database))
                {
                    foreach (var p in local.Policies)
                    {
                        try
                        {
                            s.Entry(p, db);
                        }
                        catch (MissingEntry) when (string.Equals(s.Root, local.Root, StringComparison.OrdinalIgnoreCase))
                        {
                            // 同一目录内丢失的入口，可在策略管理中单独修复。
                        }
                    }
                }
            }

            src = s;
            local.Root = src.Root;
            local.Save();
            engines.Clear();
            foreach (var p in local.Policies)
                engines.Add(new Engine(src, p));
            index = 0;
            Go(1, "已识别 " + v);
        }

        void Recover()
        {
            if (src == null)
                throw new Hint("请先选择原 v2rayN 目录。");
            if (E != null && !E.Running)
            {
                E.InspectEntry();
                if (E.EntryFailure is MissingEntry)
                {
                    RepairEntry(E);
                    return;
                }
                if (E.EntryFailure != null)
                    throw E.EntryFailure;
            }
            int count = 0;
            foreach (var r in src.Orphans().Where(r => !local.Policies.Any(p => p.Id == r["IndexId"])))
            {
                var p = new Policy
                {
                    Id = r["IndexId"],
                    Sub = r["Subid"],
                    Owner = r["Username"],
                    Name = r["Remarks"],
                    Port = r.Int("Port")
                };
                using (var db = new Db(src.Database))
                    src.Entry(p, db);
                local.Policies.Add(p);
                engines.Add(new Engine(src, p));
                count++;
            }

            if (count == 0)
            {
                Go(1, "没有待绑定的入口。若某个入口已删除，请在对应策略下点「修复入口」。");
                return;
            }
            local.Root = src.Root;
            local.Save();
            Go(1, "已重新关联 " + count + " 个入口，保持停用。可导入偏好恢复参数。");
        }

        void Rename(Engine e)
        {
            if (e.Running)
                throw new Hint("请先停止这个策略再改名。");
            showingPolicies = false;
            body.Children.Clear();
            var name = Field(e.P.Name);
            name.MaxLength = 80;
            Add(T("修改策略名称", 22, Ink, true));
            Add(Box(S(name, Pad(H(Btn("保存", () =>
            {
                src.Change(e.P, "rename", name.Text.Trim());
                e.P.Name = name.Text.Trim();
                local.Save();
                Go(1, "名称已更新。");
            }, true), Pad(Btn("取消", () => Go(1)), 10)), 0, 16))));
        }

        void Delete(Engine e)
        {
            if (e.Running)
                throw new Hint("请先停止此策略，再删除。");
            e.InspectEntry();
            bool localOnly = e.EntryFailure != null;
            if (src.Active() == e.P.Id)
                throw new Hint("请先在 v2rayN 切到其他节点，再删除这个策略。");
            string prompt = localOnly
                ? "入口已丢失或不匹配。只移除「" + e.P.Name + "」的轻舟设置和历史？v2rayN 中的所有记录都会保留。"
                : "删除「" + e.P.Name + "」及它的本地记录？会先备份 v2rayN 配置，保留其他所有节点。";
            if (!Ask(prompt))
                return;
            if (localOnly)
            {
                if (src.Active() == e.P.Id)
                    throw new Hint("当前入口正在使用，已取消移除。");
                e.InspectEntry();
                if (e.EntryFailure == null)
                    throw new Hint("入口已恢复，已取消移除。请重新检查。");
            }
            else
                src.Change(e.P, "delete", e.P.Name);

            int position = local.Policies.IndexOf(e.P);
            local.Policies.RemoveAt(position);
            try
            {
                local.Save();
            }
            catch
            {
                local.Policies.Insert(position, e.P);
                throw;
            }
            engines.Remove(e);
            index = 0;
            if (File.Exists(e.FileName))
                File.Delete(e.FileName);
            Go(1, localOnly ? "已移除本地策略，v2rayN 配置未改动。" : "该策略的入口已删除。");
        }

        void Ranking()
        {
            var h = E.H;
            var o = E.P.Settings;
            var now = DateTime.Now;
            double top = h.Max(E.Candidates(), o, now);
            var excluded = E.Excluded;
            Func<Node, double> score = n => h.Get(n.Key).Score(now, o, top);
            var rows = E.All.OrderBy(n => n.Skip != null ? 3 : excluded.Contains(n.Key) ? 2 : 0).ThenByDescending(score).ToList();
            Add(Pair(T("评分权重     下载 " + o.Rate + "%   ·   响应 " + o.Delay + "%   ·   稳定 " + o.Steady + "%", 13, Soft), Btn("立即测速", Measure, true)));
            if (E.Running)
                Add(T("测速中或运行中可查看详情。要调整候选，请先停止策略。", 12, Soft));
            if (E.Candidates().Count == 0)
                Add(T("没有参与优选的节点。请恢复候选，或检查订阅。", 13, Red));
            double[] widths =
            {
                -1,
                68,
                66,
                56,
                53,
                0
            };
            var table = S(Cols(widths, T("节点名称", 12, Soft), T("状态", 12, Soft), T("MB/s", 12, Soft), T("毫秒", 12, Soft), T("评分", 12, Soft), T("查看详情   ", 12, Soft)));
            foreach (var n in rows)
            {
                var m = h.Get(n.Key);
                bool off = excluded.Contains(n.Key);
                bool usable = m.Ready(now, o);
                string status = n.Skip != null ? "跳过" : off ? "已排除" : !E.Running ? "未运行" : m.Down ? "故障" : !usable ? "待测" : h.Pick == n.Key ? "优选" : m.Fails > 0 ? "复核" : "可用";
                var a = T(n.Name, 13, Ink, h.Pick == n.Key);
                a.ToolTip = n.Skip ?? n.Name;
                var mark = T(status, 12, status == "优选" ? Green : status == "故障" ? Red : Soft, true);
                table.Children.Add(Pad(Cols(widths, Pad(a, 0, 0, 6), mark, T(Num(m.Speed(), "0.00"), 13), T(Num(m.Delay()), 13), T(off ? "—" : Num(score(n), "0.0"), 13, Green, true), Btn("详情", () => Detail(n))), 0, 10));
            }

            Add(Box(table));
        }

        void Detail(Node n)
        {
            lock (E.Gate)
            {
                ShowDetail(n);
            }
        }

        void ShowDetail(Node n)
        {
            var m = E.H.Get(n.Key);
            bool off = E.Excluded.Contains(n.Key);
            filterKey = n.Key;
            page = 6;
            scroll.ScrollToTop();
            body.Children.Clear();
            Add(Pair(T(n.Name, 20, Ink, true), Btn("返回排名", () => Go(2))));
            if (n.Skip != null)
            {
                Add(T(n.Skip, 14, Red));
                return;
            }

            var btn = Btn(off ? "恢复候选" : "排除此节点", () =>
            {
                if (E.Running)
                    throw new Hint("请先停止策略。");
                if (!off && E.Candidates().Count <= 1)
                    throw new Hint("请至少保留一个候选节点。");
                if (off)
                    E.P.Excluded.Remove(n.Key);
                else
                    E.P.Excluded.Add(n.Key);
                local.Save();
                Go(2, off ? "已重新加入候选。" : "已排除。原订阅不受影响。");
            });
            btn.IsEnabled = !E.Running;
            Add(Box(S(Pair(T("最近 " + m.Pings.Count + " 次健康检查", 16, Ink, true), btn), Pad(T("平均响应 " + Num(m.Delay()) + " ms    波动 " + m.Jitter().ToString("0") + " ms    稳定评分 " + Num(m.Stability()) + "    连续失败 " + m.Fails), 0, 14), Pad(T("最近下载样本（MB/s）   " + (m.Rates.Any() ? string.Join("   /   ", m.Rates.Select(v => v.ToString("0.00"))) : "暂无"), 13, Soft), 0, 10), Pad(T("综合评分会比较候选间的下载速度、响应时间和健康检查结果。测速失败记为 0，保留近 3 次下载和 8 次健康样本。", 13, Soft), 0, 10))));
            Add(T("节点历史", 16, Ink, true));
            Events(E.H.Events.ToArray().Where(v => v.Key == n.Key));
        }

        int logPage;
        void Logs()
        {
            var kinds = new[]
            {
                "全部",
                "测速",
                "选路",
                "故障",
                "恢复",
                "同步",
                "汇总",
                "异常"
            };
            var c = Combo(kinds, logFilter);
            c.Width = 140;
            c.SelectionChanged += (s, a) =>
            {
                logFilter = c.SelectedIndex;
                logPage = 0;
                Render();
            };
            var q = E.H.Events.Where(v => logFilter == 0 || v.Kind == kinds[logFilter]).ToList();
            int max = Math.Max(1, (q.Count + 39) / 40);
            logPage = Math.Min(max - 1, logPage);
            Add(Pair(H(c, Pad(T("累计下载 " + (E.H.Bytes / 1e6).ToString("0.0") + " MB", 13, Soft), 12)), H(Btn("上一页", () =>
            {
                logPage = Math.Max(0, logPage - 1);
                Render();
            }), Pad(T((logPage + 1) + " / " + max, 13, Soft), 9, 0, 9), Btn("下一页", () =>
            {
                logPage = Math.Min(max - 1, logPage + 1);
                Render();
            }))));
            Events(q.Skip(logPage * 40).Take(40));
        }

        void Events(IEnumerable<Event> list)
        {
            if (!list.Any())
            {
                Add(Box(T("暂无记录。启动或测速后会在这里显示。", 14, Soft)));
                return;
            }

            var group = S();
            foreach (var v in list)
                group.Children.Add(Pad(Cols(new double[] { 116, 61, -1 }, T(When(v.Time), 12, Soft), Pill(v.Kind, v.Kind == "选路" || v.Kind == "恢复"), T(v.Text + (v.Bytes > 0 ? "   ·   " + (v.Bytes / 1e6).ToString("0.00") + " MB" : ""), 13)), 0, 5, 0, 6));
            Add(Box(group));
        }

        void Advanced()
        {
            var o = E.P.Settings;
            var props = typeof(Options).GetFields();
            var fields = new Dictionary<string, TextBox>();
            foreach (var f in props)
            {
                var t = Field(f.GetValue(o).ToString());
                t.Width = 70;
                t.MaxLength = 4;
                fields[f.Name] = t;
            }

            Action<Options> apply = v =>
            {
                foreach (var f in props)
                    fields[f.Name].Text = f.GetValue(v).ToString();
            };
            var pick = Combo(new[] { "选择一套推荐参数", "下载优先", "均衡", "响应优先", "稳定优先" });
            pick.SelectionChanged += (s, a) =>
            {
                if (pick.SelectedIndex > 0)
                    apply(Options.Preset(pick.SelectedIndex - 1));
            };
            var reset = Btn("恢复默认", () =>
            {
                apply(new Options());
                pick.SelectedIndex = 0;
            });
            var save = Btn("保存设置", () =>
            {
                var option = new Options();
                foreach (var f in props)
                {
                    if (!int.TryParse(fields[f.Name].Text, out int v))
                        throw new Hint("请填写完整的整数。");
                    f.SetValue(option, v);
                }

                option.Validate();
                if (!Ask("每轮最多下载 " + option.MB * E.Candidates().Count + " MB，按全天运行估算每 30 天约 " + option.Estimate(E.Candidates().Count).ToString("0.0") + " GB，另有连接开销。保存吗？"))
                    return;
                Apply(option);
                Go(4, "已保存。新的计划从上次完成时间起算。");
            }, true);
            save.IsEnabled = !E.Running;
            Add(Pair(pick, Pad(H(reset, Pad(save, 8)), 15)));
            if (E.Running)
                Add(T("策略运行时设置锁定。请先停止策略再调整。", 13, Red));
            FrameworkElement Opt(string field, string label, string hint) => Pad(Pair(S(T(label, 13, Ink, true), T(hint, 12, Soft)), fields[field]), 0, 14, 10, 2);
            UIElement Grid2(UIElement a, UIElement b) => Cols(new double[] { -1, 14, -1 }, a, null, b);
            Add(Box(S(T("测速与流量", 16, Ink, true), Grid2(Opt("Minutes", "测速间隔", "15–1440 分钟"), Opt("MB", "每个节点的下载量", "1–10 MB")), Pad(T("保存前会估算流量。当前设置下，每 30 天测速约下载 " + o.Estimate(E.Candidates().Count).ToString("0.0") + " GB。", 12, Soft), 0, 12))));
            Add(Box(S(T("评分偏好   ·   三项相加为 100", 16, Ink, true), Cols(new double[] { -1, -1, -1 }, Opt("Rate", "速度", "下载吞吐量"), Opt("Delay", "响应", "延迟越低越好"), Opt("Steady", "稳定", "成功率与波动")))));
            Add(Box(S(T("故障恢复与切换", 16, Ink, true), Grid2(Opt("Seconds", "健康检查", "8–180 秒"), Opt("Bad", "连续失败后停用", "1–8 次")), Grid2(Opt("Good", "连续成功后恢复", "1–8 次"), Opt("Gain", "最小评分提升", "0–100 %")), Grid2(Opt("Hold", "两次改选至少相隔", "0–7200 秒"), Pad(T("故障改选不受时间和分数门槛限制。", 12, Soft), 0, 13)))));
        }

        void Apply(Options o)
        {
            if (E.Running)
                throw new Hint("请先停止此策略。");
            o.Validate();
            E.P.Settings = o;
            E.H.Next = E.H.Last.Year > 2000 ? E.H.Last.AddMinutes(o.Minutes) : DateTime.MinValue;
            E.Save();
            local.Save();
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string AppKey = "Qingzhou.SmartRouter";
        static string Command => "\"" + Forms.Application.ExecutablePath + "\" --tray";

        static string Auto()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k?.GetValue(AppKey) as string;
        }

        void Startup()
        {
            if (Auto() != null && Auto() != Command)
                throw new Hint("其他目录的轻舟已设置自启动，请先在原程序关闭。");
            bool enable = Auto() != Command;
            if (!Ask(enable ? "允许轻舟在本用户登录时启动并放入托盘？上次仍在运行的策略会自动启动。" : "确认取消登录自启动？"))
                return;
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enable)
                    k.SetValue(AppKey, Command);
                else
                    k.DeleteValue(AppKey, false);
            }

            Go(5);
        }

        void Tools()
        {
            void Item(string label, string detail, params Button[] buttons)
            {
                Add(Box(Pair(Pad(S(T(label, 15, Ink, true), Pad(T(detail, 12, Soft), 0, 5)), 0, 0, 10), H(buttons.Select(v => Pad(v, 8)).ToArray())), White, 15));
            }

            Item("环境诊断", src?.Root ?? "还未找到 v2rayN。", Btn("选择程序", Browse), Btn("检查环境", Diagnose, true));
            Item("登录时启动", Auto() == Command ? "已开启。登录后在托盘运行。" : "未开启。默认仅在你打开时运行。", Btn(Auto() == Command ? "关闭自启动" : "开启自启动", Startup));
            if (src != null)
                Item("v2rayN 配置保护", "创建、修复、改名、删除前自动备份。备份含私密信息，请勿发送。", Btn("恢复说明", RestoreInfo), Btn("立即备份", () => Note("已校验备份，位置为 " + src.Backup())));
            if (E != null)
            {
                Item("迁移选路偏好", "仅传输当前策略的参数。不会导出节点、订阅和账号。", Btn("导入", Import), Btn("导出", Export));
                Item("本机策略备份", "在本机保留参数和排除列表。恢复不会重写 v2rayN 数据库。", Btn("备份", () => Snapshot(false)), Btn("恢复", () => Snapshot(true)));
                Item("排查问题", "日志仅保留时间、事件类别和测速字节数。", Btn("导出脱敏日志", ExportLog));
            }

            if (src != null)
                Item("已有入口", "找回现有入口，或修复当前策略丢失的入口。", Btn("重新绑定", Recover));
        }

        void Diagnose()
        {
            if (src == null)
                throw new Hint("请先选择 v2rayN.exe。");
            var info = src.Check();
            var rows = src.Subs();
            if (E != null)
            {
                using (var db = new Db(src.Database))
                    src.Entry(E.P, db);
                if (!E.Running)
                    using (var t = new Relay(E.P.Port))
                    {
                    }

                info += "\n本机入口正常。兼容候选 " + E.Candidates().Count + " 个。";
            }

            Note(info + "\n已启用 " + rows.Count + " 个订阅。检查未修改代理。");
        }

        void RestoreInfo()
        {
            if (Ask("只想撤销一个入口？先切到其他节点，停止后在策略管理中删除它。\n\n完整恢复会覆盖备份后的更改。请退出 v2rayN 及轻舟，再将备份内两个文件放回 guiConfigs。现在打开备份目录？"))
            {
                Directory.CreateDirectory(src.BackupDir);
                Process.Start("explorer.exe", "\"" + src.BackupDir + "\"");
            }
        }

        string SnapName => IO.Combine(Local.Dir, "backup-" + J.Hash(E.P.Id).Substring(0, 20) + ".json");

        void Snapshot(bool restore)
        {
            if (!restore)
            {
                if (File.Exists(SnapName) && !Ask("覆盖这个策略上一次的本机备份？"))
                    return;
                J.Save(SnapName, E.P);
                Note("已备份当前策略参数和排除列表。");
                return;
            }

            if (!File.Exists(SnapName))
                throw new Hint("暂无本机备份，请先点击备份。");
            if (!Ask("恢复本机备份的参数与排除列表？"))
                return;
            var p = J.Parse<Policy>(File.ReadAllText(SnapName));
            if (p.Id != E.P.Id || p.Excluded == null)
                throw new Hint("备份与当前入口不匹配。");
            Apply(p.Settings);
            E.P.Excluded = p.Excluded;
            local.Save();
            Note("参数与排除列表已恢复。");
        }

        void Import()
        {
            var dlg = new OpenFileDialog
            {
                Filter = "选路偏好|*.json"
            };
            if (dlg.ShowDialog() != true)
                return;
            var o = Portable.Open(dlg.FileName);
            if (!Ask("要把当前策略改为每 " + o.Minutes + " 分钟测速、每个节点 " + o.MB + " MB 吗？预计每 30 天下载 " + o.Estimate(E.Candidates().Count).ToString("0.0") + " GB，另有协议开销。"))
                return;
            Apply(o);
            Note("已导入。可在高级设置中查看。");
        }

        void Export()
        {
            var dlg = new SaveFileDialog
            {
                Filter = "选路偏好|*.json",
                FileName = "轻舟偏好.json"
            };
            if (dlg.ShowDialog() != true)
                return;
            J.Save(dlg.FileName, new Portable { Settings = E.P.Settings });
            Note("偏好已导出。新电脑创建策略后即可导入。");
        }

        void ExportLog()
        {
            var dlg = new SaveFileDialog
            {
                Filter = "文本|*.txt",
                FileName = "轻舟诊断.txt"
            };
            if (dlg.ShowDialog() != true)
                return;
            lock (E.Gate)
                File.WriteAllLines(dlg.FileName, E.H.Events.Select(x => x.Time.ToString("s") + "   " + x.Kind + "   " + x.Bytes + " B"), Encoding.UTF8);
            Note("已导出脱敏事件记录。");
        }
    }

    class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            using (var one = new Mutex(true, @"Local\Qingzhou_1", out var first))
            {
                if (!first)
                {
                    if (EventWaitHandle.TryOpenExisting(@"Local\Qingzhou_Show_1", out var wake))
                    {
                        using (wake)
                            wake.Set();
                    }

                    return;
                }

                try
                {
                    var app = new Application();
                    app.DispatcherUnhandledException += (s, e) =>
                    {
                        e.Handled = true;
                        MessageBox.Show(J.Error(e.Exception), "轻舟");
                    };
                    using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Qingzhou_Show_1"))
                    {
                        var w = new Desk(Local.Load());
                        app.MainWindow = w;
                        var waiter = ThreadPool.RegisterWaitForSingleObject(signal, (o, t) => app.Dispatcher.BeginInvoke((Action)w.Bring), null, -1, false);
                        if (!args.Contains("--tray"))
                            w.Show();
                        app.Run();
                        waiter.Unregister(null);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(J.Error(ex), "轻舟");
                }
            }
        }
    }
}
