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
                case "noto-sans": return T("拉丁字母", "拉丁字母", "Latin letters");
                case "roman": return T("西文衬线", "西文襯線", "Latin serif");
                case "math-symbols": return T("希腊字母和公式", "希臘字母和數學", "Greek and math");
                case "source-han-sans": return T("思源黑体", "思源黑體", "CJK sans serif");
                case "source-han-serif": return T("思源宋体", "思源宋體", "CJK serif");
                case "sarasa-gothic": return T("更纱黑体", "更紗黑體", "CJK proportional");
                case "sarasa-fixed": return T("更纱等距", "更紗等距", "CJK monospace");
                case "stellae-kai": return T("楷体", "楷體", "CJK Kai Regular");
                case "inconsolata": return T("西文等宽", "西文等寬", "Latin monospace");
                default: return T("西文无衬线", "西文無襯線", "Latin sans serif");
            }
        }

        private string VariantList(FontAsset font)
        {
            return font.Families.Length > 1 ? String.Join("  ", CjkFamily.Regions) : "";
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

        private void AddFontLine(StackPanel panel, FontAsset font, CheckBox check, TextBlock state,
            FrameworkElement detail = null)
        {
            var row = new Grid { MinHeight = 34 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(27, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(29, GridUnitType.Star) });
            var role = detail ?? Text(FontUse(font.Id), 13, "#51687C");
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
            var catalog = await Task.Run(() => platform.ReadFonts());
            ShowFontLibrary(catalog, Confirm);
        }

        private static void PairCollection(CheckBox collection, CheckBox previous)
        {
            // Revert only automatic changes. A manual choice wins.
            bool linked = false;
            previous.Click += delegate { linked = false; };
            Action sync = () => {
                bool install = collection.IsChecked == true;
                if (install ? previous.IsChecked != true : !linked) return;
                previous.IsChecked = !install;
                previous.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                linked = install;
            };
            collection.Click += delegate { sync(); };
            sync();
        }

        // Migrate only names that the user retires while Kai is installed.
        internal async Task MigrateWenKai(string[] retired)
        {
            var input = platform.Read();
            Func<string, string> convert = list => String.Join("\t", list.Split('\t')
                .Select(n => retired.Contains(n, StringComparer.OrdinalIgnoreCase)
                    ? CjkFamily.KaiReplacement(n, input.Glyph) : n)
                .Distinct(StringComparer.OrdinalIgnoreCase));
            var cjk = new CjkFonts(input);
            var before = platform.ReadScriptFonts();
            var next = before.Select(convert).ToArray();
            string updated = convert(cjk.List);
            bool scripts = !before.SequenceEqual(next);
            bool candidates = !cjk.External && updated != cjk.List;
            if (!scripts && !candidates) return;
            if (candidates && !CjkFonts.Fits(updated, input.Glyph))
                throw new IOException(T("请减少 CJK 备选字体.", "請減少 CJK 備用字型.", "Remove a CJK fallback font."));
            Action undo = candidates ? cjk.Save(updated, input.Glyph) : delegate { };
            try
            {
                if (scripts) platform.SetScriptFonts(next);
                await Deployer("/deploy-appearance");
            }
            catch
            {
                undo();
                if (scripts) platform.SetScriptFonts(before);
                throw;
            }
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
                    var additions = changes.Where(p => p.Value).Select(p => p.Key).ToArray();
                    bool released = await Task.Run(() => {
                        bool clean = true;
                        foreach (var font in additions)
                        {
                            FontAsset.UserFile[] files;
                            var update = byFont.TryGetValue(font, out files) ? files.FirstOrDefault(f => f.CanUpdate) : null;
                            clean &= font.Install(fontArchive, byFont.Keys.Any(font.Replaces), update);
                        }
                        return clean;
                    });
                    var kai = FontAsset.Optional.First(f => f.Id == "stellae-kai");
                    var retired = removals.Where(r => kai.Replaces(r.Font)).SelectMany(r => r.Font.Families).ToArray();
                    if (retired.Length > 0 && (additions.Contains(kai) ||
                        (!changes.ContainsKey(kai) && kai.Families.All(catalog.Installed)))) await MigrateWenKai(retired);
                    released &= await Task.Run(() => FontAsset.Remove(removals));
                    await LoadContent();
                    Report(released ? T("已更新 Windows 字体", "已更新 Windows 字型", "Windows fonts updated") :
                        T("已应用更改. 部分旧文件仍在使用.", "已套用變更. 部分舊檔案仍在使用.", "Changes applied. Some previous files are still in use."));
                });
            }, true);
            apply.IsEnabled = revert.IsEnabled = false;
            Func<StackPanel, FontAsset, string, CheckBox> add = (panel, font, detail) => {
                bool core = font.Core;
                FontAsset.UserFile[] registered;
                bool removable = byFont.TryGetValue(font, out registered);
                bool previous = FontAsset.Previous.Contains(font);
                int found = font.Families.Count(catalog.Installed);
                bool upgrading = !core && !previous && !removable &&
                    byFont.Any(pair => pair.Key != FontAsset.PreviousKai && font.Replaces(pair.Key) && pair.Value.All(f => f.Managed));
                bool present = previous ? removable : found == font.Families.Length && !upgrading;
                bool windows = present && (!removable || !registered[0].Managed);
                bool available = core ? File.Exists(Path.Combine(FontAsset.Library, font.FileName)) : fontArchive != null && !previous;
                var check = Option("Manage_" + font.Id, font.Family);
                CheckBox update = null;
                if (present && available && removable && registered.Any(file => file.CanUpdate))
                {
                    update = Option("Update_" + font.Id, T("更新至 ", "更新至 ", "Update to ") + font.Version);
                    update.IsChecked = false;
                    update.ToolTip = detail;
                }
                if (font.Id == "stellae-kai") check.ToolTip = FontUse(font.Id);
                check.IsChecked = present;
                check.IsEnabled = present ? removable : available;
                string original = present ? InstalledLabel(windows) :
                    available ? T("可安装", "可安裝", "Available") :
                    core ? T("需要安装包", "需要安裝程式", "Needs setup") : T("需要字体包", "需要字型包", "Needs ZIP");
                if (!present && available && found > 0) original = found + "/" + font.Families.Length +
                    T(" 已安装", " 已安裝", " installed");
                if (upgrading && available) original = T("可升级为合集", "可升級為合集", "Upgrade to collection");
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
                Action refresh = () => {
                    bool on = check.IsChecked == true;
                    if (update != null)
                    {
                        update.IsEnabled = on;
                        if (!on) update.IsChecked = false;
                    }
                    bool updating = update != null && update.IsChecked == true;
                    if (!updating && on == present) changes.Remove(font);
                    else changes[font] = on;
                    state.Text = updating ? T("待更新", "待更新", "To update") :
                        on == present ? original : on ? T("待安装", "待安裝", "To install") :
                        T("待卸载", "待移除", "To remove") + (windows ? " (Windows)" : "");
                    state.Foreground = on == present && !updating ? originalColor : ColorBrush(on ? "#11638D" : "#995008");
                    Identify(state, "FontState_" + font.Id, state.Text);
                    dirty = apply.IsEnabled = revert.IsEnabled = changes.Count > 0;
                    Report(dirty ? changes.Count + T(" 项更改待应用", " 項變更待套用", " pending") : "");
                };
                check.Click += delegate { refresh(); };
                if (update != null) update.Click += delegate { refresh(); };
                AddFontLine(panel, font, check, state, (FrameworkElement)update ??
                    (detail == null ? null : Text(detail, 13, "#51687C")));
                if (font == requestedInstall && !present && available)
                {
                    check.IsChecked = true;
                    check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                    check.Loaded += delegate { check.BringIntoView(); };
                }
                return check;
            };
            var defaults = Section(T("默认字体", "預設字型", "Default fonts"));
            foreach (var font in FontAsset.All.Where(f => f.Core)) add(defaults, font, null);
            var extras = Section(T("可选字体", "選用字型", "Optional fonts"));
            foreach (var font in FontAsset.Optional)
            {
                var collection = add(extras, font, font.Families.Length > 1 ? VariantList(font) : null);
                foreach (var single in byFont.Keys.Where(font.Replaces).OrderBy(s => s.Family))
                {
                    bool previousCollection = single == FontAsset.PreviousKai;
                    var previous = add(extras, single, previousCollection
                        ? T("旧版合集", "舊版合集", "Previous collection") : T("单独版", "單獨版", "Standalone"));
                    if (!previousCollection && !byFont.ContainsKey(font) && byFont[single].All(f => f.Managed))
                        PairCollection(collection, previous);
                }
            }
            requestedInstall = null;
            if (dirty) return;
            Report(fontArchive == null ? T("打开 ZIP 添加可选字体.", "開啟 ZIP 新增選用字型.", "Open a ZIP to add optional fonts.") :
                T("在分组字体中设置使用顺序.", "在分組字型中設定順序.", "Set font order under Script fonts."));
        }
    }
}
