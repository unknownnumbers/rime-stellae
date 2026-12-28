// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Threading.Tasks;
using FaceState = StellaeCandidateFontNative.FaceState;

namespace Stellae.Settings
{
    internal sealed class ScriptFont
    {
        internal const string Inherit = "@inherit";
        internal string Name;
        internal FontFamily Family;
        internal FaceState Status;
        internal FontAsset Asset;
        internal bool Managed;
        private GlyphTypeface glyphs;
        internal string FamilyLabel;
        public override string ToString() { return FamilyLabel ?? Name; }

        internal ScriptFont CjkChoice()
        {
            var copy = (ScriptFont)MemberwiseClone();
            copy.FamilyLabel = CjkFamily.Display(Name);
            return copy;
        }

        // Keep the configured list independent of the fonts installed today.
        internal static string[] Defaults()
        {
            return new[] { "Noto Sans", "Latin Modern Math", "Latin Modern Math" };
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
        private System.Windows.Controls.Primitives.UniformGrid GlyphOptions(string primary, FontCatalog catalog, Action<string> select)
        {
            var family = CjkFamily.Find(primary);
            string[] codes = family == null ? CjkFamily.Regions : family.Codes;
            var labels = codes.Select(c => c == CjkFamily.Original ? T("原版", "原版", "Original") :
                c == "SC" && family == CjkFamily.PreviousKai ? "SC (GB)" : c).ToArray();
            var grid = Options("CjkGlyph", codes, labels, family == null ? null : family.Code(primary), select);
            foreach (RadioButton button in grid.Children)
            {
                string name = family == null ? null : family.InstalledFace((string)button.Tag, catalog.Installed);
                bool available = name != null && catalog.Installed(name);
                button.IsEnabled = available;
                ToolTipService.SetShowOnDisabled(button, true);
                button.ToolTip = name == null ? T("此字体没有这个字形版本.", "此字型沒有這個字形版本.",
                    "This family has no matching variant.") : available ? name :
                    name + T(" 未安装. 请在字体管理中补齐.", " 未安裝. 請在字型管理中補齊.",
                        " is missing. Add it in Font library.");
            }
            return grid;
        }

        private static string CandidateName(Preferences preferences, bool cjk = false)
        {
            string file = Path.Combine(preferences.Folder, "build", "stellae.yaml");
            if (File.Exists(file))
                foreach (var line in File.ReadLines(file))
                {
                    var text = line.TrimStart();
                    if (!text.StartsWith("font_face:", StringComparison.Ordinal)) continue;
                    // Range-specific CJK overrides are not the inherited Latin, Greek or math face.
                    foreach (string part in text.Substring(10).Trim().Trim('"', '\'').Split(','))
                    {
                        var fields = part.Split(':');
                        if (fields.Length == 3)
                        {
                            const System.Globalization.NumberStyles hex = System.Globalization.NumberStyles.HexNumber;
                            int start, end;
                            if (!cjk || !Int32.TryParse(fields[1], hex, null, out start) ||
                                !Int32.TryParse(fields[2], hex, null, out end) || start > 0x4e00 || end < 0x4e00) continue;
                        }
                        string name = fields[0].Trim();
                        if (name.Length != 0) return name;
                    }
                }
            return CjkFonts.Default(preferences.Glyph);
        }

        private async Task ScriptFontsPage()
        {
            Find<TextBlock>("Intro").Text = T("第一项是主字体, 缺字时依次使用下方的备选字体.",
                "第一項是主要字型, 缺字時依序使用下方的備用字型.",
                "The first font is primary. Missing characters use the next font in the list.");
            var input = platform.Read();
            var cjk = new CjkFonts(input);
            string glyph = input.Glyph;
            string cjkList = cjk.List;
            string externalCjk = cjk.External ? CandidateName(input, true) : null;
            var savedLabels = platform.ReadCandidateLabels();
            var labelDraft = (string[])savedLabels.Clone();
            var saved = platform.ReadScriptFonts();
            var draft = (string[])saved.Clone();
            var defaults = ScriptFont.Defaults();
            var candidate = CandidateName(input);
            var cjkPreferred = CjkFamily.All.SelectMany(f => f.Names)
                .Concat(FontAsset.Previous.SelectMany(f => f.Families))
                .Concat(ScriptFont.Parse(cjkList)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var preferred = defaults.SelectMany(ScriptFont.Parse).Concat(new[] { "Segoe UI Symbol" })
                .Concat(saved.SelectMany(ScriptFont.Parse)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var labelNames = new[] { savedLabels[2], externalCjk, "Microsoft YaHei", "Segoe UI" }
                .Where(n => !String.IsNullOrEmpty(n) && n != "@default").ToArray();
            var lookup = preferred.Concat(cjkPreferred).Concat(labelNames).Concat(new[] { candidate }).ToArray();
            var catalog = await Task.Run(() => platform.ReadFonts(lookup));
            var inherit = catalog.Preview(candidate) ?? catalog.Preview("Microsoft YaHei") ?? new FontFamily("Segoe UI");
            var names = new[] { "Latin", "Greek", "Math" };
            var labels = new[] { T("拉丁字母", "拉丁字母", "Latin letters"),
                                 T("希腊字母", "希臘字母", "Greek letters"),
                                 T("公式符号", "公式符號", "Math symbols") };
            var samples = new[] { "Stellae    Matrix    Photon    Compiler    IlO",
                                  "φ   ϕ   Φ     ε   ϵ     α   β   γ   θ   λ   π   σ   Ω",
                                  "∫    ∑    √    ∂    ∇    ∞    ≈    ≤    ⟨    ⟩    ⇒    ⊗" };
            var system = catalog.Names.OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToArray();
            var fonts = preferred.Concat(cjkPreferred).Concat(labelNames).Concat(system).Distinct(StringComparer.OrdinalIgnoreCase)
                .ToDictionary(name => name, name => new ScriptFont {
                    Name = name, Status = catalog.Status(name), Asset = catalog.Asset(name),
                    Managed = catalog.Managed(name), Family = catalog.Preview(name)
                }, StringComparer.OrdinalIgnoreCase);
            var options = preferred.Concat(system).Select(name => fonts[name]).Distinct().ToList();
            var delimiters = new[] { ',', ':', '\r', '\n', '\t' };
            var cjkFaces = cjkPreferred.Concat(system).Where(name => name.IndexOfAny(delimiters) < 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToDictionary(n => n, n => fonts[n].CjkChoice(),
                    StringComparer.OrdinalIgnoreCase);
            var others = cjkFaces.Values.Where(f => CjkFamily.Find(f.Name) == null)
                .OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
            Func<List<ScriptFont>> cjkOptions = () => {
                var current = ScriptFont.Parse(cjkList).ToArray();
                var choices = new List<ScriptFont>();
                var groups = CjkFamily.All.AsEnumerable();
                if (current.Any(n => CjkFamily.Find(n) == CjkFamily.PreviousKai) ||
                    FontAsset.Previous.Where(f => CjkFamily.Find(f.Family) == CjkFamily.PreviousKai)
                        .Any(f => f.Families.Any(catalog.Installed)))
                    groups = groups.Concat(new[] { CjkFamily.PreviousKai });
                foreach (var family in groups)
                {
                    var picked = current.Where(n => CjkFamily.Find(n) == family).ToArray();
                    if (picked.Length == 0) choices.Add(cjkFaces[family.Preferred(glyph, catalog.Installed)]);
                    else choices.AddRange(picked.Select(n => cjkFaces[n]));
                }
                choices.AddRange(others);
                return choices;
            };
            var render = new Action[3];
            Action renderCjk = null, renderLabels = null, changed = null;
            var reset = Footer("DefaultScriptFonts", T("恢复默认", "恢復預設", "Defaults"), () => {
                defaults.CopyTo(draft, 0);
                Platform.LabelDefaults().CopyTo(labelDraft, 0);
                cjkList = CjkFonts.Default(glyph);
                renderCjk();
                foreach (var draw in render) draw();
                changed();
            });
            var undo = Footer("UndoScriptFonts", T("撤销", "復原", "Revert"), LoadPage);
            var apply = Footer("ApplyScriptFonts", T("应用字体", "套用字型", "Apply fonts"), () => {
                Work(T("正在应用字体...", "正在套用字型...", "Applying fonts..."), async delegate {
                    var active = platform.Read();
                    if (active.Folder != input.Folder || active.Glyph != input.Glyph || !cjk.Current() ||
                        !saved.SequenceEqual(platform.ReadScriptFonts()) ||
                        !savedLabels.SequenceEqual(platform.ReadCandidateLabels()))
                    {
                        await LoadContent();
                        Report(T("字体已在其他窗口改动, 已重新读取.", "字型已在其他視窗變更, 已重新讀取.",
                                 "Fonts changed elsewhere. Reloaded."), true);
                        return;
                    }
                    bool otherFonts = !saved.SequenceEqual(draft);
                    bool labelsChanged = !savedLabels.SequenceEqual(labelDraft);
                    bool regionChanged = glyph != input.Glyph;
                    Action restore = delegate { };
                    try
                    {
                        if (!cjk.External && (cjkList != cjk.List || regionChanged))
                            restore = cjk.Save(cjkList, glyph);
                        if (otherFonts) platform.SetScriptFonts(draft);
                        if (labelsChanged) platform.SetCandidateLabels(labelDraft);
                        if (regionChanged)
                        {
                            var result = await Run(Platform.Setup, "/glyph:" + glyph);
                            if (result.Exit != 0) throw new IOException(T("字形设置未保存.", "字形設定未儲存.", "Could not save CJK glyphs."));
                        }
                        else await Deployer("/deploy-appearance");
                    }
                    catch
                    {
                        restore();
                        if (otherFonts) platform.SetScriptFonts(saved);
                        if (labelsChanged) platform.SetCandidateLabels(savedLabels);
                        throw;
                    }
                    await LoadContent();
                    Report(T("已应用字体", "已套用字型", "Fonts applied"));
                });
            }, true);
            changed = () => {
                if (renderLabels != null) renderLabels();
                dirty = undo.IsEnabled = cjkList != cjk.List || glyph != input.Glyph ||
                    !draft.SequenceEqual(saved) || !labelDraft.SequenceEqual(savedLabels);
                bool fits = CjkFonts.Fits(cjkList, glyph);
                apply.IsEnabled = dirty && fits;
                reset.IsEnabled = cjkList != CjkFonts.Default(glyph) || !draft.SequenceEqual(defaults) ||
                    !labelDraft.SequenceEqual(Platform.LabelDefaults());
                if (!fits) Report(T("CJK 字体列表过长, 请减少备选字体.", "CJK 字型清單過長, 請減少備用字型.",
                                    "The CJK font list is too long. Remove a fallback font."), true);
                else Report(dirty ? T("预览中", "預覽中", "Preview") : "");
            };
            Func<FontFamily> regionFace = () => catalog.Preview(CjkFonts.Default(glyph)) ??
                catalog.Preview("Microsoft YaHei") ?? new FontFamily("Segoe UI");
            if (cjk.External)
            {
                Card().Children.Add(Note(T("CJK 字体由 stellae_candidate_font.yaml 管理.",
                    "CJK 字型由 stellae_candidate_font.yaml 管理.", "CJK fonts are set in stellae_candidate_font.yaml."), 0));
                renderCjk = delegate { };
            }
            else
            {
                renderCjk = FontList("Cjk", "CJK", Sample + "  あ  한", cjkOptions(), regionFace, () => cjkList,
                    list => { cjkList = list == ScriptFont.Inherit ? CjkFonts.Default(glyph) : list; changed(); },
                    panel => {
                        string primary = ScriptFont.Parse(cjkList).First();
                        var regions = GlyphOptions(primary, catalog, code => {
                            cjkList = CjkFonts.ChangeGlyph(cjkList, code, catalog.Installed);
                            if (code != CjkFamily.Original) glyph = code;
                            renderCjk();
                            changed();
                        });
                        regions.Margin = new Thickness(0, 0, -3, 0);
                        var caption = Text(T("主字体字形", "主要字型字形", "Primary glyphs"), 13, "#526C7F");
                        caption.ToolTip = primary;
                        caption.Width = 142;
                        caption.VerticalAlignment = VerticalAlignment.Center;
                        var line = new DockPanel { Margin = new Thickness(0, 6, 0, 1) };
                        line.Children.Add(caption);
                        line.Children.Add(regions);
                        panel.Children.Add(line);
                    }, () => CjkFonts.Default(glyph), cjkOptions);
                renderCjk();
            }
            renderLabels = LabelFontCard(fonts, labelDraft, () => externalCjk ?? cjkList,
                () => CjkFonts.Default(glyph), changed);
            for (int k = 0; k < 3; ++k)
            {
                int index = k;
                render[k] = FontList(names[k], labels[k], samples[k], options, () => inherit,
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

        private void ShowFontState(StackPanel slot, string suffix, ScriptFont font)
        {
            slot.Children.Clear();
            bool installed = font.Status == FaceState.Installed;
            string label = installed ? InstalledLabel(!font.Managed) : font.Status == FaceState.RegularMissing ?
                T("缺少常规体", "缺少標準體", "Regular missing") : T("未安装", "未安裝", "Missing");
            var state = Text(label, 12, installed ? "#126D63" : "#995008", true);
            Identify(state, "ScriptStatus" + suffix, label);
            slot.Children.Add(state);
            if (installed || font.Asset == null) return;

            var link = new Hyperlink(new Run(T("安装", "安裝", "Install")));
            link.ToolTip = T("前往字体管理, 确认后安装", "前往字型管理, 確認後安裝", "Review in Font library before installing");
            link.Click += delegate {
                if (busy || !CanDiscard()) return;
                requestedInstall = font.Asset;
                Navigate(6);
            };
            Identify(link, "InstallScriptFont" + suffix, T("安装", "安裝", "Install") + " " + font.Name);
            state.Inlines.Add(new Run("  "));
            state.Inlines.Add(link);
        }

        private Action FontList(string id, string label, string sample, List<ScriptFont> fonts,
            Func<FontFamily> fallback, Func<string> read, Action<string> write,
            Action<StackPanel> extra = null, Func<string> regionalDefault = null,
            Func<List<ScriptFont>> regionalChoices = null)
        {
            var panel = Card(6, 7);
            var side = new StackPanel { Width = 142, VerticalAlignment = VerticalAlignment.Center };
            var entries = new StackPanel();
            var layout = new DockPanel();
            DockPanel.SetDock(side, Dock.Left);
            layout.Children.Add(side);
            layout.Children.Add(entries);
            panel.Children.Add(layout);
            var selector = new StackPanel();
            if (extra != null) panel.Children.Add(selector);
            side.Children.Add(Text(label, 15, "#172839", true));
            var specimen = Text("", 23);
            Identify(specimen, "Preview" + id, sample);
            specimen.TextWrapping = TextWrapping.NoWrap;
            var area = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly,
                Child = specimen, Margin = new Thickness(10, 2, 10, 4) };
            panel.Children.Add(new Border { Background = ColorBrush("#F2F7FB"), CornerRadius = new CornerRadius(7),
                Child = area, Height = 44, Margin = new Thickness(0, 4, 0, 0) });
            var warning = Note("", 4);
            Identify(warning, "Fallback" + id, "Fallback");
            panel.Children.Add(warning);
            var order = new List<ScriptFont>();
            var byName = new Dictionary<string, ScriptFont>(StringComparer.OrdinalIgnoreCase);
            Action draw = null;
            Action drawSample = () => {
                var inherit = fallback();
                specimen.Inlines.Clear();
                specimen.FontFamily = order.Where(x => x.Family != null).Select(x => x.Family).FirstOrDefault() ?? inherit;
                var substitutes = new List<string>();
                FontFamily last = null;
                Run run = null;
                foreach (var c in sample)
                {
                    var font = order.FirstOrDefault(f => f.Covers(c));
                    var family = font == null ? inherit : font.Family;
                    if (!Char.IsWhiteSpace(c) && order.Count > 0 && font != order[0])
                    {
                        string substitute = font == null ? inherit.Source.Split('#').Last() : font.Name;
                        if (!substitutes.Contains(substitute)) substitutes.Add(substitute);
                    }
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
                warning.Text = T("备用字体", "備用字型", "Fallback") + "  " + String.Join(", ", substitutes);
                warning.Visibility = substitutes.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            };
            Action preview = () => {
                try
                {
                    drawSample();
                    // WPF defers loading font metrics until layout. Resolve them
                    // here, before a missing file can reach the render dispatcher.
                    specimen.Measure(new Size(Double.PositiveInfinity, Double.PositiveInfinity));
                }
                catch (FileNotFoundException)
                {
                    specimen.Inlines.Clear();
                    specimen.FontFamily = SystemFonts.MessageFontFamily;
                    specimen.Text = sample;
                    warning.Text = T("备用字体", "備用字型", "Fallback") + "  " + specimen.FontFamily.Source;
                    warning.Visibility = Visibility.Visible;
                }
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
                var status = new StackPanel { Orientation = Orientation.Horizontal,
                    Margin = new Thickness(9, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
                buttons.Children.Add(status);
                ShowFontState(status, suffix, order[i]);
                if (regionalChoices != null)
                {
                    choice.ToolTip = order[i].Name;
                    var family = CjkFamily.Find(order[i].Name);
                    if (i > 0 && family != null)
                        status.Children.Insert(0, Text(family.Code(order[i].Name) + "   ", 12, "#526C7F", true));
                }
                var up = FontAction("FontUp" + suffix, "\uE74A", T("上移", "上移", "Move up"), () => move(i, i - 1));
                var down = FontAction("FontDown" + suffix, "\uE74B", T("下移", "下移", "Move down"), () => move(i, i + 1));
                up.IsEnabled = i > 0;
                down.IsEnabled = i + 1 < order.Count;
                if (order.Count > 1)
                {
                    buttons.Children.Add(up);
                    buttons.Children.Add(down);
                }
                bool reset = regionalDefault != null && order.Count == 1;
                var remove = FontAction("FontRemove" + suffix, reset ? "\uE777" : "\uE711",
                    reset ? T("恢复默认字体", "恢復預設字型", "Restore default font") : T("移除", "移除", "Remove"),
                    () => { order.RemoveAt(i); save(); });
                remove.IsEnabled = !reset || order[i].Name != regionalDefault();
                buttons.Children.Add(remove);
                choice.SelectedItem = order[i];
                choice.SelectionChanged += delegate {
                    var pick = choice.SelectedItem as ScriptFont;
                    if (pick == null || pick == order[i]) return;
                    int existing = order.IndexOf(pick);
                    if (existing >= 0) { move(existing, i); return; }
                    order[i] = pick;
                    if (regionalChoices != null) { save(); return; }
                    remove.IsEnabled = !reset || pick.Name != regionalDefault();
                    ShowFontState(status, suffix, pick);
                    write(String.Join("\t", order.Select(x => x.Name)));
                    preview();
                };
                return choice;
            };
            var add = Button("Add" + id, id == "Cjk" ? T("+ 备选字体", "+ 備用字型", "+ Add fallback") :
                T("+ 添加字体", "+ 新增字型", "+ Add font"), () => {
                var choice = row(order.Count);
                choice.ItemsSource = fonts.Except(order).Where(f => regionalChoices == null ||
                    !order.Any(p => p.FamilyLabel == f.FamilyLabel)).ToList();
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
                if (regionalChoices != null) fonts = regionalChoices();
                if (regionalChoices != null || byName.Count == 0)
                    byName = fonts.ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);
                if (extra != null)
                {
                    selector.Children.Clear();
                    extra(selector);
                }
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
