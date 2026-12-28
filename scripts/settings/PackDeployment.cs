// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Stellae.Settings
{
    internal enum PackPhase { Check, Extract, Index, Configure, Activate, Done }

    internal sealed class PackProgress
    {
        internal PackPhase Phase;
        internal Pack Pack;
        internal long Current, Total;
        internal double Steps;
        internal int StepCount;
    }

    internal sealed class PackDeployment
    {
        internal const string Schema = "cn_stellae.schema.yaml";
        private const string Prefix = "stellae_dlc_";
        private static readonly string[] BaseFiles = { "cn_stellae.table.bin", "cn_stellae.reverse.bin" };
        private static IEnumerable<string> Names(string id)
        {
            if (id != "poetry") return new[] { Prefix + id };
            return Enumerable.Range(0, 32).Select(i => Prefix + "poetry_" + i.ToString("00", CultureInfo.InvariantCulture));
        }
        internal static readonly string[] Tables = Pack.Domains.SelectMany(Names).ToArray();

        private readonly Platform api;
        private readonly string user;
        private readonly IList<Pack.Change> plan;
        private readonly Action<PackProgress> report;
        private readonly List<string> indexes = new List<string>();
        private readonly List<string> removed = new List<string>();
        private int steps, completed;

        internal PackDeployment(Platform api, string user, IList<Pack.Change> plan, Action<PackProgress> report)
        {
            this.api = api;
            this.user = user;
            this.plan = plan;
            this.report = report;
        }

        private static string Table(string name) { return Path.Combine("build", name + ".table.bin"); }

        internal void Run()
        {
            if (plan.Count == 0) return;
            if (api.Read().Folder != user) throw new PackException(PackError.Changed);
            var build = Path.Combine(user, "build");
            if (!BaseFiles.Concat(new[] { Schema }).All(file => File.Exists(Path.Combine(build, file))))
                throw new PackException(PackError.BaseMissing);

            foreach (var change in plan)
            {
                foreach (string name in Names(change.Id))
                {
                    if (change.After == null) { removed.Add(name); continue; }
                    string source = "words" + name.Substring(Prefix.Length + change.Id.Length) + ".dict.yaml";
                    if (!change.After.SameFile(change.Before, source) || !File.Exists(Path.Combine(user, Table(name))))
                        indexes.Add(name);
                }
            }
            // One step per file check, extraction and index, then config and activation.
            steps = plan.Sum(c => (c.Before == null ? 0 : 1) + (c.After == null ? 0 : 1)) + indexes.Count + 2;
            Pack.Stage(user, plan, FileProgress, Publish);
            Send(PackPhase.Done, null, 1, 1, steps);
        }

        private void Send(PackPhase phase, Pack pack, long current, long total, double at)
        {
            report(new PackProgress { Phase = phase, Pack = pack, Current = current,
                Total = total, Steps = at, StepCount = steps });
        }

        private Action<int> FileProgress(Pack pack, bool checking)
        {
            int start = completed++;
            long bytes = 0, total = Math.Max(1, pack.Bytes), last = 0;
            var phase = checking ? PackPhase.Check : PackPhase.Extract;
            Send(phase, pack, 0, total, start);
            return length => {
                bytes += length;
                if (bytes * 100 / total == last) return;
                last = bytes * 100 / total;
                Send(phase, pack, bytes, total, start + bytes / (double)total);
            };
        }

        private void Index(string stage, Pack pack, string[] names)
        {
            int done = 0;
            Send(PackPhase.Index, pack, 0, names.Length, completed);
            // Independent poetry shards share a read-only syllabary. Give each
            // compiler a private output directory and leave CPU for typing.
            int workers = Math.Min(names.Length, Math.Max(1, Math.Min(3, Environment.ProcessorCount / 3)));
            var batches = names.Select((name, i) => new { name, i }).GroupBy(x => x.i % workers, x => x.name);
            var progress = new object();
            int exit = 0;
            Parallel.ForEach(batches, batch => {
                var files = batch.ToArray();
                int next = 0;
                var args = new[] { "/compile-packs", stage }.Concat(files).ToArray();
                var result = api.RunLines("StellaeSettings.exe", line => {
                    if (next == files.Length || line != files[next]) return;
                    ++next;
                    lock (progress)
                    {
                        ++done;
                        Send(PackPhase.Index, pack, done, names.Length, completed + done);
                    }
                }, args);
                if (result.Exit != 0) { lock (progress) exit = result.Exit; return; }
                foreach (string name in files)
                    File.Move(Path.Combine(stage, files[0], name + ".table.bin"), Path.Combine(stage, Table(name)));
            });
            if (exit == 3) throw new PackException(PackError.BaseMissing);
            if (exit != 0 || done != names.Length) throw new PackException(PackError.Deployment);
            completed += done;
        }

        private void Publish(string stage, List<string> items)
        {
            var build = Directory.CreateDirectory(Path.Combine(stage, "build")).FullName;
            if (indexes.Count > 0)
            {
                foreach (string name in BaseFiles)
                    File.Copy(Path.Combine(user, "build", name), Path.Combine(build, name));
                foreach (var change in plan)
                {
                    string[] names = Names(change.Id).Where(indexes.Contains).ToArray();
                    if (names.Length != 0) Index(stage, change.After, names);
                }
            }
            Send(PackPhase.Configure, null, 0, 1, completed);
            PrepareHeaders(stage);
            if (api.Run("StellaeSettings.exe", "/compile-packs", stage).Exit != 0)
                throw new PackException(PackError.Deployment);
            string schema = Path.Combine("build", Schema);
            var active = new HashSet<string>(File.ReadLines(Path.Combine(stage, schema))
                .SkipWhile(s => s != "translator:").Skip(1).TakeWhile(s => s.StartsWith(" "))
                .Where(s => s.StartsWith("    - " + Prefix, StringComparison.Ordinal)).Select(s => s.Substring(6)));
            foreach (var change in plan)
                if (Names(change.Id).Any(n => active.Contains(n) != (change.After != null)))
                    throw new PackException(PackError.Deployment);

            items.AddRange(indexes.Concat(removed).Select(Table));
            items.Add(schema);
            Send(PackPhase.Activate, null, 0, 1, ++completed);
            api.ActivatePacks(() => {
                if (indexes.Count > 0 && BaseFiles.Any(name =>
                    File.GetLastWriteTimeUtc(Path.Combine(user, "build", name)) != File.GetLastWriteTimeUtc(Path.Combine(build, name))))
                    throw new PackException(PackError.BaseMissing);
                if (api.Read().Folder != user) throw new PackException(PackError.Changed);
                Pack.Swap(user, stage, items, null);
            });
        }

        // Rime links a pack via YAML in the .dict.yaml header. Feeding it the
        // word rows again would parse millions of entries as configuration.
        private void PrepareHeaders(string stage)
        {
            string view = Directory.CreateDirectory(Path.Combine(stage, "headers")).FullName;
            // Keep user overrides of the active schema, including nested includes.
            var inputs = File.ReadLines(Path.Combine(user, "build", Schema))
                .SkipWhile(s => s != "  timestamps:").Skip(1).TakeWhile(s => s.StartsWith("    "));
            foreach (string line in inputs)
            {
                var entry = Regex.Match(line, @"^    ""?([\w./ -]+)""?: -?\d+$");
                if (!entry.Success) continue;
                string key = entry.Groups[1].Value;
                if (key.StartsWith("/") || key.Split('/').Contains("..") || key.EndsWith(".dict")) continue;
                string src = Path.Combine(user, key + ".yaml");
                if (!File.Exists(src)) continue;
                string target = Path.Combine(view, key + ".yaml");
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(src, target);
            }
            foreach (string id in Pack.Domains)
            {
                var change = plan.FirstOrDefault(c => c.Id == id);
                if (change != null && change.After == null) continue;
                string relative = Path.Combine("stellae_dlc", id);
                string source = Path.Combine(change == null ? user : stage, relative);
                if (!Directory.Exists(source)) continue;
                string target = Directory.CreateDirectory(Path.Combine(view, relative)).FullName;
                foreach (string path in Directory.EnumerateFiles(source, "words*.dict.yaml"))
                {
                    string dest = Path.Combine(target, Path.GetFileName(path));
                    using (var reader = File.OpenText(path))
                    using (var writer = new StreamWriter(dest, false, new UTF8Encoding(false)))
                    {
                        for (int i = 0; ; ++i)
                        {
                            string line = reader.ReadLine();
                            if (line == null || i >= 256) throw new PackException(PackError.Invalid);
                            writer.WriteLine(line);
                            if (line == "...") break;
                        }
                    }
                    File.SetLastWriteTimeUtc(dest, File.GetLastWriteTimeUtc(path));
                }
            }
        }
    }
}
