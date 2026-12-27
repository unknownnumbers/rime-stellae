// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Stellae.Settings
{
    internal sealed class ScriptFont
    {
        internal const string Inherit = "@inherit";
        internal string Name;
        internal FontFamily Family;
        internal string Caption;
        private GlyphTypeface glyphs;
        public override string ToString() { return Caption ?? Name; }

        internal static string[] Defaults(Dictionary<string, FontFamily> fonts = null)
        {
            if (fonts == null) fonts = Families();
            string latin = fonts.ContainsKey("Latin Modern Roman 10") ? "Latin Modern Roman 10" : Inherit;
            string math = fonts.ContainsKey("Latin Modern Math") ? "Latin Modern Math" : Inherit;
            return new[] { latin, math, math };
        }

        internal static Dictionary<string, FontFamily> Families()
        {
            var result = new Dictionary<string, FontFamily>(StringComparer.OrdinalIgnoreCase);
            foreach (var face in Fonts.SystemFontFamilies) result[face.Source] = face;
            var path = Path.Combine(Platform.Home, "script-fonts");
            if (Directory.Exists(path))
            {
                var folder = new Uri(path + "\\");
                foreach (string file in new[] { "lmroman10-regular.otf", "latinmodern-math.otf" })
                    if (File.Exists(Path.Combine(path, file)))
                        foreach (var face in Fonts.GetFontFamilies(folder, "./" + file))
                            result[face.Source.Split('#').Last()] = face;
            }
            return result;
        }

        internal static IEnumerable<string> Parse(string list)
        {
            return list.Split('\t').Where(n => n.Length != 0 && n != Inherit);
        }

        internal bool Covers(char character)
        {
            if (Family == null) return false;
            if (glyphs == null)
            {
                var face = new Typeface(Family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
                if (!face.TryGetGlyphTypeface(out glyphs)) return false;
            }
            return glyphs.CharacterToGlyphMap.ContainsKey(character);
        }

        // TeX-style radical outlines can start at the overbar and hang below
        // the baseline. Place only those outlines on the math axis.
        internal double RadicalLift(char character, double size)
        {
            var outline = glyphs.GetGlyphOutline(glyphs.CharacterToGlyphMap[character], size, size);
            Rect ink = outline.Bounds;
            double center = ink.Top + ink.Height / 2;
            return center > 0 ? center + size / 4 : 0;
        }
    }

    internal sealed partial class Center
    {
        private static FontFamily CandidateFamily(Preferences preferences)
        {
            string file = Path.Combine(preferences.Folder, "build", "stellae.yaml");
            if (File.Exists(file))
                foreach (var line in File.ReadLines(file))
                {
                    var text = line.TrimStart();
                    if (!text.StartsWith("font_face:", StringComparison.Ordinal)) continue;
                    string name = text.Substring(10).Trim().Trim('"', '\'').Split(',', ':')[0].Trim();
                    if (name.Length != 0) return new FontFamily(name + ", Microsoft YaHei");
                }
            return new FontFamily("Noto Sans CJK " + preferences.Glyph + ", Microsoft YaHei");
        }

        private void ScriptFontsPage()
        {
            Find<TextBlock>("Intro").Text = T("从上到下依次找字. 列表为空时跟随候选字体.",
                "從上到下依次找字. 清單為空時跟隨候選字型.",
                "Fonts are tried from top to bottom. An empty list uses the candidate font.");
            var saved = platform.ReadScriptFonts();
            var draft = (string[])saved.Clone();
            var catalog = ScriptFont.Families();
            var defaults = ScriptFont.Defaults(catalog);
            var inherit = CandidateFamily(platform.Read());
            var names = new[] { "Latin", "Greek", "Math" };
            var labels = new[] { T("拉丁字母", "拉丁字母", "Latin letters"),
                                 T("希腊字母", "希臘字母", "Greek letters"),
                                 T("公式符号", "公式符號", "Math symbols") };
            var samples = new[] { "Stellae    Fourier    Integral    Maxwell    IlO",
                                  "φ   ϕ   Φ     ε   ϵ     α   β   γ   θ   λ   π   σ   Ω",
                                  "∫    ∑    √    ∂    ∇    ∞    ≈    ≤    ⟨    ⟩    ⇒    ⊗" };
            var options = new List<ScriptFont>();
            foreach (string name in defaults.SelectMany(ScriptFont.Parse).Concat(new[] { "Segoe UI Symbol" })
                     .Concat(saved.SelectMany(ScriptFont.Parse))
                     .Concat(catalog.Keys.OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase))
                     .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                FontFamily family;
                var available = catalog.TryGetValue(name, out family);
                options.Add(new ScriptFont { Name = name, Family = family,
                    Caption = available ? name : name + T(" (未安装)", " (未安裝)", " (unavailable)") });
            }
            var render = new Action[3];
            var reset = Footer("DefaultScriptFonts", T("恢复默认", "恢復預設", "Defaults"), () => {
                defaults.CopyTo(draft, 0);
                foreach (var draw in render) draw();
            });
            var undo = Footer("UndoScriptFonts", T("撤销", "復原", "Revert"), LoadPage);
            var apply = Footer("ApplyScriptFonts", T("应用字体", "套用字型", "Apply fonts"), () => {
                Work(T("正在应用字体...", "正在套用字型...", "Applying fonts..."), async delegate {
                    if (!saved.SequenceEqual(platform.ReadScriptFonts()))
                    {
                        await LoadContent();
                        Report(T("字体已在其他窗口改动, 已重新读取.", "字型已在其他視窗變更, 已重新讀取.",
                                 "Fonts changed elsewhere. Reloaded."), true);
                        return;
                    }
                    platform.SetScriptFonts(draft);
                    try { await Deployer("/deploy-appearance"); }
                    catch
                    {
                        platform.SetScriptFonts(saved);
                        throw;
                    }
                    await LoadContent();
                    Report(T("已应用字体", "已套用字型", "Fonts applied"));
                });
            }, true);
            Action changed = () => {
                dirty = undo.IsEnabled = apply.IsEnabled = !draft.SequenceEqual(saved);
                reset.IsEnabled = !draft.SequenceEqual(defaults);
                Report(dirty ? T("预览中", "預覽中", "Preview") : "");
            };
            for (int k = 0; k < 3; ++k)
            {
                int index = k;
                render[k] = FontList(names[k], labels[k], samples[k], options, inherit,
                    () => draft[index], list => { draft[index] = list; changed(); });
                render[k]();
            }
            changed();
        }

        private Button FontAction(string id, string icon, string caption, Action action)
        {
            var button = Button(id, icon, action);
            button.FontFamily = new FontFamily("Segoe MDL2 Assets");
            button.ToolTip = caption;
            button.Width = 32;
            button.MinHeight = 32;
            button.Padding = new Thickness(0);
            button.Margin = new Thickness(4, 0, 0, 0);
            button.FontSize = 12;
            Identify(button, id, caption);
            return button;
        }

        private Action FontList(string id, string label, string sample, List<ScriptFont> fonts,
            FontFamily inherit, Func<string> read, Action<string> write)
        {
            var panel = Card(6, 7);
            var side = new StackPanel { Width = 142, VerticalAlignment = VerticalAlignment.Center };
            var entries = new StackPanel();
            var layout = new DockPanel();
            DockPanel.SetDock(side, Dock.Left);
            layout.Children.Add(side);
            layout.Children.Add(entries);
            panel.Children.Add(layout);
            side.Children.Add(Text(label, 15, "#172839", true));
            var specimen = Text("", 23);
            Identify(specimen, "Preview" + id, sample);
            specimen.TextWrapping = TextWrapping.NoWrap;
            var area = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly,
                Child = specimen, Margin = new Thickness(10, 2, 10, 4) };
            panel.Children.Add(new Border { Background = ColorBrush("#F2F7FB"), CornerRadius = new CornerRadius(7),
                Child = area, Height = 44, Margin = new Thickness(0, 4, 0, 0) });
            var warning = Note(T("部分样字沿用候选字体.", "部分樣字沿用候選字型.",
                                 "Some characters use the candidate font."), 4);
            panel.Children.Add(warning);
            var order = new List<ScriptFont>();
            var byName = fonts.ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);
            Action draw = null;
            Action preview = () => {
                specimen.Inlines.Clear();
                specimen.FontFamily = order.Where(x => x.Family != null).Select(x => x.Family).FirstOrDefault() ?? inherit;
                bool missing = false;
                FontFamily last = null;
                Run run = null;
                foreach (var c in sample)
                {
                    var font = order.FirstOrDefault(f => f.Covers(c));
                    if (font == null && !Char.IsWhiteSpace(c)) missing = true;
                    var family = font == null ? inherit : font.Family;
                    if (font != null && c >= '\u221A' && c <= '\u221C')
                    {
                        double lift = font.RadicalLift(c, specimen.FontSize);
                        if (lift > 0)
                        {
                            var mark = new Run(c.ToString()) { FontFamily = family };
                            mark.TextEffects = new TextEffectCollection {
                                new TextEffect(new TranslateTransform(0, -lift), null, null, 0, Int32.MaxValue)
                            };
                            specimen.Inlines.Add(mark);
                            last = null;
                            continue;
                        }
                    }
                    if (last != family)
                    {
                        run = new Run { FontFamily = family };
                        specimen.Inlines.Add(run);
                        last = family;
                    }
                    run.Text += c;
                }
                warning.Visibility = missing && order.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            };
            Action save = () => {
                write(order.Count == 0 ? ScriptFont.Inherit : String.Join("\t", order.Select(x => x.Name)));
                draw();
            };
            Action<int, int> move = (from, to) => {
                var font = order[from];
                order.RemoveAt(from);
                order.Insert(to, font);
                save();
            };
            Func<int, ComboBox> row = i => {
                string suffix = id + i;
                var buttons = new StackPanel { Orientation = Orientation.Horizontal };
                var choice = new ComboBox { Style = StyleOf("GroupList"), IsTextSearchEnabled = true,
                    IsSynchronizedWithCurrentItem = false, ItemsSource = fonts, VerticalAlignment = VerticalAlignment.Center };
                Identify(choice, "Font" + suffix, label + " " + (i + 1));
                var line = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
                var number = Text((i + 1).ToString(), 13, "#537088");
                number.Width = 22;
                DockPanel.SetDock(number, Dock.Left);
                line.Children.Add(number);
                DockPanel.SetDock(buttons, Dock.Right);
                line.Children.Add(buttons);
                line.Children.Add(choice);
                entries.Children.Add(line);
                if (i == order.Count) return choice;
                var up = FontAction("FontUp" + suffix, "\uE74A", T("上移", "上移", "Move up"), () => move(i, i - 1));
                var down = FontAction("FontDown" + suffix, "\uE74B", T("下移", "下移", "Move down"), () => move(i, i + 1));
                up.IsEnabled = i > 0;
                down.IsEnabled = i + 1 < order.Count;
                if (order.Count > 1)
                {
                    buttons.Children.Add(up);
                    buttons.Children.Add(down);
                }
                buttons.Children.Add(FontAction("FontRemove" + suffix, "\uE711", T("移除", "移除", "Remove"),
                    () => { order.RemoveAt(i); save(); }));
                choice.SelectedItem = order[i];
                choice.SelectionChanged += delegate {
                    var pick = choice.SelectedItem as ScriptFont;
                    if (pick == null || pick == order[i]) return;
                    int existing = order.IndexOf(pick);
                    if (existing >= 0) { move(existing, i); return; }
                    order[i] = pick;
                    write(String.Join("\t", order.Select(x => x.Name)));
                    preview();
                };
                return choice;
            };
            var add = Button("Add" + id, T("+ 添加字体", "+ 新增字型", "+ Add font"), () => {
                var choice = row(order.Count);
                choice.ItemsSource = fonts.Except(order).ToList();
                choice.SelectionChanged += delegate {
                    var pick = choice.SelectedItem as ScriptFont;
                    if (pick != null) { order.Add(pick); save(); }
                };
                choice.DropDownClosed += delegate { if (choice.SelectedItem == null) draw(); };
                choice.Focus();
                choice.BringIntoView();
                if (Window.IsVisible) choice.IsDropDownOpen = true;
            });
            add.Padding = new Thickness(9, 3, 9, 3);
            add.MinHeight = 29;
            add.FontSize = 13;
            add.HorizontalAlignment = HorizontalAlignment.Left;
            add.Margin = new Thickness(0, 7, 0, 0);
            side.Children.Add(add);
            draw = () => {
                order.Clear();
                order.AddRange(ScriptFont.Parse(read()).Select(n => byName[n]).Distinct());
                entries.Children.Clear();
                add.IsEnabled = order.Count < fonts.Count;
                if (order.Count == 0)
                    entries.Children.Add(Note(T("跟随候选字", "跟隨候選字", "Follow candidate font"), 12));
                for (int i = 0; i < order.Count; ++i) row(i);
                preview();
            };
            return draw;
        }
    }
}
