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
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24, GridUnitType.Star) });
            var role = Text(FontUse(font.Id), 13, "#51687C");
            state.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(role, 1); Grid.SetColumn(state, 2);
            row.Children.Add(check); row.Children.Add(role); row.Children.Add(state);
            panel.Children.Add(row);
        }

        private void FontLibraryPage()
        {
            Find<TextBlock>("Intro").Text = T("管理当前 Windows 用户的字体. 在分组字体中设置使用顺序.",
                "管理目前 Windows 使用者的字型. 在分組字型中設定順序.",
                "Manage fonts for your Windows account. Set their order under Script fonts.");
            if (fontArchive == null && File.Exists(FontAsset.LocalPack)) fontArchive = FontAsset.LocalPack;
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
                var removals = changes.Where(pair => !pair.Value).Select(pair => pair.Key.Family).ToArray();
                if (removals.Length > 0 && !Confirm(T("从当前 Windows 用户卸载以下字体?", "從目前 Windows 使用者移除下列字型?",
                    "Remove these fonts from your Windows account?") + "\n\n" + String.Join("\n", removals))) return;
                Work(T("正在应用字体...", "正在套用字型...", "Applying font changes..."), async delegate {
                    bool released = true;
                    await Task.Run(() => {
                        foreach (var item in changes.Where(p => p.Value)) item.Key.Install(fontArchive);
                        foreach (var item in changes.Where(p => !p.Value)) released &= item.Key.Remove();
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
                    bool owned = font.Managed();
                    bool present = owned || font.Available();
                    bool available = core ? File.Exists(Path.Combine(FontAsset.Library, font.FileName)) : fontArchive != null;
                    var check = Option("Manage_" + font.Id, font.Family);
                    check.IsChecked = present;
                    check.IsEnabled = present ? owned : available;
                    string original = owned ? T("墨芯已安装", "墨芯已安裝", "Installed") :
                        present ? T("Windows 已有", "Windows 已有", "In Windows") :
                        available ? T("可安装", "可安裝", "Available") :
                        core ? T("需要安装包", "需要安裝程式", "Needs setup") : T("需要字体包", "需要字型包", "Needs ZIP");
                    var state = Text(original, 13, present ? "#126D63" : "#647887");
                    check.Click += delegate {
                        bool on = check.IsChecked == true;
                        if (on == present) changes.Remove(font);
                        else changes[font] = on;
                        state.Text = on == present ? original : on ? T("待安装", "待安裝", "To install") :
                            T("待卸载", "待移除", "To remove");
                        dirty = apply.IsEnabled = revert.IsEnabled = changes.Count > 0;
                        Report(dirty ? changes.Count + T(" 项更改待应用", " 項變更待套用", " pending") : "");
                    };
                    AddFontLine(panel, font, check, state);
                }
            }
            Report(fontArchive == null ? T("打开 ZIP 添加可选字体.", "開啟 ZIP 新增選用字型.", "Open a ZIP to add optional fonts.") :
                T("仅可卸载墨芯安装的字体.", "僅可移除墨芯安裝的字型.", "Only fonts installed by Stellae can be removed."));
        }
    }
}
