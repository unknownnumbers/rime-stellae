// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Stellae.Settings;

internal static class SettingsPacks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception(label);
        Console.WriteLine("Passed " + label);
    }
    private static void Reject(Action action, PackError reason)
    {
        try { action(); }
        catch (PackException ex) { Check(ex.Reason == reason, reason.ToString()); return; }
        throw new Exception("Expected " + reason);
    }
    private static int Main(string[] args)
    {
        try { Run(args); return 0; }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.GetType().Name);
            if (ex is PackException) Console.Error.WriteLine(((PackException)ex).Reason);
            Console.Error.WriteLine(ex.Message);
            Console.Error.WriteLine(ex.StackTrace);
            return 1;
        }
    }
    private static void Run(string[] args)
    {
        var packs = Directory.GetFiles(Path.GetFullPath(args[0]), "stellae-dlc-*.zip").Select(Pack.Open).ToDictionary(p => p.Edition);
        var user = Path.Combine(Path.GetFullPath(args[1]), "synthetic-" + Guid.NewGuid().ToString("N"));
        var root = Path.Combine(user, "stellae_dlc");
        var personal = Path.Combine(user, "local.userdb");
        Directory.CreateDirectory(personal);
        File.WriteAllText(Path.Combine(personal, "marker"), "unchanged");
        var mini = packs["poetry_mini"];
        var standard = packs["poetry_standard"];
        var math = packs["math"];
        var physics = packs["physics"];
        var computer = packs["computer"];
        int calls = 0;
        Func<bool> deploy = () => { ++calls; return true; };
        Pack.Apply(user, new[] {math, physics, computer, mini}.Select(p => new Pack.Change(null, p)).ToArray(), deploy);
        Check(calls == 1 && new[] {math, physics, computer, mini}.All(p => p.Same(Pack.Installed(user, p.Id))),
              "four actual published packs in one deployment");
        var switchEdition = new[] {new Pack.Change(mini, standard)};
        Pack.Apply(user, switchEdition, deploy);
        Check(Pack.Installed(user, "poetry").Rows == 6538729 && Directory.GetDirectories(root).Length == 4,
              "standard poetry replaces Mini at the shared path");
        Reject(() => Pack.Apply(user, switchEdition, deploy), PackError.Changed);
        Pack.Apply(user, new[] {new Pack.Change(standard, mini)}, deploy);
        Check(Pack.Installed(user, "poetry").Rows == 30023, "Mini replaces standard poetry");

        if (args.Length == 3)
        {
            var legacy = Pack.Open(Path.GetFullPath(args[2]));
            Pack.Apply(user, new[] {new Pack.Change(math, legacy)}, deploy);
            Check(legacy.Same(Pack.Installed(user, "math")), "previously published math pack");
            Pack.Apply(user, new[] {new Pack.Change(legacy, math)}, deploy);
            Check(math.Same(Pack.Installed(user, "math")), "update from the previous math ZIP");
        }
        var prior = Path.Combine(root, "computer", "manifest.tsv");
        File.WriteAllText(prior, File.ReadAllText(prior).Replace(computer.Revision, "2026.11.01.1"));
        var old = Pack.Installed(user, "computer");
        Pack.Apply(user, new[] {new Pack.Change(old, computer)}, deploy);
        Check(computer.Same(Pack.Installed(user, "computer")), "local ZIP update");
        var unexpected = Path.Combine(root, "math", "my-extra.txt");
        File.WriteAllText(unexpected, "mine");
        Reject(() => Pack.Apply(user, new[] {new Pack.Change(math, null)}, deploy), PackError.Personal);
        Check(File.ReadAllText(unexpected) == "mine", "preserve extra files");
        File.Delete(unexpected);
        var notice = Path.Combine(root, "math", "NOTICE.txt");
        var bytes = File.ReadAllBytes(notice);
        var changed = (byte[])bytes.Clone();
        changed[0] ^= 1;
        File.WriteAllBytes(notice, changed);
        Reject(() => Pack.Apply(user, new[] {new Pack.Change(math, null)}, deploy), PackError.Personal);
        Check(File.ReadAllBytes(notice).SequenceEqual(changed), "preserve same-length manual edits");
        File.WriteAllBytes(notice, bytes);

        var broken = Path.Combine(user, "wrong.zip");
        File.Copy(computer.Archive, broken);
        using (var zip = ZipFile.Open(broken, ZipArchiveMode.Update)) zip.CreateEntry("stellae_dlc/computer/../../rime.lua");
        Reject(() => Pack.Open(broken), PackError.Invalid);
        Reject(() => Pack.Open(@"\\server\share\module.zip"), PackError.LocalOnly);
        Reject(() => Pack.Open("https://example.invalid/pack.zip"), PackError.LocalOnly);

        var remove = new[] {math, physics, computer, mini}.Select(p => new Pack.Change(p, null)).ToArray();
        int retries = 0;
        Reject(() => Pack.Apply(user, remove, () => ++retries == 2), PackError.Deployment);
        Check(retries == 2 && remove.All(c => c.Before.Same(Pack.Installed(user, c.Id))), "restore files and redeploy once after failure");
        Pack.Apply(user, remove, deploy);
        Check(!Directory.EnumerateFileSystemEntries(root).Any() && !Directory.GetDirectories(user, ".stellae-packs-*").Any(),
              "uninstall and clean transient files");
        Check(File.ReadAllText(Path.Combine(personal, "marker")) == "unchanged", "learning data remains separate");
        Directory.Delete(user, true);
    }
}
