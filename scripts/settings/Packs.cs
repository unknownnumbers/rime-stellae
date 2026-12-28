// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Stellae.Settings
{
    internal enum PackError { Invalid, Personal, LocalOnly, Changed, Busy, Deployment, Recovery, Cleanup, BaseMissing, Reload }

    internal sealed class PackException : Exception
    {
        internal readonly PackError Reason;
        internal PackException(PackError reason, string location = "") : base(location) { Reason = reason; }
    }

    // Both the existing manually installed packs and ZIPs carry the same manifest.tsv.
    internal sealed class Pack
    {
        internal static readonly string[] Domains = { "math", "physics", "computer", "poetry" };
        internal string Id, Revision, Archive;
        internal long Rows;
        internal bool Mini { get { return Id == "poetry" && Revision.EndsWith("-mini", StringComparison.Ordinal); } }
        internal string Edition { get { return Id != "poetry" ? Id : Mini ? "poetry_mini" : "poetry_standard"; } }

        private const string Manifest = "manifest.tsv";
        private const int ManifestLimit = 65536;
        private const long PackLimit = 1024L * 1024 * 1024;
        private string manifest;
        private readonly Dictionary<string, Member> files = new Dictionary<string, Member>(StringComparer.OrdinalIgnoreCase);
        private sealed class Member { internal long Size; internal uint Adler; }

        internal bool Same(Pack other) { return other != null && manifest == other.manifest; }

        internal long Bytes { get { return files.Values.Sum(f => f.Size); } }
        internal bool SameFile(Pack other, string name)
        {
            Member old;
            return other != null && other.files.TryGetValue(name, out old) &&
                   files[name].Size == old.Size && files[name].Adler == old.Adler;
        }

        private static void Require(bool value)
        {
            if (!value) throw new PackException(PackError.Invalid);
        }

        internal static string LocalPath(string path)
        {
            // Do not probe shares, mapped network drives, or web addresses.
            if (String.IsNullOrEmpty(path) || !Regex.IsMatch(path, @"^[A-Za-z]:[\\/]"))
                throw new PackException(PackError.LocalOnly);
            path = Path.GetFullPath(path);
            var type = new DriveInfo(Path.GetPathRoot(path)).DriveType;
            if (type != DriveType.Fixed && type != DriveType.Removable && type != DriveType.CDRom && type != DriveType.Ram)
                throw new PackException(PackError.LocalOnly);
            return path;
        }

        private static bool Allowed(string id, string file)
        {
            if (file == "words.dict.yaml" || file == "SOURCE.json") return true;
            if (Regex.IsMatch(file, @"^(?:LICENSE|NOTICE|AUTHORS|OGDL|NAER|MATH|ATTRIBUTION|README|CREDITS|SOURCE)[-._A-Za-z0-9]*\.txt\z"))
                return true;
            if (id == "poetry") return Regex.IsMatch(file, @"^words_(?:[0-2][0-9]|3[01])\.dict\.yaml\z");
            return file == "english.tsv" || file == "english_index/words.txt" ||
                   file == "english_index/keys.bin" || file == "english_index/postings.bin";
        }

        private static Pack ReadManifest(Stream source, string id)
        {
            var buffer = new byte[ManifestLimit + 1];
            int at = 0, read;
            while ((read = source.Read(buffer, at, buffer.Length - at)) > 0) at += read;
            Require(at > 0 && at <= ManifestLimit && Domains.Contains(id));
            var pack = new Pack { Id = id, manifest = new UTF8Encoding(false, true).GetString(buffer, 0, at) };
            var fields = new Dictionary<string, string>();
            long total = 0;
            foreach (var line in pack.manifest.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = line.Split('\t');
                if (parts[0] != "file")
                {
                    Require(parts.Length == 2 && !fields.ContainsKey(parts[0]));
                    fields.Add(parts[0], parts[1]);
                    continue;
                }
                Require(parts.Length == 4 && Allowed(id, parts[1]) && !pack.files.ContainsKey(parts[1]));
                var member = new Member();
                Require(Int64.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out member.Size) &&
                        member.Size <= PackLimit && (total += member.Size) <= PackLimit &&
                        parts[3].Length == 8 && UInt32.TryParse(parts[3], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out member.Adler));
                pack.files.Add(parts[1], member);
            }
            string value;
            Require(fields.TryGetValue("id", out value) && value == id &&
                    fields.TryGetValue("revision", out pack.Revision) &&
                    Regex.IsMatch(pack.Revision, @"^[0-9][0-9A-Za-z._-]{0,63}\z") &&
                    fields.TryGetValue("format", out value) && value == (id == "poetry" ? "2" : "1") &&
                    fields.TryGetValue("languages", out value) && value == (id == "poetry" ? "cn" : "cn,en") &&
                    pack.files.ContainsKey("words.dict.yaml") && pack.files.ContainsKey("NOTICE.txt") &&
                    pack.files.ContainsKey("SOURCE.json"));
            if (id == "poetry")
            {
                Require(fields.TryGetValue("cn-layout", out value) && value == "shards" &&
                        fields.TryGetValue("cn-rows", out value) && Int64.TryParse(value, out pack.Rows) && pack.Rows > 0);
                for (int i = 0; i < 32; ++i)
                    Require(pack.files.ContainsKey("words_" + i.ToString("00", CultureInfo.InvariantCulture) + ".dict.yaml"));
            }
            else Require(pack.files.ContainsKey("english.tsv"));
            return pack;
        }

        private static string Prefix(string id) { return "stellae_dlc/" + id + "/"; }

        private static Pack ReadArchive(ZipArchive zip)
        {
            Require(zip.Entries.Count > 0 && zip.Entries.Count <= 256);
            string id = Domains.FirstOrDefault(d => zip.GetEntry(Prefix(d) + Manifest) != null);
            Require(id != null);
            var root = Prefix(id);
            var entry = zip.GetEntry(root + Manifest);
            Require(entry.Length <= ManifestLimit);
            Pack pack;
            using (var stream = entry.Open()) pack = ReadManifest(stream, id);
            var expected = new HashSet<string>(pack.files.Keys.Select(name => root + name), StringComparer.Ordinal);
            foreach (var item in zip.Entries)
            {
                string name = item.FullName;
                if (name == "stellae_dlc/" || name == root || name == root + "english_index/" || item == entry) continue;
                Require(expected.Remove(name));
            }
            Require(expected.Count == 0);
            return pack;
        }

        internal static Pack Open(string path)
        {
            path = LocalPath(path);
            using (var zip = ZipFile.OpenRead(path))
            {
                var result = ReadArchive(zip);
                result.Archive = path;
                return result;
            }
        }

        private static void Plain(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new PackException(PackError.Personal);
        }

        internal static Pack Installed(string user, string id)
        {
            var root = Path.Combine(LocalPath(user), "stellae_dlc");
            Require(Domains.Contains(id));
            if (!Directory.Exists(root)) return null;
            Plain(root);
            string dir = Path.Combine(root, id);
            if (!Directory.Exists(dir) && !File.Exists(dir)) return null;
            Plain(dir);
            string path = Path.Combine(dir, Manifest);
            if (!File.Exists(path)) throw new PackException(PackError.Personal);
            Plain(path);
            using (var stream = File.OpenRead(path)) return ReadManifest(stream, id);
        }

        // The published module format includes a length and Adler-32 per file.
        // Verify while copying. For removals this also protects hand-edited files.
        private void CopyMember(string relative, Stream input, Stream output, Action<int> advance)
        {
            var member = files[relative];
            byte[] buffer = new byte[65536];
            long size = 0;
            uint a = 1, b = 0;
            int length;
            while ((length = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                size += length;
                if (size > member.Size) throw new PackException(output == null ? PackError.Personal : PackError.Invalid);
                if (output != null) output.Write(buffer, 0, length);
                if (advance != null) advance(length);
                for (int i = 0; i < length; )
                {
                    int stop = Math.Min(i + 5552, length);
                    while (i < stop) { a += buffer[i++]; b += a; }
                    a %= 65521; b %= 65521;
                }
            }
            if (size != member.Size || ((b << 16) | a) != member.Adler)
                throw new PackException(output == null ? PackError.Personal : PackError.Invalid);
        }

        private void Extract(string dir, Action<int> advance)
        {
            using (var zip = ZipFile.OpenRead(Archive))
            {
                // Copy only the members selected earlier. Their recorded length
                // and checksum are checked in the same pass as extraction.
                Directory.CreateDirectory(dir);
                foreach (var name in files.Keys)
                {
                    string target = Path.Combine(dir, name);
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    var entry = zip.GetEntry(Prefix(Id) + name);
                    if (entry == null || entry.Length != files[name].Size) throw new PackException(PackError.Changed);
                    using (var src = entry.Open())
                    using (var dst = new FileStream(target, FileMode.CreateNew, FileAccess.Write))
                        CopyMember(name, src, dst, advance);
                    if (name.EndsWith(".dict.yaml", StringComparison.Ordinal))
                    {
                        using (var reader = new StreamReader(target, Encoding.UTF8))
                        {
                            var expected = "name: " + Prefix(Id) + name.Substring(0, name.Length - ".dict.yaml".Length);
                            Require(reader.ReadLine() == "---" && reader.ReadLine() == expected);
                        }
                    }
                }
                File.WriteAllText(Path.Combine(dir, Manifest), manifest, new UTF8Encoding(false));
            }
        }

        private void CheckOriginal(string root, Action<int> advance, string prefix = "")
        {
            foreach (string path in Directory.EnumerateFileSystemEntries(Path.Combine(root, prefix)))
            {
                Plain(path);
                string name = prefix + Path.GetFileName(path);
                if (name == Manifest) continue;
                if (name == "english_index" && Directory.Exists(path) && files.Keys.Any(n => n.StartsWith("english_index/")))
                    CheckOriginal(root, advance, "english_index/");
                else
                {
                    if (!files.ContainsKey(name) || !File.Exists(path)) throw new PackException(PackError.Personal);
                    using (var input = File.OpenRead(path)) CopyMember(name, input, null, advance);
                }
            }
        }

        internal sealed class Change
        {
            internal readonly string Id;
            internal readonly Pack Before, After;
            internal Change(Pack before, Pack after)
            {
                Id = (before ?? after).Id;
                Before = before; After = after;
                Require(Domains.Contains(Id) && (after == null || (after.Id == Id && !String.IsNullOrEmpty(after.Archive))));
            }
        }

        // Initial installation still has to build the entire workspace.
        internal static void Apply(string user, IList<Change> plan, Func<bool> deploy)
        {
            Stage(user, plan, null, (stage, items) => Swap(user, stage, items, deploy));
        }

        internal static void Stage(string user, IList<Change> plan, Func<Pack, bool, Action<int>> progress,
                                   Action<string, List<string>> publish)
        {
            if (plan.Count == 0) return;
            Require(plan.Select(c => c.Id).Distinct().Count() == plan.Count);
            user = LocalPath(user);
            bool created;
            using (var writer = new Mutex(true, @"Local\StellaePreferenceWrite", out created))
            {
                if (!created) throw new PackException(PackError.Busy);
                try
                {
                    string stage = Path.Combine(user, ".stellae-packs-" + Guid.NewGuid().ToString("N"));
                    var items = new List<string>();
                    Directory.CreateDirectory(stage);
                    bool keep = false;
                    try
                    {
                        foreach (var change in plan)
                        {
                            var current = Installed(user, change.Id);
                            if (current == null ? change.Before != null : !current.Same(change.Before))
                                throw new PackException(PackError.Changed);
                            string item = Path.Combine("stellae_dlc", change.Id);
                            items.Add(item);
                            if (current != null)
                                current.CheckOriginal(Path.Combine(user, item), progress == null ? null : progress(current, true));
                            if (change.After != null)
                                change.After.Extract(Path.Combine(stage, item), progress == null ? null : progress(change.After, false));
                        }
                        publish(stage, items);
                    }
                    catch (PackException ex) { keep = ex.Reason == PackError.Recovery; throw; }
                    finally
                    {
                        if (!keep)
                        {
                            try { Directory.Delete(stage, true); }
                            catch (IOException) { throw new PackException(PackError.Cleanup, stage); }
                            catch (UnauthorizedAccessException) { throw new PackException(PackError.Cleanup, stage); }
                        }
                    }
                }
                finally { writer.ReleaseMutex(); }
            }
        }

        private static void Move(string from, string to)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            if (Directory.Exists(from)) Directory.Move(from, to);
            else File.Move(from, to);
        }

        // Swap only planned module folders and generated files on the same volume.
        // Keep the previous entries until every move and activation has succeeded.
        internal static void Swap(string user, string stage, List<string> items, Func<bool> deploy)
        {
            var undo = new Stack<Action>();
            bool attempted = false;
            try
            {
                foreach (string item in items)
                {
                    string next = Path.Combine(stage, item);
                    string target = Path.Combine(user, item);
                    string old = Path.Combine(stage, "old", item);
                    if (item.StartsWith("build" + Path.DirectorySeparatorChar) && Directory.Exists(target))
                        throw new PackException(PackError.Personal);
                    if (Directory.Exists(target) || File.Exists(target))
                    {
                        Move(target, old);
                        undo.Push(() => Move(old, target));
                    }
                    if (Directory.Exists(next) || File.Exists(next))
                    {
                        Move(next, target);
                        undo.Push(() => Move(target, next));
                    }
                }
                if (deploy != null)
                {
                    attempted = true;
                    if (!deploy()) throw new PackException(PackError.Deployment);
                }
            }
            catch
            {
                try
                {
                    while (undo.Count > 0) undo.Pop()();
                    if (attempted && !deploy()) throw new PackException(PackError.Recovery);
                }
                catch { throw new PackException(PackError.Recovery, stage); }
                throw;
            }
        }
    }
}
