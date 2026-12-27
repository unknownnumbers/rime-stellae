// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Stellae.Settings;

namespace Stellae.Settings
{
    internal sealed partial class Center
    {
        internal bool WorkingNow { get { return busy; } }
        internal bool ChangedNow { get { return dirty; } }
        internal string Notice { get { return status.Text; } }
        internal void ResetPage() { LoadPage(); }
        internal void ReviewFonts(FontAsset.UserFile[] files, Func<string, bool> confirm)
        {
            int keep = appearanceTab == "Library" ? 1 : 0;
            body.Children.RemoveRange(keep, body.Children.Count - keep);
            actions.Children.Clear();
            ShowFontLibrary(new FontCatalog(files), confirm);
        }
    }
}

internal class DemoPlatform : Platform
{
    internal string Fixture;
    internal Preferences Data;
    internal string[] LastArgs;
    private string[] scriptFonts = ScriptFont.Defaults();
    internal override string[] ReadScriptFonts() { return (string[])scriptFonts.Clone(); }
    internal override void SetScriptFonts(string[] names) { scriptFonts = (string[])names.Clone(); }
    internal override Preferences Read() { return Data.Copy(); }
    internal override IEnumerable<FontFamily> PreviewFamilies()
    {
        return Fonts.GetFontFamilies(new Uri(Fixture + "\\"), "./NotoSansCJK-Regular.ttc");
    }
    internal override Result Run(string file, params string[] args)
    {
        LastArgs = args;
        if (args[0] == "/languages")
            return new Result { Output = "fr-FR\tFrench (France)\nzh-CN\t中文 (简体)\nzh-HK\t" +
                (Data.Language == "eng" ? "Chinese (Traditional, Hong Kong SAR)" : "中文 (香港)") };
        if (args[0] == "/themes")
            return new Result { Output = File.ReadAllText(Path.Combine(Fixture, "themes.tsv")) };
        if (args[0] == "/dict" && args[1] == "list")
            return new Result { Output = "cn_stellae\njp_stellae" };
        if (args[0] == "/deploy" || args[0] == "/deploy-appearance") return new Result();
        if (file == Setup)
        {
            foreach(var arg in args)
            {
                if (arg.StartsWith("/glyph:")) Data.Glyph = arg.Substring(7);
                else if (arg == "/t") Data.Output = "TC";
                else if (arg == "/s") Data.Output = "SC";
                else if (arg.StartsWith("/group:")) Data.Group = arg.Substring(7);
                else throw new Exception(arg);
            }
            return new Result();
        }
        throw new Exception("Unexpected operation");
    }
}

internal static class SettingsSurface
{
    private static Center center;
    private static string output;
    private static int width = 976, height = 674;
    private static void Pump()
    {
        var watch = Stopwatch.StartNew();
        do
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
            if (watch.ElapsedMilliseconds > 480000) throw new Exception("waiting on UI");
        } while (center.WorkingNow);
        if (center.Notice.Contains("错误") || center.Notice.Contains("操作未完成") || center.Notice.StartsWith("Could not"))
            throw new Exception(center.Notice);
    }
    private static void Capture(string name)
    {
        Pump();
        var surface = (FrameworkElement)center.Window.Content;
        surface.Measure(new Size(width, height));
        surface.Arrange(new Rect(0, 0, width, height));
        surface.UpdateLayout();
        var render = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        render.Render(surface);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(render));
        using (var file = File.Create(Path.Combine(output, name + ".png"))) encoder.Save(file);
        Console.WriteLine(name + "  " + center.Notice);
    }
    private static FrameworkElement Find(DependencyObject parent, string id)
    {
        if (AutomationProperties.GetAutomationId(parent) == id) return parent as FrameworkElement;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); ++i)
        {
            var found = Find(VisualTreeHelper.GetChild(parent, i), id);
            if (found != null) return found;
        }
        return null;
    }
    private static T Control<T>(string id) where T : FrameworkElement
    {
        T element = (T)Find((DependencyObject)center.Window.Content, id);
        if (element == null) throw new Exception(id + " missing");
        return element;
    }
    private static void CheckExtras(Platform api)
    {
        center = new Center(api);
        center.ExtraOptions(true, delegate { });
        Capture("standard-options");
        foreach (var id in new[] { "math", "physics", "computer", "poetry_mini", "poetry_standard" }
            .Concat(FontAsset.All.Where(asset => !asset.Core).Select(asset => asset.Id)))
            if (Control<CheckBox>("Extra_" + id).IsChecked == true) throw new Exception("Optional item preselected " + id);
        var small = Control<CheckBox>("Extra_poetry_mini");
        var full = Control<CheckBox>("Extra_poetry_standard");
        small.IsChecked = true;
        small.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
        full.IsChecked = true;
        full.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
        if (small.IsChecked == true || full.IsChecked != true) throw new Exception("poetry edition selection");
        center = new Center(api);
        center.Navigate(6);
        Capture("font-library");
        foreach (var asset in FontAsset.All)
            Control<CheckBox>("Manage_" + asset.Id);
        if (File.Exists(FontAsset.LocalPack))
        {
            FontAsset.Open(FontAsset.LocalPack);
            center.Navigate(2);
            Capture("bundled-packs");
            foreach (string id in new [] { "math", "physics", "computer", "poetry_mini", "poetry_standard" })
            {
                if (Pack.Open(Center.OfflineDictionary(id)).Edition != id || Control<CheckBox>("Use_" + id).IsChecked == true)
                    throw new Exception("unexpected dictionary state " + id);
            }
        }
    }

    // Exercise Windows-owned rows without installing or removing any system font.
    private static void CheckExternalFonts(Platform api)
    {
        string id = "StellaeFontTest-" + Guid.NewGuid().ToString("N");
        string folder = Directory.CreateDirectory(Path.Combine(output, id)).FullName;
        string first = Path.Combine(folder, "renamed.otf"), second = Path.Combine(folder, "second.otf");
        string source = Path.Combine(FontAsset.Library, "lmroman10-regular.otf");
        string subkey = @"Software\" + id;
        try
        {
            File.Copy(source, first);
            File.Copy(source, second);
            using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(subkey))
            {
                key.SetValue("first", first);
                key.SetValue("second", second);
                key.SetValue("outside", source);
                var files = FontAsset.UserFiles(key, folder).ToArray();
                if (files.Length != 2 || files.Any(f => f.Managed || f.Font.Id != "roman"))
                    throw new Exception("per-user font identification");
                center = new Center(api);
                string prompt = null;
                center.ReviewFonts(files, text => { prompt = text; return false; });
                Capture("windows-font");
                var check = Control<CheckBox>("Manage_roman");
                var state = Control<TextBlock>("FontState_roman");
                if (!check.IsEnabled || check.IsChecked != true || !state.Text.EndsWith(" (Windows)"))
                    throw new Exception("external font state");
                check.IsChecked = false;
                check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                if (!state.Text.EndsWith(" (Windows)") || !center.ChangedNow) throw new Exception("pending removal");
                Control<Button>("ApplyFontPack").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (prompt == null || !prompt.Contains("Latin Modern Roman 10 (Windows)") ||
                    !prompt.Contains("Regular") || !files.All(f => f.Matches(key)))
                    throw new Exception("cancelling the external font warning");
                key.SetValue(files[1].Name, source);
                try { FontAsset.Unregister(key, files); throw new Exception("stale font removal accepted"); }
                catch (IOException) { if (!files[0].Matches(key)) throw; }
                key.SetValue(files[1].Name, files[1].FilePath);
                if (!FontAsset.Unregister(key, files) || key.ValueCount != 1 || File.Exists(first) ||
                    File.Exists(second) || !File.Exists(source)) throw new Exception("external file removal scope");
                if (!files[0].Font.Available())
                {
                    center = new Center(api);
                    center.Navigate(6);
                    Capture("roman-available");
                    check = Control<CheckBox>("Manage_roman");
                    if (!check.IsEnabled || check.IsChecked == true) throw new Exception("Roman reinstallation blocked");
                    check.IsChecked = true;
                    check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                    Capture("roman-reinstall");
                    if (!center.ChangedNow || !Control<Button>("ApplyFontPack").IsEnabled)
                        throw new Exception("Roman reinstallation not staged");
                    Control<Button>("RevertFontPack").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Pump();
                }
            }
        }
        finally
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(subkey, false);
            File.Delete(first);
            File.Delete(second);
            Directory.Delete(folder);
        }
    }

    private static void TestFontCycle(Platform api, bool cold, bool reinstallFirst)
    {
        if (Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") != "github-hosted")
            throw new Exception("The font test requires a disposable runner.");
        var core = FontAsset.All.Where(f => f.Core).ToArray();
        if (!core.All(f => f.Managed())) throw new Exception("Three bundled fonts required");
        var selected = api.ReadScriptFonts();
        center = new Center(api);
        center.Window.ShowActivated = false;
        center.Window.ShowInTaskbar = false;
        center.Window.Show();
        center.Navigate(cold ? 6 : 5);
        Capture(reinstallFirst ? "combined-library" : cold ? "cold-library" : "before");
        for (int i = 0; i < (cold ? 2 : 4); ++i)
        {
            bool install = (i % 2) != 0;
            string stage = (reinstallFirst ? "combined-" : cold ? "cold-" : "") + (i + 1) + (install ? "-reinstalled" : "-removed");
            Console.WriteLine(stage + " open library");
            bool useLink = i == 1 && !reinstallFirst;
            if (useLink)
            {
                var link = Control<TextBlock>("ScriptStatusLatin0").Inlines.OfType<System.Windows.Documents.Hyperlink>().Single();
                link.RaiseEvent(new RoutedEventArgs(System.Windows.Documents.Hyperlink.ClickEvent));
                Capture(cold ? "cold-review" : "install-review");
                if (!center.ChangedNow || Control<CheckBox>("Manage_roman").IsChecked != true || core.Any(a => a.Managed()))
                    throw new Exception("Install must stage the selected font without applying it");
            }
            else Control<RadioButton>("AppearanceLibrary").IsChecked = true;
            Pump();
            // Leave the real tab selection and Apply handler intact. Only the
            // confirmation dialog is answered by the fixture.
            if (!install)
            {
                var managed = FontAsset.UserFiles().Where(f => f.Font.Core && f.Managed).ToArray();
                if (managed.Length != core.Length) throw new Exception("Unexpected font registration");
                center.ReviewFonts(managed, text => true);
                Pump();
            }
            foreach (var asset in core)
            {
                var box = Control<CheckBox>("Manage_" + asset.Id);
                if (useLink && asset.Id == "roman") continue;
                if (!box.IsEnabled || box.IsChecked == install) throw new Exception("Cannot change " + asset.Family);
                box.IsChecked = install;
                box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            }
            Console.WriteLine(stage + " apply");
            Control<Button>("ApplyFontPack").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
            Console.WriteLine("Apply result " + center.Notice);
            bool stayInLibrary = reinstallFirst && !install;
            if (!stayInLibrary)
            {
                Console.WriteLine(stage + " switch to Script fonts");
                Control<RadioButton>("AppearanceFonts").IsChecked = true;
            }
            Capture(stage);
            if (!center.Window.IsVisible || center.ChangedNow || !selected.SequenceEqual(api.ReadScriptFonts()))
                throw new Exception("Window closed or script choices changed");
            foreach (var font in core)
            {
                bool exists = File.Exists(font.InstalledPath);
                Console.WriteLine(font.Id + " registered=" + font.Managed() + " file=" + exists + " DirectWrite=" + font.Available());
            }
            if (core.Any(f => f.Managed() != install || f.Available() != install || File.Exists(f.InstalledPath) != install))
                throw new Exception(stage + " default font state differs from the requested state");
            if (stayInLibrary) continue;
            foreach (string group in new[] { "Latin", "Greek", "Math" })
            {
                var picked = (ScriptFont)Control<ComboBox>("Font" + group + "0").SelectedItem;
                var status = Control<TextBlock>("ScriptStatus" + group + "0").Text;
                var preview = Control<TextBlock>("Preview" + group);
                var backup = Control<TextBlock>("Fallback" + group);
                Console.WriteLine(group + " " + status + " preview " + preview.FontFamily.Source);
                if (!status.StartsWith(install ? "Installed" : "Missing") ||
                    preview.FontFamily.Source.EndsWith(picked.Name) != install ||
                    (!install && backup.Visibility != Visibility.Visible))
                    throw new Exception("Stale font status or preview for " + group);
                if (!install && preview.Inlines.OfType<System.Windows.Documents.Run>().Any(
                        r => r.FontFamily.Source.EndsWith(picked.Name)))
                    throw new Exception("A removed typeface is still being drawn");
            }
            if (!install && i == 2)
            {
                var stack = (string[])selected.Clone();
                stack[0] += "\tArial";
                api.SetScriptFonts(stack);
                center.Navigate(5);
                Capture("ordered-fallback");
                if (Control<TextBlock>("PreviewLatin").FontFamily.Source != "Arial" ||
                    !Control<TextBlock>("FallbackLatin").Text.Contains("Arial") || !api.ReadScriptFonts().SequenceEqual(stack))
                    throw new Exception("Fallback list order changed");
                api.SetScriptFonts(selected);
                center.Navigate(5);
                Pump();
            }
            Console.WriteLine(stage + " passed");
        }
        center.Window.Close();
    }

    private static void CheckFonts(Platform api)
    {
        center.Navigate(5);
        Capture("script-fonts");
        var math = Control<TextBlock>("PreviewMath");
        var radical = math.Inlines.OfType<System.Windows.Documents.Run>().Single(r => r.Text == "\u221A");
        var offset = (TranslateTransform)radical.TextEffects.Single().Transform;
        if (Math.Abs(offset.Y / math.FontSize + 0.71) > 0.01) throw new Exception("radical baseline");
        var groups = new[] { "Latin", "Greek", "Math" };
        var picks = new[] { "Times New Roman", "Segoe UI", "Segoe UI Symbol" };
        var defaults = ScriptFont.Defaults();
        if (!defaults.SequenceEqual(new[] { "Latin Modern Roman 10", "Latin Modern Math", "Latin Modern Math" }))
            throw new Exception("expected one installed default per group");
        var expected = (string[])picks.Clone();
        for (int i = 0; i < groups.Length; ++i)
        {
            var list = Control<ComboBox>("Font" + groups[i] + "0");
            var sample = Control<TextBlock>("Preview" + groups[i]);
            if (!sample.FontFamily.Source.EndsWith(defaults[i]))
                throw new Exception("initial font " + sample.FontFamily.Source);
            list.SelectedItem = list.Items.Cast<ScriptFont>().First(f => f.Name == picks[i]);
            if (sample.FontFamily.Source != picks[i] || !center.ChangedNow ||
                !api.ReadScriptFonts().SequenceEqual(defaults)) throw new Exception("script preview");
        }
        Capture("script-preview");
        if (math.Inlines.OfType<System.Windows.Documents.Run>().Any(r => r.TextEffects.Count > 0))
            throw new Exception("unexpected shift in Segoe UI Symbol");
        Control<Button>("AddGreek").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Capture("script-add");
        var extra = Control<ComboBox>("FontGreek1");
        extra.SelectedItem = extra.Items.Cast<ScriptFont>().First(f => f.Name == "Latin Modern Math");
        Capture("script-added");
        Control<Button>("FontUpGreek1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Capture("script-moved");
        if (!Control<TextBlock>("PreviewGreek").FontFamily.Source.EndsWith("Latin Modern Math"))
            throw new Exception("font order");
        Control<Button>("FontRemoveGreek0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Capture("script-single");
        Control<Button>("FontRemoveGreek0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Capture("script-inherit");
        Control<Button>("UndoScriptFonts").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Capture("script-revert");
        if (center.ChangedNow || !api.ReadScriptFonts().SequenceEqual(defaults))
            throw new Exception("revert script font choices");
        for (int i = 0; i < groups.Length; ++i)
        {
            var list = Control<ComboBox>("Font" + groups[i] + "0");
            list.SelectedItem = list.Items.Cast<ScriptFont>().First(f => f.Name == picks[i]);
        }
        Control<Button>("AddGreek").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Capture("script-add-second");
        extra = Control<ComboBox>("FontGreek1");
        extra.SelectedItem = extra.Items.Cast<ScriptFont>().First(f => f.Name == "Cambria Math");
        Capture("script-second");
        Control<Button>("FontDownGreek0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        expected[1] = "Cambria Math\t" + picks[1];
        Capture("script-reorder");
        Control<Button>("ApplyScriptFonts").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Capture("script-saved");
        if (center.ChangedNow || !api.ReadScriptFonts().SequenceEqual(expected))
            throw new Exception("persist script font choices");
        for (int i = 0; i < groups.Length; ++i)
            if (Control<TextBlock>("Preview" + groups[i]).FontFamily.Source != expected[i].Split('\t')[0])
                throw new Exception("reload script font choices");
        Control<Button>("DefaultScriptFonts").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Control<Button>("ApplyScriptFonts").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Capture("script-restored");
        if (center.ChangedNow || !api.ReadScriptFonts().SequenceEqual(defaults))
            throw new Exception("script font defaults");
    }

    private static void Installed(string zip)
    {
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true" ||
            Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") != "github-hosted")
            throw new Exception("Installed runs require a disposable runner.");
        var api = new Platform();
        var initial = api.Read();
        if (initial.Output != "SC" || initial.Glyph != "SC" || !initial.Group.EndsWith("-HK"))
            throw new Exception("fresh defaults");
        CheckExtras(api);
        CheckExternalFonts(api);
        if (!File.Exists(FontAsset.LocalPack)) throw new Exception("Missing Standard pack");
        var trialFont = FontAsset.All.Single(f => f.Id == "inconsolata");
        if (!trialFont.Available())
        {
            trialFont.Install(FontAsset.LocalPack);
            if (!trialFont.Managed() || !trialFont.Available()) throw new Exception("optional font installation");
            FontAsset.Remove(FontAsset.UserFiles().Where(f => f.Font == trialFont && f.Managed).ToArray());
            if (trialFont.Managed()) throw new Exception("optional font removal");
        }
        center = new Center(api);
        CheckFonts(api);
        center.Navigate(0);
        Capture("fresh-input");
        var groups = Control<ComboBox>("WindowsLanguage");
        if (groups.SelectedIndex < 0 || groups.Items.Count < 100) throw new Exception("native language list");
        foreach (var glyph in new[] { "SC", "TC", "HK", "JP", "KR" })
        {
            Control<RadioButton>("Glyph" + glyph).IsChecked = true;
            Capture("sample-" + glyph);
            if (!Control<TextBlock>("GlyphPreview").FontFamily.Source.EndsWith("CJK " + glyph))
                throw new Exception("missing face " + glyph);
            if (!api.Read().Matches(initial)) throw new Exception("preview wrote settings");
        }
        Control<RadioButton>("GlyphHK").IsChecked = true;
        Control<RadioButton>("OutputTC").IsChecked = true;
        Control<Button>("SaveInput").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Capture("saved-input");
        var saved = api.Read();
        if (center.ChangedNow || saved.Glyph != "HK" || saved.Output != "TC" || saved.Group != initial.Group)
            throw new Exception("independent output and glyph save");

        center.Navigate(1);
        Capture("themes");
        Control<RadioButton>("AppearanceFonts").IsChecked = true;
        Capture("script-entry");
        Control<RadioButton>("AppearanceThemes").IsChecked = true;
        Pump();
        foreach (string id in new[]{"reference_gray", "stellae_sakura", "stellae_lavender", "stellae_night", "stellae_crimson", "stellae_mono"})
            Control<RadioButton>("Theme_" + id);
        Control<RadioButton>("Theme_stellae_night").IsChecked = true;
        Control<Button>("ApplyTheme").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Capture("night");
        if (center.ChangedNow || Control<RadioButton>("Theme_stellae_night").IsChecked != true)
            throw new Exception("theme save");
        center.Navigate(2);
        Capture("packs");
        var pack = Pack.Open(zip);
        center.StagePacks(new [] { pack });
        Capture("selected");
        Control<Button>("ApplyPacks").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Capture("deployed");
        string cn = Path.Combine(saved.Folder, "build", "cn_stellae.schema.yaml");
        if (center.ChangedNow || !pack.Same(Pack.Installed(saved.Folder, pack.Id)) ||
            !File.ReadAllText(cn).Contains("stellae_dlc_" + pack.Id)) throw new Exception("pack not active");
        Pack.Apply(saved.Folder, new[] { new Pack.Change(pack, null) }, () => api.Run(Platform.Deployer, "/deploy").Exit == 0);
        center.ResetPage();
        Capture("removed");
        if (Pack.Installed(saved.Folder, pack.Id) != null || File.ReadAllText(cn).Contains("stellae_dlc_" + pack.Id))
            throw new Exception("pack still active after removal");
        center.Navigate(3);
        Capture("dictionaries");
        Control<Button>("Restore");
        center.Navigate(4);
        Capture("tools");
        Control<Button>("Schemes");
        if (!api.Read().Matches(saved)) throw new Exception("an unrelated page changed input preferences");
    }

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            new Application();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            string fixture = Path.GetFullPath(args[0]);
            string language = args[1];
            output = Path.Combine(fixture, "views-" + language);
            Directory.CreateDirectory(output);
            if (language == "installed") { Installed(args[2]); return 0; }
            if (args.Length >= 4) { width = Int32.Parse(args[2]); height = Int32.Parse(args[3]); }
            string user = Path.Combine(fixture, "synthetic-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(user);
            var api = new DemoPlatform { Fixture = fixture, Data = new Preferences {
                Language = language, Group = "zh-HK", Output = "SC", Glyph = "SC", Folder = user
            }};
            if (args.Contains("--font-cycle"))
            {
                TestFontCycle(api, !args.Contains("--warm"), args.Contains("--combined"));
                Directory.Delete(user);
                return 0;
            }
            if (args.Contains("--font-library"))
            {
                CheckExternalFonts(api);
                Directory.Delete(user);
                return 0;
            }
            CheckExtras(api);
            center = new Center(api);
            CheckFonts(api);
            if (args.Contains("--fonts")) { Directory.Delete(user); return 0; }
            center.Navigate(0);
            Capture("input-SC");
            foreach (var glyph in new[] { "TC", "HK", "JP", "KR" })
            {
                Control<RadioButton>("Glyph" + glyph).IsChecked = true;
                Capture("input-" + glyph);
                if (!Control<TextBlock>("GlyphPreview").FontFamily.Source.EndsWith("CJK " + glyph)) throw new Exception("glyph " + glyph);
                if (api.Data.Glyph != "SC" || !center.ChangedNow) throw new Exception("unexpected write");
            }
            Control<RadioButton>("OutputTC").IsChecked = true;
            Control<ComboBox>("WindowsLanguage").SelectedIndex = 0;
            Control<Button>("SaveInput").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
            if (api.Data.Group != "fr-FR" || api.Data.Output != "TC" || api.Data.Glyph != "KR" || center.ChangedNow)
                throw new Exception("combined save");
            center.Navigate(1);
            Capture("themes");
            Control<RadioButton>("AppearanceFonts").IsChecked = true;
            Capture("script-entry");
            Control<RadioButton>("AppearanceThemes").IsChecked = true;
            Pump();
            Control<RadioButton>("Theme_stellae_night").IsChecked = true;
            if (!center.ChangedNow) throw new Exception("theme not selectable");
            Control<RadioButton>("Theme_reference_gray").IsChecked = true;
            center.Navigate(2);
            Capture("packs");
            var packs = Directory.GetFiles(Path.Combine(fixture, "packs"), "stellae-dlc-*.zip").Select(Pack.Open).ToArray();
            center.StagePacks(packs);
            Capture("packs-selected");
            var mini = Control<CheckBox>("Use_poetry_mini");
            mini.IsChecked = true;
            mini.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Control<Button>("ApplyPacks").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Capture("packs-installed");
            if (!Pack.Installed(user, "poetry").Mini || center.ChangedNow) throw new Exception("apply packs");
            center.Navigate(3);
            Capture("dictionaries");
            center.Navigate(4);
            Capture("tools");
            Directory.Delete(user, true);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.GetBaseException().Message);
            Console.Error.WriteLine(ex.StackTrace);
            return 1;
        }
    }
}
