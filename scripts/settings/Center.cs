// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;

namespace Stellae.Settings
{
    internal sealed partial class Center
    {
        internal readonly Window Window;
        private readonly Platform platform;
        private readonly StackPanel body, actions, navigation;
        private readonly TextBlock status;
        private readonly RadioButton[] pages = new RadioButton[5];
        private readonly string[] titles, intros;
        private readonly string language;
        private bool busy, dirty;
        private string appearanceTab = "Themes";
        private int page = -1;
        private static readonly string[] Routes = { "/input", "/appearance", "/modules", "/dict", "/tools", "/fonts", "/font-library" };

        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Length >= 2 && args[0] == "/compile-packs")
                return PackCompiler.Run(args);
            var route = args.Length == 0 ? 0 : Array.IndexOf(Routes, args[0].ToLowerInvariant());
            try
            {
                if (args.Length == 1 && (args[0] == "/choose-extras" || args[0] == "/choose-fonts"))
                    return SelectExtras(args[0] == "/choose-extras");
                if (args.Length == 3 && args[0] == "/apply-extras")
                    return ApplyExtras(new Platform(), args[1], args[2]);
                if (args.Length > 1 || route < 0) return 2;
                var app = new Application();
                var center = new Center(new Platform());
                center.Window.Loaded += delegate { center.Navigate(route); };
                return app.Run(center.Window);
            }
            catch (Exception e)
            {
                MessageBox.Show(e.GetBaseException().Message, "Stellae", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }

        internal Center(Platform platform)
        {
            this.platform = platform;
            language = platform.Read().Language;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Center.xaml"))
                Window = (Window)XamlReader.Load(stream);
            var area = SystemParameters.WorkArea;
            Window.MinWidth = Math.Min(Window.MinWidth, area.Width);
            Window.MinHeight = Math.Min(Window.MinHeight, area.Height);
            Window.Width = Math.Min(Window.Width, area.Width);
            Window.Height = Math.Min(Window.Height, area.Height);
            Window.Title = T("墨芯设置中心", "墨芯設定中心", "Stellae Settings");
            Window.SourceInitialized += TrackFocus;
            Window.Closing += (s, e) => {
                e.Cancel = busy || !CanDiscard();
                if (!e.Cancel && Window.IsActive) ReturnFocus();
            };
            AutomationProperties.SetAutomationId(Window, "StellaeSettings");
            body = Find<StackPanel>("Body");
            actions = Find<StackPanel>("Actions");
            navigation = Find<StackPanel>("Navigation");
            status = Find<TextBlock>("Status");
            Find<TextBlock>("Brand").Text = T("墨芯", "墨芯", "Stellae");
            Find<TextBlock>("BrandNote").Text = T("设置中心", "設定中心", "Settings");
            Find<TextBlock>("Version").Text = "Stellae " + Platform.BundleVersion();
            titles = new[] {
                T("输入偏好", "輸入偏好", "Input preferences"),
                T("外观与字体", "外觀與字型", "Appearance"),
                T("词库扩展", "詞庫擴充", "Dictionary packs"),
                T("个人词典", "個人詞典", "User dictionaries"),
                T("方案与维护", "方案與維護", "Tools")
            };
            intros = new[] {
                T("分别选择 Windows 分组和默认输出.", "分別選擇 Windows 分組和預設輸出.", "Choose the Windows language and default output independently."),
                T("选择主题预览候选窗. 可单独调整候选、序号和注释的字体.", "選擇主題預覽候選窗. 可分別調整候選、序號和註釋的字型.", "Preview a theme or fine-tune fonts for candidates, labels and comments."),
                T("勾选要安装的词库, 取消勾选可卸载.", "勾選要安裝的詞庫, 取消勾選可移除.", "Check a pack to install it or clear the checkbox to remove it."),
                T("导入、导出学过的词, 或从快照恢复词典.", "匯入、匯出學過的詞, 或從快照還原詞典.", "Import or export learned words, or restore a snapshot."),
                T("选择输入方案、切换用户文件夹或重新部署.", "選擇輸入方案、切換使用者資料夾或重新部署.", "Choose schemes, change the user folder or redeploy.")
            };
            var icons = new[] { "\uE765", "\uE790", "\uE8F1", "\uE736", "\uE713" };
            for (int i = 0; i < pages.Length; ++i)
            {
                int index = i;
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(new TextBlock { Text = icons[i], FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 16,
                                                 Width = 29, VerticalAlignment = VerticalAlignment.Center });
                row.Children.Add(new TextBlock { Text = titles[i], VerticalAlignment = VerticalAlignment.Center });
                var item = new RadioButton { Style = StyleOf("Nav"), GroupName = "nav", Content = row };
                Identify(item, "Nav" + i, titles[i]);
                item.Checked += delegate { SelectPage(index); };
                navigation.Children.Add(pages[i] = item);
            }
        }

        private string T(string sc, string tc, string en) { return language == "chs" ? sc : language == "cht" ? tc : en; }
        private IntPtr previousWindow;

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

        private void TrackFocus(object sender, EventArgs args)
        {
            previousWindow = GetForegroundWindow();
            var source = (HwndSource)PresentationSource.FromVisual(Window);
            source.AddHook(delegate(IntPtr hwnd, int msg, IntPtr wParam, IntPtr other, ref bool handled) {
                const int WM_ACTIVATE = 0x0006, GA_ROOTOWNER = 3;
                if (msg == WM_ACTIVATE && (wParam.ToInt64() & 0xffff) != 0 && other != IntPtr.Zero &&
                    GetAncestor(other, GA_ROOTOWNER) != hwnd)
                    previousWindow = other;
                return IntPtr.Zero;
            });
        }

        // The language bar needs a live document window when it builds its next menu.
        // Hand off focus while Settings still owns it, before WPF tears down TSF.
        private void ReturnFocus()
        {
            var target = previousWindow;
            if (target != IntPtr.Zero && IsWindowVisible(target) && IsWindowEnabled(target) && !IsIconic(target))
                SetForegroundWindow(target);
        }

        private TElement Find<TElement>(string name) where TElement : class { return (TElement)Window.FindName(name); }
        private Style StyleOf(string name) { return (Style)Window.FindResource(name); }
        private static Brush ColorBrush(string hex) { return (Brush)new BrushConverter().ConvertFromString(hex); }

        private static void Identify(DependencyObject element, string id, string label)
        {
            AutomationProperties.SetAutomationId(element, id);
            AutomationProperties.SetName(element, label);
        }

        private static TextBlock Text(string text, int size = 14, string color = "#172839", bool bold = false)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = ColorBrush(color),
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center };
        }

        private static TextBlock Note(string text, int top = 6)
        {
            var result = Text(text, 13, "#556D7E");
            result.Margin = new Thickness(0, top, 0, 0);
            return result;
        }

        private static StackPanel Description(string title, string detail)
        {
            var result = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            result.Children.Add(Text(title, 15, "#172839", true));
            if (!String.IsNullOrEmpty(detail)) result.Children.Add(Note(detail, 4));
            return result;
        }

        private static DockPanel Row(UIElement main, FrameworkElement end)
        {
            var row = new DockPanel { LastChildFill = true };
            end.VerticalAlignment = VerticalAlignment.Center;
            end.Margin = new Thickness(15, 0, 0, 0);
            DockPanel.SetDock(end, Dock.Right);
            row.Children.Add(end);
            row.Children.Add(main);
            return row;
        }

        private StackPanel Card(int vertical = 17, int gap = 13)
        {
            var panel = new StackPanel();
            body.Children.Add(new Border {
                Background = Brushes.White, BorderBrush = ColorBrush("#DCE5EC"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11), Child = panel, Padding = new Thickness(20, vertical, 20, vertical),
                Margin = new Thickness(0, 0, 0, gap)
            });
            return panel;
        }

        private Button Button(string id, string label, Action click, bool primary = false)
        {
            var button = new Button { Content = label };
            if (primary) button.Style = StyleOf("Primary");
            Identify(button, id, label);
            button.Click += delegate { click(); };
            return button;
        }

        private Button Footer(string id, string label, Action click, bool primary = false)
        {
            var button = Button(id, label, click, primary);
            button.Margin = new Thickness(9, 0, 0, 0);
            actions.Children.Add(button);
            return button;
        }

        private RadioButton Choice(string group, string id, string caption)
        {
            return new RadioButton {
                Style = StyleOf("Choice"), GroupName = group, Tag = id,
                Content = new TextBlock { Text = caption, HorizontalAlignment = HorizontalAlignment.Center }
            };
        }

        private UniformGrid Options(string group, string[] ids, string[] labels, string selected, Action<string> choose)
        {
            var panel = new UniformGrid { Rows = 1, Columns = ids.Length, Margin = new Thickness(-3, 12, -3, 0) };
            for (int i = 0; i < ids.Length; i++)
            {
                var item = Choice(group, ids[i], labels[i]);
                Identify(item, group + ids[i], labels[i]);
                item.IsChecked = selected == ids[i];
                item.Checked += delegate { choose((string)item.Tag); };
                panel.Children.Add(item);
            }
            return panel;
        }

        private void Report(string text, bool error = false)
        {
            status.Foreground = ColorBrush(error ? "#A1392D" : "#415F76");
            status.Text = text;
        }

        private bool Confirm(string message)
        {
            return MessageBox.Show(Window, message, Window.Title, MessageBoxButton.OKCancel,
                MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK;
        }

        private bool CanDiscard()
        {
            return !dirty || Confirm(T("有未应用的更改. 放弃这些更改?", "有尚未套用的變更. 放棄這些變更?", "Discard unapplied changes?"));
        }

        private void Working(bool active)
        {
            busy = active;
            navigation.IsEnabled = body.IsEnabled = actions.IsEnabled = !active;
            Find<ProgressBar>("Progress").Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void Work(string message, Func<Task> action)
        {
            if (busy) return;
            Working(true);
            Report(message);
            try { await action(); }
            catch (PackException ex) { PackFailure(ex); }
            catch (InvalidDataException) { PackFailure(new PackException(PackError.Invalid)); }
            catch (Exception ex)
            {
                Report(T("操作未完成. ", "操作未完成. ", "Could not complete the operation. ") + ex.GetBaseException().Message, true);
            }
            finally { Working(false); }
        }

        internal void Navigate(int index)
        {
            if (index == 5 || index == 6)
            {
                appearanceTab = index == 5 ? "Fonts" : "Library";
                if (page == 1) { LoadPage(); return; }
                index = 1;
            }
            pages[index].IsChecked = true;
        }
        private void SelectPage(int index)
        {
            if (index == page) return;
            if (busy || !CanDiscard()) { if (page >= 0) Navigate(page); return; }
            if (index != 1) appearanceTab = "Themes";
            page = index;
            LoadPage();
        }

        private void LoadPage()
        {
            Work(T("正在读取设置...", "正在讀取設定...", "Reading settings..."), LoadContent);
        }

        private async Task LoadContent()
        {
            dirty = false;
            body.Children.Clear();
            actions.Children.Clear();
            Find<ScrollViewer>("Scroller").ScrollToTop();
            Find<TextBlock>("PageTitle").Text = titles[page];
            Find<TextBlock>("Intro").Text = intros[page];
            Report("");
            switch (page)
            {
                case 0: await InputPage(); break;
                case 1:
                    UniformGrid switcher = null;
                    var tabs = new[] { "Themes", "Fonts", "Library" };
                    switcher = Options("Appearance", tabs,
                        new[] { T("主题与配色", "主題與配色", "Themes and colors"),
                                T("分组字体", "分組字型", "Script fonts"),
                                T("字体管理", "字型管理", "Font library") },
                        appearanceTab, tab => {
                            if (appearanceTab == tab) return;
                            if (!CanDiscard())
                            {
                                ((RadioButton)switcher.Children[Array.IndexOf(tabs, appearanceTab)]).IsChecked = true;
                                return;
                            }
                            appearanceTab = tab;
                            LoadPage();
                        });
                    switcher.Margin = new Thickness(-3, 0, -3, 8);
                    body.Children.Add(switcher);
                    if (appearanceTab == "Fonts") await ScriptFontsPage();
                    else if (appearanceTab == "Library") await FontLibraryPage();
                    else await AppearancePage();
                    break;
                case 2: PacksPage(); break;
                case 3: await DictionaryPage(); break;
                case 4: ToolsPage(); break;
            }
        }

        private Task<Result> Run(string tool, params string[] args) { return Task.Run(() => platform.Run(tool, args)); }
        private async Task<Result> Deployer(params string[] args)
        {
            var result = await Run(Platform.Deployer, args);
            if (result.Exit != 0) throw new InvalidOperationException(T("请检查文件或关闭其他部署窗口后重试.",
                "請檢查檔案或關閉其他部署視窗後重試.", "Check the file or close other deployment windows and try again."));
            return result;
        }
    }
}
