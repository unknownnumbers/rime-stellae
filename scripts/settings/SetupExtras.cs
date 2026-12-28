// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Stellae.Settings
{
    internal sealed class SetupLanguage : Platform
    {
        internal override Preferences Read()
        {
            string locale = CultureInfo.CurrentUICulture.Name;
            return new Preferences { Language = locale == "zh-CN" || locale == "zh-SG" ? "chs" :
                locale.StartsWith("zh-") ? "cht" : "eng" };
        }
    }

    internal sealed partial class Center
    {
        private static readonly string[] Editions = { "math", "physics", "computer", "poetry_mini", "poetry_standard" };

        internal static string OfflineDictionary(string edition)
        {
            return Path.Combine(FontAsset.Offline, edition + ".zip");
        }

        internal void ExtraOptions(bool dictionaries, Action<string[]> accept)
        {
            Window.Title = dictionaries ? "Stellae Standard" : "Stellae Mini";
            Find<TextBlock>("BrandNote").Text = dictionaries ? "Standard" : "Mini";
            Find<TextBlock>("PageTitle").Text = T("可选组件", "選用元件", "Optional components");
            Find<TextBlock>("Intro").Text = T("勾选需要的项目. 安装后也可在设置中心添加.",
                "勾選需要的項目. 安裝後也可在設定中心新增.",
                "Choose what to add. You can also install these later in Settings.");
            navigation.Children.Clear();
            var choices = new Dictionary<string, CheckBox>();
            var summary = new StackPanel { Margin = new Thickness(14, 8, 12, 0) };
            navigation.Children.Add(summary);
            summary.Children.Add(Text(T("本次安装", "本次安裝", "Your selection"), 15, "#FFFFFF", true));
            var wordCount = Text("", 14, "#C4DBEC");
            var fontCount = Text("", 14, "#C4DBEC");
            wordCount.Margin = fontCount.Margin = new Thickness(0, 11, 0, 0);
            if (dictionaries) summary.Children.Add(wordCount);
            summary.Children.Add(fontCount);
            Action count = delegate {
                int words = choices.Count(c => Editions.Contains(c.Key) && c.Value.IsChecked == true);
                int fonts = choices.Count(c => !Editions.Contains(c.Key) && c.Value.IsChecked == true);
                wordCount.Text = words + T(" 个词库", " 個詞庫", words == 1 ? " dictionary" : " dictionaries");
                fontCount.Text = fonts + T(" 款字体", " 款字型", fonts == 1 ? " font" : " fonts");
            };
            if (dictionaries)
            {
                var group = Section(T("词库扩展", "詞庫擴充", "Dictionary packs"));
                var names = new[] { T("数学", "數學", "Mathematics"), T("物理", "物理", "Physics"),
                    T("计算机", "電腦", "Computing"), T("诗词 Mini", "詩詞 Mini", "Poetry Mini"),
                    T("诗词标准版", "詩詞標準版", "Poetry Standard") };
                var grid = new UniformGrid { Columns = 3 };
                for (int i = 0; i < Editions.Length; ++i)
                {
                    string id = Editions[i];
                    var check = Option("Extra_" + id, names[i]);
                    check.MinHeight = 35;
                    check.Click += delegate {
                        if (check.IsChecked == true && id.StartsWith("poetry_"))
                            choices[id == "poetry_mini" ? "poetry_standard" : "poetry_mini"].IsChecked = false;
                        count();
                    };
                    choices[id] = check;
                    grid.Children.Add(check);
                }
                group.Children.Add(grid);
                group.Children.Add(Note(T("两种诗词版本任选其一.", "兩種詩詞版本任選其一.", "Choose at most one poetry edition."), 3));
            }
            var list = Section(T("当前 Windows 用户的可选字体", "目前 Windows 使用者的選用字型", "Optional fonts for this Windows user"));
            var installed = StellaeCandidateFontNative.Snapshot(FontAsset.Optional.SelectMany(f => f.Families).ToArray());
            foreach (var font in FontAsset.Optional)
            {
                var check = Option("Extra_" + font.Id, font.Family);
                check.IsEnabled = !font.Available(installed);
                check.Click += delegate { count(); };
                choices[font.Id] = check;
                var status = check.IsEnabled ? VariantList(font) : InstalledLabel(!font.Managed());
                AddFontLine(list, font, check, Text(status, 13, "#126D63"));
            }
            count();
            Report(T("未选项目保留原状.", "未選項目維持原狀.", "Unchecked items stay as they are."));
            Footer("CancelExtras", T("取消安装", "取消安裝", "Cancel setup"), Window.Close);
            Footer("AcceptExtras", T("继续安装", "繼續安裝", "Continue"), () => {
                accept(choices.Where(p => p.Value.IsChecked == true).Select(p => p.Key).ToArray());
                Window.Close();
            }, true);
        }

        private static int SelectExtras(bool dictionaries)
        {
            var app = new Application();
            var center = new Center(new SetupLanguage());
            string[] selection = null;
            center.ExtraOptions(dictionaries, ids => selection = ids);
            app.Run(center.Window);
            if (selection == null) return 1223;
            if (selection.Length > 0)
                File.WriteAllLines(Path.Combine(Platform.Home, "extras.txt"), selection, Encoding.ASCII);
            return 0;
        }

        // NSIS calls this after migrating existing user data. Deploy exactly once.
        internal static int ApplyExtras(Platform api, string selection, string archive)
        {
            var ids = File.ReadAllLines(Pack.LocalPath(selection));
            var folder = api.Read().Folder;
            var plan = new List<Pack.Change>();
            foreach (string edition in Editions.Where(ids.Contains))
            {
                var next = Pack.Open(OfflineDictionary(edition));
                if (next.Edition != edition) throw new PackException(PackError.Invalid);
                var before = Pack.Installed(folder, next.Id);
                if (!next.Same(before)) plan.Add(new Pack.Change(before, next));
            }
            foreach (var font in FontAsset.All.Where(f => !f.Core && ids.Contains(f.Id))) font.Install(archive);
            Func<bool> deploy = () => api.Run(Platform.Deployer, "/deploy").Exit == 0;
            if (plan.Count == 0) return deploy() ? 0 : 1;
            Pack.Apply(folder, plan, deploy);
            return 0;
        }
    }
}
