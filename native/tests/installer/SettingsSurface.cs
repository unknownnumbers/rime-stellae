// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
    internal Action<PackProgress> Observe;
    internal int Switches;
    internal override void ApplyPacks(string user, IList<Pack.Change> plan, Action<PackProgress> report)
    {
        if (Observe == null) { Pack.Apply(user, plan, () => true); return; }
        base.ApplyPacks(user, plan, p => { report(p); Observe(p); });
    }
    internal override void ActivatePacks(Action swap)
    {
        string key = "StellaeTest-" + Guid.NewGuid().ToString("N");
        string pipe = Environment.UserName + "\\" + key;
        using (var server = new NamedPipeServerStream(pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Message))
        using (var client = new NamedPipeClientStream(".", pipe, PipeDirection.InOut, PipeOptions.Asynchronous))
        {
            var peer = Task.Run(() => {
                server.WaitForConnection();
                foreach (int command in new[] { 0x8009, 0x800A })
                {
                    byte[] data = new byte[12];
                    if (server.Read(data, 0, 12) != 12 || BitConverter.ToInt32(data, 0) != command)
                        throw new Exception("Unexpected maintenance command");
                    Mutex gate;
                    bool paused = Mutex.TryOpenExisting(key, out gate);
                    if (paused) gate.Dispose();
                    if (paused != (command == 0x8009)) throw new Exception("Maintenance mutex lifetime");
                    server.Write(new byte[4], 0, 4);
                }
            });
            client.Connect(1500);
            try { SwitchPacks(client, key, swap); }
            finally { if (!peer.Wait(20000)) throw new Exception("No resume after swap"); }
            ++Switches;
        }
    }
    private string[] scriptFonts = ScriptFont.Defaults();
    private string[] labelSettings = LabelDefaults();
    internal override string[] ReadCandidateLabels() { return (string[])labelSettings.Clone(); }
    internal override void SetCandidateLabels(string[] value) { labelSettings = (string[])value.Clone(); }
    internal override string[] ReadScriptFonts() { return (string[])scriptFonts.Clone(); }
    internal override void SetScriptFonts(string[] names) { scriptFonts = (string[])names.Clone(); }
    internal override Preferences Read() { return Data.Copy(); }
    internal FontAsset.UserFile[] FontFiles;
    internal override FontCatalog ReadFonts(string[] selections = null)
    {
        if (FontFiles != null) return new FontCatalog(FontFiles, selections);
        return base.ReadFonts(selections);
    }
    internal override Result Run(string file, params string[] args)
    {
        if (Observe != null && file == "StellaeSettings.exe" && args[0] == "/compile-packs")
            return base.Run(file, args);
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
        Render(name);
    }
    private static void Render(string name)
    {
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
    private static void CheckCollections(Platform api)
    {
        center = new Center(api);
        center.Navigate(6);
        Pump();
        string prompt = "";
        var files = FontAsset.Singles.Select(f => new FontAsset.UserFile(f, f.Id, f.InstalledPath, "", true)).ToArray();
        center.ReviewFonts(files, text => { prompt = text; return false; });
        Render("single-fonts");
        Action<CheckBox> toggle = box => {
            box.IsChecked = box.IsChecked != true;
            box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
        };
        Func<FontAsset, CheckBox> boxFor = f => Control<CheckBox>("Manage_" + f.Id);
        foreach (var collection in FontAsset.Optional.Where(f => f.Families.Length > 1))
        {
            var old = files.Where(f => collection.Replaces(f.Font)).Select(f => f.Font).ToArray();
            var next = boxFor(collection);
            if (old.Length == 0 || next.IsChecked == true || !next.IsEnabled) throw new Exception(collection.Id);
            toggle(next);
            if (files.Any(f => boxFor(f.Font).IsChecked == old.Contains(f.Font)))
                throw new Exception("Unexpected selection " + collection.Family);
            prompt = "";
            Control<Button>("ApplyFontPack").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (old.Any(f => !prompt.Contains(f.Family))) throw new Exception("Missing retirement confirmation");
            toggle(next);
            if (old.Any(f => boxFor(f).IsChecked != true) || center.ChangedNow)
                throw new Exception("Standalone check did not revert");
            toggle(boxFor(old[0]));
            toggle(next);
            toggle(next);
            if (boxFor(old[0]).IsChecked != false) throw new Exception("Manual choice changed");
            toggle(boxFor(old[0]));
            Console.WriteLine("PASS " + collection.Family + " replacement, confirmation and undo");
        }
        var former = FontAsset.PreviousKai;
        // Include a managed single so this upgrade fixture remains independent
        // of Kai faces already visible through DirectWrite on a developer PC.
        var standalone = files.Single(f => f.Font.Id == "lxgw-wenkai-gb");
        center.ReviewFonts(new[] { new FontAsset.UserFile(former, former.Id, former.InstalledPath, "", true),
            standalone }, text => { prompt = text; return false; });
        Render("kai-upgrade");
        var kai = FontAsset.Optional.Single(f => f.Id == "stellae-kai");
        if (boxFor(kai).IsChecked == true || boxFor(former).IsChecked != true) throw new Exception("Kai initial selection");
        toggle(boxFor(kai));
        if (boxFor(former).IsChecked != true || boxFor(standalone.Font).IsChecked != false)
            throw new Exception("Keep the old collection, only replace the standalone");
        toggle(boxFor(former));
        prompt = "";
        Control<Button>("ApplyFontPack").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (!prompt.Contains(former.Family)) throw new Exception("Previous collection removal must be explicit");
        toggle(boxFor(former));
        toggle(boxFor(kai));
        if (center.ChangedNow) throw new Exception("Kai selection did not revert");
        Console.WriteLine("PASS independent Kai / WenKai selection and removal confirmation");
        var originalPath = Path.Combine(Path.GetDirectoryName(kai.InstalledPath), FontAsset.Kai100);
        if (!new FontAsset.UserFile(kai, "0.100", originalPath, "", true).CanUpdate)
            throw new Exception("Kai 0.100 upgrade missing");
        var oldPath = Path.Combine(Path.GetDirectoryName(kai.InstalledPath), FontAsset.Kai101);
        var existing = new FontAsset.UserFile(kai, "Stellae Kai Regular Collection (OpenType)", oldPath, "", true);
        center.ReviewFonts(new[] { existing }, text => false);
        Render("kai-update");
        var update = Control<CheckBox>("Update_stellae-kai");
        if (update.IsChecked == true || boxFor(kai).IsChecked != true || center.ChangedNow)
            throw new Exception("Kai update must be opt-in");
        toggle(update);
        if (boxFor(kai).IsChecked != true || !center.ChangedNow || !Control<Button>("ApplyFontPack").IsEnabled)
            throw new Exception("Kai update did not stage");
        Render("kai-update-pending");
        toggle(boxFor(kai));
        if (update.IsEnabled || update.IsChecked == true) throw new Exception("Kai update and removal conflict");
        toggle(boxFor(kai));
        if (center.ChangedNow || !update.IsEnabled) throw new Exception("Kai update did not revert");
        foreach (var file in new[] {
            new FontAsset.UserFile(kai, "current", kai.InstalledPath, "", true),
            new FontAsset.UserFile(kai, "external", oldPath, "", false)
        })
        {
            center.ReviewFonts(new[] { file }, text => false);
            if (Find(center.Window.Content as DependencyObject, "Update_stellae-kai") != null)
                throw new Exception("Update offered for current or unmanaged file");
        }
        Console.WriteLine("PASS optional Kai revision, undo, removal, current and Windows copies");
    }

    private static void CheckWenKaiMigration(DemoPlatform api)
    {
        var data = api.Data;
        var initial = api.ReadScriptFonts();
        var fonts = new CjkFonts(data);
        var undo = fonts.Save("LXGW WenKai GB\tNoto Sans CJK SC\tStellae WenKai KR", "SC");
        api.SetScriptFonts(new[] { "Arial\tLXGW WenKai TC", "LXGW WenKai KR", "Latin Modern Math" });
        var task = center.MigrateWenKai(new[] { "LXGW WenKai GB", "LXGW WenKai TC", "Stellae WenKai KR" });
        while (!task.IsCompleted) Pump();
        task.GetAwaiter().GetResult();
        if (new CjkFonts(data).List != "Stellae Kai SC\tNoto Sans CJK SC\tStellae Kai KR" ||
            api.ReadScriptFonts()[0] != "Arial\tStellae Kai TC" || api.ReadScriptFonts()[1] != "LXGW WenKai KR")
            throw new Exception("WenKai preference migration");
        undo();
        api.SetScriptFonts(initial);
        Console.WriteLine("PASS WenKai selection, untouched KR, fallback order");
    }

    private static void CheckExtras(Platform api, bool fontsOnly = false)
    {
        center = new Center(api);
        center.ExtraOptions(true, delegate { });
        Capture("standard-options");
        foreach (var id in new[] { "math", "physics", "computer", "poetry_mini", "poetry_standard" }
            .Concat(FontAsset.Optional.Select(f => f.Id)))
            if (Control<CheckBox>("Extra_" + id).IsChecked == true) throw new Exception("Optional item preselected " + id);
        if (!FontAsset.All.Where(f => f.Core).Select(f => f.Id).SequenceEqual(new[] { "cjk", "noto-sans", "math-symbols" })
            || !FontAsset.Optional.Any(f => f.Id == "roman")) throw new Exception("Default / optional font split");
        if (FontAsset.Optional.Length != 7 || FontAsset.Optional.Count(f => f.Families.Length > 1) != 5)
            throw new Exception("Expected five CJK collections and two Latin families");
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
            CheckCollections(api);
            if (fontsOnly) return;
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
        string first = Path.Combine(folder, "renamed.ttf"), second = Path.Combine(folder, "second.ttf");
        string source = Path.Combine(FontAsset.Library, "NotoSans-VariableFont_wdth,wght.ttf");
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
                if (files.Length != 2 || files.Any(f => f.Managed || f.Font.Id != "noto-sans"))
                    throw new Exception("per-user font identification");
                center = new Center(api);
                string prompt = null;
                center.ReviewFonts(files, text => { prompt = text; return false; });
                Capture("windows-font");
                var check = Control<CheckBox>("Manage_noto-sans");
                var state = Control<TextBlock>("FontState_noto-sans");
                if (!check.IsEnabled || check.IsChecked != true || !state.Text.EndsWith(" (Windows)"))
                    throw new Exception("external font state");
                check.IsChecked = false;
                check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                if (!state.Text.EndsWith(" (Windows)") || !center.ChangedNow) throw new Exception("pending removal");
                Control<Button>("ApplyFontPack").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (prompt == null || !prompt.Contains("Noto Sans (Windows)") ||
                    !prompt.Contains("Regular") || !files.All(f => f.Matches(key)))
                    throw new Exception("cancelling the external font warning");
                Console.WriteLine("PASS external font identification, selection and cancelled removal");
                key.SetValue(files[1].Name, source);
                try { FontAsset.Unregister(key, files); throw new Exception("stale font removal accepted"); }
                catch (IOException) { if (!files[0].Matches(key)) throw; }
                Console.WriteLine("PASS stale registration rejected");
                key.SetValue(files[1].Name, files[1].FilePath);
                // Previewing metadata can keep a font mapped for the life of the process.
                // Make the busy case deterministic regardless of the Windows font cache.
                using (File.Open(first, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (File.Open(second, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (FontAsset.Unregister(key, files, StellaeCandidateFontNative.NotifyFontChange) ||
                        key.ValueCount != 1 || (string)key.GetValue("outside") != source ||
                        !File.Exists(first) || !File.Exists(second) || !File.Exists(source))
                        throw new Exception("busy external font removal scope");
                }
                Console.WriteLine("PASS busy fonts unregistered and reported as in use");

                // Exercise actual deletion with the same identities on fresh, unmapped copies.
                var free = files.Select(f => {
                    string path = Path.Combine(folder, "free-" + f.Name + ".ttf");
                    File.Copy(source, path);
                    key.SetValue(f.Name, path);
                    return new FontAsset.UserFile(f.Font, f.Name, path, f.Style, false, f.Regular);
                }).ToArray();
                if (!FontAsset.Unregister(key, free, StellaeCandidateFontNative.NotifyFontChange) ||
                    key.ValueCount != 1 || (string)key.GetValue("outside") != source ||
                    free.Any(f => File.Exists(f.FilePath)) || !File.Exists(source))
                    throw new Exception("external file removal scope");
                Console.WriteLine("PASS unlocked copies deleted, original font preserved");
                if (!files[0].Font.Available())
                {
                    center = new Center(api);
                    center.Navigate(6);
                    Capture("noto-available");
                    check = Control<CheckBox>("Manage_noto-sans");
                    if (!check.IsEnabled || check.IsChecked == true) throw new Exception("Noto Sans reinstallation blocked");
                    check.IsChecked = true;
                    check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                    Capture("noto-reinstall");
                    if (!center.ChangedNow || !Control<Button>("ApplyFontPack").IsEnabled)
                        throw new Exception("Noto Sans reinstallation not staged");
                    Control<Button>("RevertFontPack").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Pump();
                }
            }
        }
        finally
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(subkey, false);
            // Do not mask the original test failure with an exception from mapped files.
            if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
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
                if (!center.ChangedNow || Control<CheckBox>("Manage_noto-sans").IsChecked != true || core.Any(a => a.Managed()))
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
                if (useLink && asset.Id == "noto-sans") continue;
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
        if (!defaults.SequenceEqual(new[] { "Noto Sans", "Latin Modern Math", "Latin Modern Math" }))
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
        center.Navigate(5);
        Pump();
        foreach (var glyph in new[] { "SC", "TC", "HK", "JP", "KR" })
        {
            Control<RadioButton>("CjkGlyph" + glyph).IsChecked = true;
            Capture("sample-" + glyph);
            if (!Control<TextBlock>("PreviewCjk").FontFamily.Source.EndsWith("CJK " + glyph))
                throw new Exception("missing face " + glyph);
            if (!api.Read().Matches(initial)) throw new Exception("preview wrote settings");
        }
        Control<RadioButton>("CjkGlyphHK").IsChecked = true;
        Control<Button>("ApplyScriptFonts").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Pump();
        center.Navigate(0);
        Capture("input-HK");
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
        api.ApplyPacks(saved.Folder, new[] { new Pack.Change(pack, null) }, p => { });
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

    private static void CheckCandidateLabels(DemoPlatform api)
    {
        api.Data.Glyph = "TC";
        api.FontFiles = FontAsset.All.Where(f => f.Core || File.Exists(Path.Combine(api.Fixture, f.FileName)))
            .Select(f => new FontAsset.UserFile(f, f.Id, Path.Combine(f.Core ? FontAsset.Library : api.Fixture,
                f.FileName), "", true)).ToArray();
        bool kai = api.FontFiles.Any(f => f.Font.Families.Contains("Stellae Kai TC"));
        string family = kai ? "Stellae Kai" : "Noto Sans CJK";
        string cjk = family + " TC";
        var profile = new CjkFonts(api.Data);
        if (kai) profile.Save(cjk, "TC");
        string[] scripts = api.ReadScriptFonts();
        center = new Center(api);
        center.Navigate(5);
        Capture("label-follow");
        Func<ComboBox> pick = () => Control<ComboBox>("LabelFont");
        Func<string> face = () => ((ScriptFont)pick().SelectedItem).Name;
        Func<CheckBox> follow = () => Control<CheckBox>("LabelFollowCjk");
        Func<CheckBox> align = () => Control<CheckBox>("LabelAutoBaseline");
        Func<StackPanel> preview = () => Control<StackPanel>("PreviewLabel");
        Action<string> click = id => {
            Control<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
        };
        if (follow().IsChecked != true || align().IsChecked != true || pick().IsEnabled ||
            face() != cjk || preview().Children.Count != 5 || center.ChangedNow) throw new Exception("Label defaults");
        Control<RadioButton>("CjkGlyphHK").IsChecked = true;
        if (face() != family + " HK") throw new Exception("Label did not follow the CJK region");
        Control<RadioButton>("CjkGlyphTC").IsChecked = true;
        follow().IsChecked = false;
        if (!pick().IsEnabled) throw new Exception("Label list remains locked");
        pick().SelectedItem = pick().Items.Cast<ScriptFont>().First(f => f.Name == "Arial");
        align().IsChecked = false;
        if (preview().Children.Count != 10 || !center.ChangedNow ||
            !api.ReadCandidateLabels().SequenceEqual(Platform.LabelDefaults())) throw new Exception("Label preview wrote settings");
        Capture("label-custom");
        var label = ((TextBlock)preview().Children[0]).Inlines.OfType<System.Windows.Documents.Run>().ToArray();
        if (label.Length != 2 || label[0].Text != "1" || label[1].Text != "." ||
            label.Any(r => r.FontFamily.Source != "Arial")) throw new Exception("Number and period must use the custom face");
        click("UndoScriptFonts");
        if (face() != cjk || center.ChangedNow || !align().IsChecked.Value) throw new Exception("Label revert");
        follow().IsChecked = false;
        pick().SelectedItem = pick().Items.Cast<ScriptFont>().First(f => f.Name == "Noto Sans");
        align().IsChecked = false;
        click("ApplyScriptFonts");
        if (center.ChangedNow || !api.ReadCandidateLabels().SequenceEqual(new[] { "custom", "layout", "Noto Sans" }) ||
            api.LastArgs[0] != "/deploy-appearance" || !scripts.SequenceEqual(api.ReadScriptFonts()) ||
            new CjkFonts(api.Data).List != cjk) throw new Exception("Independent label preferences");
        follow().IsChecked = true;
        if (face() != cjk || align().IsChecked.Value) throw new Exception("Baseline depends on the font mode");
        click("ApplyScriptFonts");
        follow().IsChecked = false;
        if (face() != "Noto Sans") throw new Exception("Forgot custom font");
        align().IsChecked = true;
        click("ApplyScriptFonts");
        if (preview().Children.Count != 5 || face() != "Noto Sans" || !align().IsChecked.Value)
            throw new Exception("Auto-aligned custom font");
        api.SetCandidateLabels(new[] { "custom", "auto", "Stellae absent test face" });
        center.ResetPage(); Pump();
        if (Control<TextBlock>("FallbackLabel").Visibility != Visibility.Visible ||
            face() != "Stellae absent test face") throw new Exception("Missing font fallback");
        click("DefaultScriptFonts");
        click("ApplyScriptFonts");
        if (!api.ReadCandidateLabels().SequenceEqual(Platform.LabelDefaults()) ||
            !follow().IsChecked.Value || !align().IsChecked.Value || center.ChangedNow)
            throw new Exception("Restore label defaults");
        Console.WriteLine("PASS label preferences, glyph tracking, period, fallback and restore");
    }

    private static void CheckCjk(DemoPlatform api)
    {
        api.Data.Glyph = "TC";
        bool complete = File.Exists(FontAsset.LocalPack);
        Func<string, bool> scOnly = n => n.EndsWith(" SC");
        foreach (var family in CjkFamily.All)
        {
            if (family.Preferred("HK", scOnly) != family.Face("SC") ||
                CjkFonts.ChangeGlyph(family.Face("SC"), "HK", scOnly) != family.Face("SC"))
                throw new Exception("Missing HK variant was selected");
        }
        if (CjkFonts.ChangeGlyph("Source Han Serif SC\tLXGW WenKai TC", "HK", n => true) !=
            "Source Han Serif HC\tLXGW WenKai TC") throw new Exception("Changed an unsupported fallback");
        var files = new List<FontAsset.UserFile>();
        foreach (var asset in FontAsset.All.Where(f => f.Id == "cjk" || (complete && !f.Core)))
        {
            string file = Path.Combine(asset.Core ? FontAsset.Library : api.Fixture, asset.FileName);
            if (!asset.Core)
            {
                using (var zip = System.IO.Compression.ZipFile.OpenRead(FontAsset.LocalPack))
                using (var stream = zip.GetEntry(asset.PathInPack).Open())
                using (var outputFile = File.Create(file)) stream.CopyTo(outputFile);
            }
            files.Add(new FontAsset.UserFile(asset, asset.Id, file, "", true));
        }
        string formerPath = Path.Combine(api.Fixture, FontAsset.PreviousKai.FileName);
        if (File.Exists(formerPath)) files.Add(new FontAsset.UserFile(FontAsset.PreviousKai,
            FontAsset.PreviousKai.Id, formerPath, "", true));
        api.FontFiles = files.ToArray();
        var other = new[] { "Arial\tTimes New Roman", "Latin Modern Math", "Cambria Math" };
        api.SetScriptFonts(other);
        var user = api.Data.Folder;
        string path = Path.Combine(user, "stellae_candidate_font.yaml");
        string custom = Path.Combine(user, "stellae.custom.yaml");
        File.WriteAllText(custom, "patch:\n  style/label_font_point: 14\n");
        center = new Center(api);
        center.Navigate(5);
        Capture("cjk-default");
        Func<int, ComboBox> row = n => Control<ComboBox>("FontCjk" + n);
        Func<int, string> name = n => ((ScriptFont)row(n).SelectedItem).Name;
        Action<string> click = id => {
            Control<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
        };
        if (name(0) != "Noto Sans CJK TC" || center.ChangedNow) throw new Exception("CJK default");
        foreach (string glyph in new[] { "SC", "TC", "HK", "JP", "KR", "TC" })
        {
            Control<RadioButton>("CjkGlyph" + glyph).IsChecked = true;
            if (name(0) != CjkFonts.Default(glyph)) throw new Exception("CJK region " + glyph);
        }
        if (center.ChangedNow || File.Exists(path)) throw new Exception("Preview wrote settings");
        Func<string, ScriptFont> option = label => row(0).Items.Cast<ScriptFont>().Single(f => f.FamilyLabel == label);
        Func<string, RadioButton> glyphButton = code => Control<RadioButton>("CjkGlyph" + code);
        if (complete)
        {
            if (File.Exists(formerPath))
            {
                row(0).SelectedItem = option(CjkFamily.PreviousKai.Label);
                glyphButton("Original").IsChecked = true;
                if (name(0) != "Stellae WenKai" || glyphButton("HK").IsEnabled || glyphButton("JP").IsEnabled)
                    throw new Exception("Previous WenKai variants changed");
                Console.WriteLine("PASS old Original still selectable beside Stellae Kai");
            }
            foreach (var family in CjkFamily.All)
            {
                row(0).SelectedItem = option(family.Label);
                foreach (var code in family.Codes)
                {
                    var button = glyphButton(code);
                    string selected = family.Face(code);
                    if (button.IsEnabled != (selected != null) || (selected != null && (string)button.ToolTip != selected))
                        throw new Exception(family.Label + " availability " + code);
                    if (selected == null) continue;
                    button.IsChecked = true;
                    var choice = (ScriptFont)row(0).SelectedItem;
                    if (choice.Name != selected || !choice.Covers('骨') || choice.FamilyLabel != family.Label)
                        throw new Exception("Failed to select " + selected);
                    var typeface = new Typeface(choice.Family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
                    GlyphTypeface actual;
                    if (!typeface.TryGetGlyphTypeface(out actual) || !actual.Win32FamilyNames.Values.Contains(selected))
                        throw new Exception("Unexpected preview font for " + selected);
                }
            }
            glyphButton("HK").IsChecked = true;
            var kaiChoice = (ScriptFont)row(0).SelectedItem;
            if (!"袚㗎あ한".All(kaiChoice.Covers) || Find(center.Window.Content as DependencyObject, "CjkGlyphOriginal") != null)
                throw new Exception("Kai coverage or region selector");
            Capture("cjk-kai-hk");
            click("ApplyScriptFonts");
            if (name(0) != "Stellae Kai HK" || glyphButton("HK").IsChecked != true ||
                new CjkFonts(api.Data).List != "Stellae Kai HK" || api.Data.Output != "SC")
                throw new Exception("Kai HK did not survive Apply");
            Console.WriteLine("PASS Stellae Kai SC TC HK JP KR WPF faces, HK Apply and fallback coverage");
            click("FontRemoveCjk0");
            glyphButton("TC").IsChecked = true;
            click("ApplyScriptFonts");
            if (File.Exists(path)) throw new Exception("Restoring the five-region default failed");
        }
        var serif = complete ? option("Source Han Serif") : option("Arial");
        click("AddCjk");
        row(1).SelectedItem = serif;
        click("FontUpCjk1");
        if (!complete)
        {
            if (CjkFamily.Regions.Any(code => glyphButton(code).IsEnabled)) throw new Exception("Unmapped font has active variants");
            click("FontDownCjk0");
        }
        glyphButton("HK").IsChecked = true;
        if (!complete) click("FontUpCjk1");
        string hkFace = complete ? "Source Han Serif HC" : serif.Name;
        if (name(0) != hkFace || name(1) != "Noto Sans CJK HK" || File.Exists(path))
            throw new Exception("Family did not follow glyph preview");
        Capture("cjk-order");
        click("ApplyScriptFonts");
        Capture("cjk-applied");
        string expected = hkFace + "\tNoto Sans CJK HK";
        if (new CjkFonts(api.Data).List != expected || api.Data.Glyph != "HK" || api.Data.Group != "zh-HK" ||
            api.Data.Output != "SC" || !other.SequenceEqual(api.ReadScriptFonts()) || center.ChangedNow)
            throw new Exception("CJK persistence");
        var active = File.ReadAllText(path);
        if (!active.Contains(hkFace + ":2E80:9FFF") || !active.Contains("Jigmo3:30000:33479") ||
            active.IndexOf(hkFace + ":1100:11FF") >= active.IndexOf("Noto Sans CJK HK:1100:11FF"))
            throw new Exception("CJK order or extended fallback");
        File.Copy(path, Path.Combine(output, "stellae_candidate_font.yaml"), true);
        click("FontDownCjk0");
        click("UndoScriptFonts");
        if (name(0) != hkFace || center.ChangedNow) throw new Exception("CJK revert");
        if (complete)
        {
            center.Navigate(0);
            Capture("cjk-input");
            foreach (string id in new[] { "CandidateFont", "GlyphHK", "OpenCjkFonts" })
                if (Find(center.Window.Content as DependencyObject, id) != null)
                    throw new Exception("Duplicate CJK control on Input preferences");
            center.Navigate(5);
            Pump();
            glyphButton("JP").IsChecked = true;
            click("ApplyScriptFonts");
            if (name(0) != "Source Han Serif" || name(1) != "Noto Sans CJK JP")
                throw new Exception("Input preference sync");
        }
        else
        {
            click("FontDownCjk0");
            glyphButton("JP").IsChecked = true;
            click("FontUpCjk1");
            click("ApplyScriptFonts");
        }
        row(0).SelectedItem = row(0).Items.Cast<ScriptFont>().First(f => f.Name == "Arial");
        if (CjkFamily.Regions.Any(code => glyphButton(code).IsEnabled))
            throw new Exception("Unmapped font has active variants");
        if (Control<TextBlock>("FallbackCjk").Visibility != Visibility.Visible)
            throw new Exception("Missing glyph did not fall back");
        Capture("cjk-fallback");
        if (complete) click("ApplyScriptFonts");
        if ((complete && api.LastArgs[0] != "/deploy-appearance") || name(0) != "Arial") throw new Exception("Appearance-only deploy");
        click("FontRemoveCjk0");
        if (name(0) != "Noto Sans CJK JP") throw new Exception("CJK primary removal");
        click("ApplyScriptFonts");
        if (File.Exists(path) || !File.ReadAllText(custom).Contains("style/label_font_point: 14") ||
            !api.ReadScriptFonts().SequenceEqual(other)) throw new Exception("Restore inherited regional font");
        Console.WriteLine("PASS CJK primary, fallback, five regions, reordering, apply, revert, input sync, removal");
    }

    private static void PackCycle(DemoPlatform api, string baseline, string offline)
    {
        string user = api.Data.Folder;
        string build = Directory.CreateDirectory(Path.Combine(user, "build")).FullName;
        foreach (string name in new[] { "cn_stellae.table.bin", "cn_stellae.reverse.bin" })
            File.Copy(Path.Combine(baseline, name), Path.Combine(build, name));
        var schema = Path.Combine(build, PackDeployment.Schema);
        File.WriteAllText(schema, "__build_info:\n  timestamps:\n    cn_stellae.custom: 0\n");
        File.WriteAllText(Path.Combine(user, "cn_stellae.custom.yaml"), "patch:\n  translator/initial_quality: 1.875\n");
        string[] fixedFiles = { "cn_stellae.table.bin", "cn_stellae.reverse.bin", "cn_stellae.prism.bin", "jp_v_pc_lookup.prism.bin" };
        foreach (var path in fixedFiles.Skip(2)) File.WriteAllText(Path.Combine(build, path), "untouched");
        var original = fixedFiles.ToDictionary(n => n, n => File.GetLastWriteTimeUtc(Path.Combine(build, n)));
        Func<string, Pack> open = name => Pack.Open(Path.Combine(offline, name + ".zip"));
        var math = open("math");
        var poetry = open("poetry_standard");
        var mini = open("poetry_mini");
        var physics = open("physics");
        var watch = Stopwatch.StartNew();
        int count = 0, perPack = 0;
        double last = 0;
        var phases = new HashSet<PackPhase>();
        Action<PackProgress> observe = p => {
            if (p.Steps < last || p.Steps > p.StepCount || (p.Steps == p.StepCount) != (p.Phase == PackPhase.Done))
                throw new Exception("Progress out of order");
            if (p.Phase == PackPhase.Index)
            {
                if (p.Current != perPack) throw new Exception("Missed index progress");
                if (p.Current != 0) ++count;
                perPack = p.Current == p.Total ? 0 : perPack + 1;
            }
            if (phases.Add(p.Phase) || (p.Phase == PackPhase.Index && p.Current % 8 == 0))
                Console.WriteLine("{0:0.00}s {1} {2}/{3}", watch.Elapsed.TotalSeconds, p.Phase, p.Current, p.Total);
            last = p.Steps;
        };
        center = new Center(api);
        center.Navigate(2);
        Pump();
        var bar = (ProgressBar)center.Window.FindName("Progress");
        api.Observe = p => {
            observe(p);
            center.Window.Dispatcher.Invoke(() => {
                if (!center.WorkingNow || bar.IsIndeterminate || bar.Visibility != Visibility.Visible ||
                    Math.Abs(bar.Value - 100 * p.Steps / p.StepCount) > 0.01)
                    throw new Exception("Progress bar did not follow the worker");
                if (p.Phase == PackPhase.Index && p.Current == 16)
                {
                    if (!center.Notice.Contains("16 / 32")) throw new Exception("Missing counter");
                    Render("indexing");
                }
            });
        };
        center.StagePacks(new[] { math, poetry });
        Control<Button>("ApplyPacks").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Capture("after-packs");
        if (center.ChangedNow || api.Switches != 1 || phases.Count != 5 || count != 33 ||
            bar.Visibility != Visibility.Collapsed || !bar.IsIndeterminate || !File.ReadAllText(schema).Contains("initial_quality: 1.875"))
            throw new Exception("Failed apply: " + center.Notice);
        Func<string[]> tables = () => Directory.GetFiles(build, "stellae_dlc_*.table.bin");
        var built = tables().ToDictionary(path => path, File.GetLastWriteTimeUtc);
        if (built.Count != 33) throw new Exception("Incomplete indexes");
        api.Observe = observe;
        Action<int, Pack.Change[]> apply = (expected, changes) => {
            count = 0; last = 0; phases.Clear(); watch.Restart();
            api.ApplyPacks(user, changes, p => { });
            if (count != expected) throw new Exception("Wrong incremental index count");
        };
        apply(1, new[] { new Pack.Change(null, physics) });
        if (built.Any(x => File.GetLastWriteTimeUtc(x.Key) != x.Value)) throw new Exception("Unrelated index rewritten");
        apply(0, new[] { new Pack.Change(physics, null) });
        if (tables().Length != 33 || File.ReadAllText(schema).Contains("    - stellae_dlc_physics"))
            throw new Exception("Physics not removed");
        var first = Path.Combine(build, "stellae_dlc_poetry_00.table.bin");
        using (File.Open(first, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            bool blocked = false;
            try { apply(32, new[] { new Pack.Change(poetry, mini) }); }
            catch (IOException) { blocked = true; }
            if (!blocked || !poetry.Same(Pack.Installed(user, "poetry")) || tables().Length != 33)
                throw new Exception("Rollback on locked table");
        }
        apply(32, new[] { new Pack.Change(poetry, mini) });
        if (!mini.Same(Pack.Installed(user, "poetry")) || File.GetLastWriteTimeUtc(first) == built[first])
            throw new Exception("Poetry Mini switch");
        var manifest = Path.Combine(user, "stellae_dlc", "poetry", "manifest.tsv");
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace(mini.Revision, "2026.11.01.1-mini"));
        var retained = File.GetLastWriteTimeUtc(first);
        File.Delete(Path.Combine(build, "stellae_dlc_poetry_17.table.bin"));
        apply(1, new[] { new Pack.Change(Pack.Installed(user, "poetry"), mini) });
        if (tables().Length != 33 || File.GetLastWriteTimeUtc(first) != retained)
            throw new Exception("Unchanged shards should be reused");
        apply(0, new[] { new Pack.Change(math, null), new Pack.Change(mini, null) });
        if (tables().Length != 0 || File.ReadAllText(schema).Contains("    - stellae_dlc_") ||
            original.Any(x => File.GetLastWriteTimeUtc(Path.Combine(build, x.Key)) != x.Value) ||
            Directory.GetDirectories(user, ".stellae-packs-*").Length != 0)
            throw new Exception("Unexpected changes outside pack indexes");
        Console.WriteLine("PASS: WPF progress, incremental install, removal, rollback, Mini, unchanged Chinese and Japanese indexes");
        Directory.Delete(user, true);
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
            if (args.Contains("--label-fonts"))
            {
                CheckCandidateLabels(api);
                Directory.Delete(user, true);
                return 0;
            }
            if (args.Contains("--font-defaults"))
            {
                // Render from the staged files without registering any Windows fonts.
                api.FontFiles = FontAsset.All.Where(f => f.Core).Select(f => new FontAsset.UserFile(
                    f, f.Id, Path.Combine(FontAsset.Library, f.FileName), "", true)).ToArray();
                if (api.FontFiles.Any(f => !File.Exists(f.FilePath))) throw new Exception("Missing core face");
                CheckExtras(api, true);
                center = new Center(api);
                CheckFonts(api);
                Directory.Delete(user);
                Console.WriteLine("PASS offline font defaults, preview, ordered lists and restore");
                return 0;
            }
            if (args.Contains("--collections"))
            {
                CheckCollections(api);
                CheckWenKaiMigration(api);
                Directory.Delete(user);
                return 0;
            }
            if (args.Contains("--cjk"))
            {
                CheckCjk(api);
                Directory.Delete(user, true);
                return 0;
            }
            if (args.Contains("--pack-cycle"))
            {
                PackCycle(api, args[5], args[6]);
                return 0;
            }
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
            Control<RadioButton>("OutputTC").IsChecked = true;
            Control<ComboBox>("WindowsLanguage").SelectedIndex = 0;
            Control<Button>("SaveInput").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
            if (api.Data.Group != "fr-FR" || api.Data.Output != "TC" || api.Data.Glyph != "SC" || center.ChangedNow)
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

// Recheck only the settings surface against the installer from this branch.
