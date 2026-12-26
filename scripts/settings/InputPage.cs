// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Stellae.Settings
{
    internal sealed partial class Center
    {
        private static readonly string[] Glyphs = { "SC", "TC", "HK", "JP", "KR" };
        private const string Sample = "骨  直  令  返  海  花  雪  食";
        private Dictionary<string, FontFamily> previews;

        private void Preview(TextBlock sample, string code)
        {
            if (previews == null)
            {
                previews = new Dictionary<string, FontFamily>();
                foreach (var family in platform.PreviewFamilies())
                {
                    string name = family.Source.Split('#').Last();
                    if (name.StartsWith("Noto Sans CJK ", StringComparison.Ordinal) && !previews.ContainsKey(name))
                        previews.Add(name, family);
                    if (Glyphs.All(g => previews.ContainsKey("Noto Sans CJK " + g))) break;
                }
            }
            FontFamily face;
            if (previews.TryGetValue("Noto Sans CJK " + code, out face))
            {
                sample.FontFamily = face;
                sample.Text = Sample;
                sample.FontSize = 37;
            }
            else
            {
                sample.FontFamily = Window.FontFamily;
                sample.Text = T("预览字体未安装", "預覽字型尚未安裝", "Preview font unavailable");
                sample.FontSize = 15;
            }
            Identify(sample, "GlyphPreview", code + " " + sample.Text);
        }

        private async Task InputPage()
        {
            var initial = platform.Read();
            var draft = initial.Copy();
            var result = await Run(Platform.Setup, "/languages");
            var groups = result.Lines.Select(s => s.Split('\t')).Where(v => v.Length == 2)
                .OrderBy(v => v[0], StringComparer.OrdinalIgnoreCase).ToArray();
            if (result.Exit != 0 || groups.Length == 0)
                throw new InvalidOperationException(T("无法读取 Windows 语言分组.", "無法讀取 Windows 語言分組.", "Cannot read Windows languages."));

            var reset = Footer("ResetInput", T("还原", "還原", "Revert"), LoadPage);
            var save = Footer("SaveInput", T("应用更改", "套用變更", "Apply changes"), () => SaveInput(initial, draft), true);
            Action refresh = delegate {
                dirty = !initial.Matches(draft);
                save.IsEnabled = reset.IsEnabled = dirty;
                Report(dirty ? T("有未应用的更改", "有尚未套用的變更", "Unapplied changes") :
                       T("当前设置已生效", "目前設定已生效", "Current preferences"));
            };

            var first = Card();
            var groupLabel = T("Windows 语言分组", "Windows 語言分組", "Windows language");
            var languages = new ComboBox { Style = StyleOf("GroupList"), IsTextSearchEnabled = true,
                VerticalAlignment = VerticalAlignment.Center };
            foreach (var entry in groups)
            {
                int index = languages.Items.Add(entry[0] + "   " + entry[1]);
                if (String.Equals(entry[0], draft.Group, StringComparison.OrdinalIgnoreCase))
                    languages.SelectedIndex = index;
            }
            Identify(languages, "WindowsLanguage", groupLabel);
            languages.SelectionChanged += delegate {
                if (languages.SelectedIndex >= 0) { draft.Group = groups[languages.SelectedIndex][0]; refresh(); }
            };
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4, GridUnitType.Star) });
            row.Children.Add(Description(groupLabel, T("决定墨芯在 Win+Space 中的位置.", "決定墨芯在 Win+Space 中的位置.", "Position in Win+Space.")));
            Grid.SetColumn(languages, 1);
            row.Children.Add(languages);
            first.Children.Add(row);

            var output = Card();
            output.Children.Add(Description(T("默认输出", "預設輸出", "Default output"),
                T("按 Ctrl+Shift+F 可临时切换简繁.", "按 Ctrl+Shift+F 可暫時切換簡繁.", "Press Ctrl+Shift+F to switch temporarily.")));
            output.Children.Add(Options("Output", new[]{ "SC", "TC" }, new[]{
                T("简体 (SC)", "簡體 (SC)", "Simplified (SC)"), T("繁体 (TC)", "繁體 (TC)", "Traditional (TC)")
            }, draft.Output, value => { draft.Output = value; refresh(); }));

            var card = Card();
            var specimen = Text(Sample, 37);
            specimen.HorizontalAlignment = HorizontalAlignment.Center;
            var face = Text("", 13, "#546D7F");
            card.Children.Add(Row(Text(T("候选字形", "候選字形", "Candidate glyphs"), 15, "#172839", true), face));
            Action preview = () => {
                Preview(specimen, draft.Glyph);
                face.Text = "Noto Sans CJK " + draft.Glyph;
            };
            card.Children.Add(Options("Glyph", Glyphs, Glyphs, draft.Glyph, code => { draft.Glyph = code; preview(); specimen.BringIntoView(); refresh(); }));
            card.Children.Add(new Border {
                Background = ColorBrush("#F3F7FA"), CornerRadius = new CornerRadius(8),
                Height = 83, Margin = new Thickness(0, 13, 0, 0),
                Child = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Child = specimen }
            });
            card.Children.Add(Note(T("单独指定的字体优先. 上屏后, 字形由当前应用的字体决定.",
                "單獨指定的字型優先. 送出後, 字形由目前應用程式的字型決定.",
                "Custom fonts take priority. After insertion, the app chooses its own font."), 10));
            preview();
            refresh();
        }

        private void SaveInput(Preferences initial, Preferences draft)
        {
            var args = new List<string>();
            if (initial.Group != draft.Group) args.Add("/group:" + draft.Group);
            if (initial.Output != draft.Output) args.Add(draft.Output == "TC" ? "/t" : "/s");
            if (initial.Glyph != draft.Glyph) args.Add("/glyph:" + draft.Glyph);
            if (!String.Equals(initial.Folder, draft.Folder, StringComparison.OrdinalIgnoreCase))
                args.Add("/userdir:" + draft.Folder);
            if (args.Count == 0) return;
            Work(T("正在保存输入偏好...", "正在儲存輸入偏好...", "Applying input preferences..."), async delegate {
                if (!initial.Matches(platform.Read()))
                {
                    await LoadContent();
                    Report(T("其他窗口已更改偏好, 已重新读取.", "其他視窗已變更偏好, 已重新讀取.", "Preferences changed elsewhere. Reloaded."), true);
                    return;
                }
                var result = await Run(Platform.Setup, args.ToArray());
                if (result.Exit == 0)
                {
                    await LoadContent();
                    Report(T("已应用更改", "已套用變更", "Changes applied"));
                }
                else if (result.Exit == 3)
                {
                    await LoadContent();
                    Report(T("恢复未完成, 请检查分组并重新部署.", "還原未完成, 請檢查分組並重新部署.", "Recovery incomplete. Check the language and redeploy."), true);
                }
                else Report(T("保存未完成, 原设置已保留. 请检查文件占用和权限.",
                    "儲存未完成, 原設定已保留. 請檢查檔案占用和權限.",
                    "Preferences unchanged. Check permissions or open files."), true);
            });
        }
    }
}
