// SPDX-License-Identifier: GPL-3.0-only
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Stellae.Settings
{
    internal sealed partial class Center
    {
        private string fontArchive;
        private FontAsset requestedInstall;

        private string FontUse(string id)
        {
            switch (id)
            {
                case "cjk": return T("候选字形", "候選字形", "CJK glyphs");
                case "roman": return T("拉丁字母", "拉丁字母", "Latin letters");
                case "math-symbols": return T("希腊字母和公式", "希臘字母和數學", "Greek and math");
                case "source-han-sans": return T("思源黑体", "思源黑體", "CJK sans serif");
                case "source-han-serif": return T("思源宋体", "思源宋體", "CJK serif");
                case "sarasa-fixed": return T("更纱等距", "更紗等距", "CJK monospace");
                case "lxgw-wenkai": return T("霞鹜文楷 GB", "霞鶩文楷 GB", "Reading");
                case "inconsolata": return T("西文等宽", "西文等寬", "Latin monospace");
                default: return T("西文无衬线", "西文無襯線", "Latin sans serif");
            }
        }

        private CheckBox Option(string id, string label)
        {
            var check = new CheckBox { Content = label, FontWeight = FontWeights.SemiBold, FontSize = 14,
                VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(7, 0, 0, 0) };
            Identify(check, id, label);
            return check;
        }

        private StackPanel Section(string title)
        {
            var panel = Card(10, 10);
            var heading = Text(title, 13, "#126D78", true);
            heading.Margin = new Thickness(0, 0, 0, 4);
            panel.Children.Add(heading);
            return panel;
        }

        private void AddFontLine(StackPanel panel, FontAsset font, CheckBox check, TextBlock state)
        {
            var row = new Grid { MinHeight = 34 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(27, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(29, GridUnitType.Star) });
            var role = Text(FontUse(font.Id), 13, "#51687C");
            state.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(role, 1); Grid.SetColumn(state, 2);
            row.Children.Add(check); row.Children.Add(role); row.Children.Add(state);
            panel.Children.Add(row);
        }

        private string InstalledLabel(bool windows)
        {
            return T("已安装", "已安裝", "Installed") + (windows ? " (Windows)" : "");
        }

        private string RemovalPrompt(FontAsset.UserFile[] files)
        {
            var lines = files.GroupBy(file => file.Font).Select(group => {
                var styles = group.Where(file => !file.Managed).Select(file => file.Style).OrderBy(s => s).ToArray();
                return group.Key.Family + (styles.Length == 0 ? "" : " (Windows) - " + String.Join(", ", styles));
            });
            string question = T("从当前 Windows 账户卸载以下字体?", "從目前 Windows 帳戶移除下列字型?",
                "Remove these fonts from your Windows account?");
            string warning = files.Any(file => !file.Managed) ? T(
                "标有 (Windows) 的字体并非由墨芯安装. 卸载会影响其他应用. 墨芯只能重新安装包内提供的样式.",
                "標有 (Windows) 的字型並非由墨芯安裝. 移除會影響其他應用程式. 墨芯只能重新安裝套件內提供的樣式.",
                "Fonts marked (Windows) were installed outside Stellae. Removal affects other apps. Stellae can reinstall only the bundled styles.") :
                T("卸载会影响使用这些字体的其他应用.", "移除會影響使用這些字型的其他應用程式.",
                  "This affects other apps that use these fonts.");
            return question + "\n\n" + String.Join("\n", lines) + "\n\n" + warning;
        }

        private async Task FontLibraryPage()
        {
            var catalog = await Task.Run(() => new FontCatalog(null));
            ShowFontLibrary(catalog, Confirm);
        }

        private void ShowFontLibrary(FontCatalog catalog, Func<string, bool> confirm)
        {
            Find<TextBlock>("Intro").Text = T("勾选可安装, 取消勾选可卸载. (Windows) 表示通过其他方式安装的字体.",
                "勾選可安裝, 取消勾選可移除. (Windows) 表示透過其他方式安裝的字型.",
                "Check to install or uncheck to remove. (Windows) marks fonts installed outside Stellae.");
            if (fontArchive == null && File.Exists(FontAsset.LocalPack)) fontArchive = FontAsset.LocalPack;
            var byFont = catalog.Registrations;
            var changes = new Dictionary<FontAsset, bool>();
            Footer("BrowseFonts", T("打开字体包", "開啟字型包", "Open font ZIP"), () => {
                if (!CanDiscard()) return;
                var picker = new OpenFileDialog { Filter = "Stellae ZIP (*.zip)|*.zip", CheckFileExists = true };
                if (picker.ShowDialog(Window) != true) return;
                try { fontArchive = FontAsset.Open(picker.FileName); LoadPage(); }
                catch (Exception) { Report(T("请选择墨芯字体包 ZIP.", "請選擇墨芯字型包 ZIP.", "Choose a Stellae font pack ZIP."), true); }
            });
            var revert = Footer("RevertFontPack", T("撤销", "復原", "Revert"), LoadPage);
            var apply = Footer("ApplyFontPack", T("应用更改", "套用變更", "Apply changes"), () => {
                var removals = changes.Where(pair => !pair.Value).SelectMany(pair => byFont[pair.Key]).ToArray();
                if (removals.Length > 0 && !confirm(RemovalPrompt(removals))) return;
                Work(T("正在应用字体...", "正在套用字型...", "Applying font changes..."), async delegate {
                    previews = null;
                    bool released = await Task.Run(() => {
                        foreach (var item in changes.Where(p => p.Value)) item.Key.Install(fontArchive);
                        return FontAsset.Remove(removals);
                    });
                    await LoadContent();
                    Report(released ? T("已更新 Windows 字体", "已更新 Windows 字型", "Windows fonts updated") :
                        T("已注销字体. 部分文件仍在使用.", "已取消註冊. 部分檔案仍在使用.", "Fonts unregistered. Some files are still in use."));
                });
            }, true);
            apply.IsEnabled = revert.IsEnabled = false;
            foreach (bool core in new[] { true, false })
            {
                var panel = Section(core ? T("默认字体", "預設字型", "Default fonts") :
                    T("可选字体", "選用字型", "Optional fonts"));
                foreach (var font in FontAsset.All.Where(f => f.Core == core))
                {
                    FontAsset.UserFile[] registered;
                    bool removable = byFont.TryGetValue(font, out registered);
                    bool present = font.Families.All(catalog.Installed);
                    bool windows = present && (!removable || !registered[0].Managed);
                    bool available = core ? File.Exists(Path.Combine(FontAsset.Library, font.FileName)) : fontArchive != null;
                    var check = Option("Manage_" + font.Id, font.Family);
                    check.IsChecked = present;
                    check.IsEnabled = present ? removable : available;
                    string original = present ? InstalledLabel(windows) :
                        available ? T("可安装", "可安裝", "Available") :
                        core ? T("需要安装包", "需要安裝程式", "Needs setup") : T("需要字体包", "需要字型包", "Needs ZIP");
                    var state = Text(original, 13, present ? "#126D63" : "#647887");
                    var originalColor = state.Foreground;
                    Identify(state, "FontState_" + font.Id, original);
                    if (windows && removable)
                        check.ToolTip = String.Join("\n", registered.Select(f => Path.GetFileName(f.FilePath)).OrderBy(s => s));
                    if (present && !removable)
                    {
                        var link = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(original));
                        link.ToolTip = T("在 Windows 字体设置中管理", "在 Windows 字型設定中管理", "Manage in Windows Fonts");
                        link.Click += delegate { System.Diagnostics.Process.Start("ms-settings:fonts"); };
                        state.Inlines.Clear();
                        state.Inlines.Add(link);
                    }
                    check.Click += delegate {
                        bool on = check.IsChecked == true;
                        if (on == present) changes.Remove(font);
                        else changes[font] = on;
                        state.Text = on == present ? original : on ? T("待安装", "待安裝", "To install") :
                            T("待卸载", "待移除", "To remove") + (windows ? " (Windows)" : "");
                        state.Foreground = on == present ? originalColor : ColorBrush(on ? "#11638D" : "#995008");
                        Identify(state, "FontState_" + font.Id, state.Text);
                        dirty = apply.IsEnabled = revert.IsEnabled = changes.Count > 0;
                        Report(dirty ? changes.Count + T(" 项更改待应用", " 項變更待套用", " pending") : "");
                    };
                    AddFontLine(panel, font, check, state);
                    if (font == requestedInstall && !present && available)
                    {
                        check.IsChecked = true;
                        check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                        check.Loaded += delegate { check.BringIntoView(); };
                    }
                }
            }
            requestedInstall = null;
            if (dirty) return;
            Report(fontArchive == null ? T("打开 ZIP 添加可选字体.", "開啟 ZIP 新增選用字型.", "Open a ZIP to add optional fonts.") :
                T("在分组字体中设置使用顺序.", "在分組字型中設定順序.", "Set font order under Script fonts."));
        }
    }
}
