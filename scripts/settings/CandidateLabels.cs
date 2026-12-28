// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Stellae.Settings
{
    internal sealed partial class Center
    {
        // The draft stores mode, baseline policy and the last independent face.
        private Action LabelFontCard(Dictionary<string, ScriptFont> fonts, string[] draft,
            Func<string> cjk, Func<string> regionalDefault, Action changed)
        {
            var panel = Card(9, 7);
            var title = Text(T("候选编号", "候選序號", "Candidate labels"), 15, "#172839", true);
            title.Width = 142;
            var choice = new ComboBox { Style = StyleOf("GroupList"), IsTextSearchEnabled = true,
                IsSynchronizedWithCurrentItem = false, VerticalAlignment = VerticalAlignment.Center,
                ItemsSource = fonts.Values.OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToArray() };
            Identify(choice, "LabelFont", title.Text);
            var status = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var line = new DockPanel();
            DockPanel.SetDock(title, Dock.Left);
            line.Children.Add(title);
            line.Children.Add(Row(choice, status));
            panel.Children.Add(line);

            var toggles = new WrapPanel { Margin = new Thickness(0, 5, 0, 1) };
            Func<string, string, CheckBox> toggle = (id, text) => {
                var button = new CheckBox { Content = text, Margin = new Thickness(0, 4, 24, 5),
                    VerticalContentAlignment = VerticalAlignment.Center };
                Identify(button, id, text);
                toggles.Children.Add(button);
                return button;
            };
            var follow = toggle("LabelFollowCjk", T("跟随 CJK 字体", "跟隨 CJK 字型", "Follow CJK font"));
            var align = toggle("LabelAutoBaseline", T("自动对齐基线", "自動對齊基線", "Auto-align baseline"));
            panel.Children.Add(toggles);
            var words = new[] { "花", "化", "瓜", "碰撞", "力微任重" };
            var sample = new StackPanel { Orientation = Orientation.Horizontal };
            Identify(sample, "PreviewLabel", String.Join("  ", words.Select((word, i) => (i + 1) + "." + word)));
            panel.Children.Add(new Border { Background = ColorBrush("#F2F7FB"), CornerRadius = new CornerRadius(7),
                Height = 44, Margin = new Thickness(0, 2, 0, 0),
                Child = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly,
                    Margin = new Thickness(10, 2, 10, 4), Child = sample } });
            var note = Note("", 4);
            Identify(note, "FallbackLabel", "Fallback");
            panel.Children.Add(note);

            bool rendering = false;
            RoutedEventHandler changeFollow = delegate {
                if (rendering) return;
                draft[0] = follow.IsChecked == true ? "follow" : "custom";
                if (draft[0] == "custom" && draft[2] == "@default") draft[2] = regionalDefault();
                changed();
            };
            RoutedEventHandler changeAlign = delegate {
                if (rendering) return;
                draft[1] = align.IsChecked == true ? "auto" : "layout";
                changed();
            };
            follow.Checked += changeFollow;
            follow.Unchecked += changeFollow;
            align.Checked += changeAlign;
            align.Unchecked += changeAlign;
            choice.SelectionChanged += delegate {
                var font = choice.SelectedItem as ScriptFont;
                if (rendering || !choice.IsEnabled || font == null) return;
                draft[2] = font.Name;
                changed();
            };

            return () => {
                var stack = ScriptFont.Parse(cjk()).Concat(new[] { regionalDefault(), "Microsoft YaHei", "Segoe UI" })
                    .Distinct(StringComparer.OrdinalIgnoreCase).Select(n => fonts[n]).ToArray();
                bool linked = draft[0] == "follow", auto = draft[1] == "auto";
                var selected = linked ? stack[0] : fonts[draft[2] == "@default" ? regionalDefault() : draft[2]];
                rendering = true;
                follow.IsChecked = linked;
                align.IsChecked = auto;
                choice.IsEnabled = !linked;
                choice.Opacity = linked ? 0.65 : 1;
                choice.SelectedItem = selected;
                choice.ToolTip = selected.Name;
                rendering = false;
                ShowFontState(status, "Label", selected);
                var numbers = new[] { selected }.Concat(stack).Distinct().ToArray();
                var substitutes = new List<string>();
                sample.Children.Clear();
                int index = 0;
                foreach (var word in words)
                {
                    var digits = Text("", 23);
                    digits.Margin = new Thickness(index == 0 ? 0 : 18, 0, 0, 0);
                    sample.Children.Add(digits);
                    foreach (char c in (++index).ToString() + ".")
                    {
                        var face = numbers.FirstOrDefault(f => f.Covers(c)) ?? numbers.Last();
                        if (face != selected && !substitutes.Contains(face.Name)) substitutes.Add(face.Name);
                        digits.Inlines.Add(new Run(c.ToString()) { FontFamily = face.Family ?? new FontFamily("Segoe UI") });
                    }
                    // Runs in one line share a baseline. Independent line boxes reproduce the old centering.
                    var text = auto ? digits : Text("", 23);
                    if (!auto) sample.Children.Add(text);
                    foreach (var c in word)
                    {
                        var face = stack.FirstOrDefault(f => f.Covers(c));
                        text.Inlines.Add(new Run(c.ToString()) { FontFamily = face == null ?
                            new FontFamily("Microsoft YaHei") : face.Family });
                    }
                }
                note.Visibility = substitutes.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
                note.Text = T("编号回退到 ", "序號改用 ", "Label fallback to ") + String.Join(", ", substitutes);
            };
        }
    }
}
