// SPDX-License-Identifier: GPL-3.0-only
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;

namespace Stellae.Settings
{
    internal sealed class FontAsset
    {
        private const string FontKey = @"Software\Microsoft\Windows NT\CurrentVersion\Fonts";
        internal static readonly string Library = Path.Combine(Platform.Home, "font-library");
        internal static readonly string Offline = Path.Combine(Platform.Home, "offline");
        internal static readonly string LocalPack = Path.Combine(Offline, "fonts.zip");
        private static readonly string WindowsFonts = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts");
        internal readonly string Id, Family, FileName, Preference;
        internal readonly string Version;
        private readonly string digest, registration;
        // Only replace a known earlier file installed under our own registration.
        internal const string Kai100 = "RymCp-0764ebb04f08-StellaeKai-Regular.ttc";
        internal const string Kai101 = "RymCp-3a54161fa311-StellaeKai-Regular.ttc";
        private bool IsPreviousBuild(string path)
        {
            return Id == "stellae-kai" &&
                (String.Equals(path, Path.Combine(WindowsFonts, Kai100), StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(path, Path.Combine(WindowsFonts, Kai101), StringComparison.OrdinalIgnoreCase));
        }

        private readonly int length;
        internal bool Core { get { return Preference != null; } }
        internal string PathInPack { get { return "stellae_fonts/" + Id + "/" + FileName; } }
        internal string InstalledPath { get { return Path.Combine(WindowsFonts, "RymCp-" + digest.Substring(0, 12) + "-" + FileName); } }

        private FontAsset(string id, string family, string file, string hash, int size, string preference, string version = null)
        {
            Id = id; Family = family; FileName = file; digest = hash; length = size; Preference = preference; Version = version;
            registration = (id == "cjk" ? "Noto Sans CJK Regular Collection" :
                            file.EndsWith(".ttc") ? family + " Regular Collection" : family) +
                           (file.EndsWith(".ttf") ? " (TrueType)" : " (OpenType)");
        }

        private static IEnumerable<FontAsset> Catalog()
        {
            yield return new FontAsset("cjk", "Noto Sans CJK Regular", "NotoSansCJK-Regular.ttc",
                "b76b04332030", 19484784, "InstallCjkFont");
            yield return new FontAsset("noto-sans", "Noto Sans", "NotoSans-VariableFont_wdth,wght.ttf",
                "bfb7bb691513", 2049096, "InstallLatinFont");
            yield return new FontAsset("math-symbols", "Latin Modern Math", "latinmodern-math.otf",
                "6075562b771f", 733736, "InstallMathFont");
            foreach (var extra in ReadFonts("extra-fonts.tsv")) yield return extra;
        }

        private static IEnumerable<FontAsset> ReadFonts(string resource)
        {
            using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            using (var reader = new StreamReader(input, Encoding.UTF8))
            {
                reader.ReadLine();
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var fields = line.Split('\t');
                    yield return new FontAsset(fields[0], fields[1], fields[2], fields[3], Int32.Parse(fields[4]), null, fields[5]);
                }
            }
        }

        internal static readonly FontAsset[] All = Catalog().ToArray();
        internal static readonly FontAsset[] Optional = All.Where(f => !f.Core).ToArray();

        // The first collection includes the old Original variant. Keep it independently removable.
        internal static readonly FontAsset PreviousKai = new FontAsset("lxgw-wenkai", "Stellae WenKai",
            "StellaeWenKai-Regular.ttc", "9e9965970707", 48844092, null);

        // These single files keep their original registration names and paths.
        internal static readonly FontAsset[] Singles = new[] {
            new FontAsset("source-han-sans-sc", "Source Han Sans SC", "SourceHanSansSC-Regular.otf",
                "f1d861115188", 16529832, null),
            new FontAsset("source-han-serif-sc", "Source Han Serif SC", "SourceHanSerifSC-Regular.otf",
                "78aa7a328fd9", 24543332, null)
        }.Concat(ReadFonts("collection-members.tsv")).ToArray();

        internal static readonly FontAsset[] Previous = Singles.Concat(new[] { PreviousKai }).ToArray();

        internal bool Replaces(FontAsset single)
        {
            if (Id == "stellae-kai") return single == PreviousKai ||
                (Singles.Contains(single) && CjkFamily.Find(single.Family) == CjkFamily.PreviousKai);
            return Singles.Contains(single) && Families.Contains(single.Family);
        }

        internal string[] Families
        {
            get
            {
                if (Id == "cjk") return CjkFamily.All[0].Names.ToArray();
                if (this == PreviousKai) return CjkFamily.PreviousKai.Names.ToArray();
                return FileName.EndsWith(".ttc") ? CjkFamily.All.First(f => f.Label == Family).Names.ToArray() : new[] { Family };
            }
        }

        internal bool Available(StellaeCandidateFontNative.FontSnapshot snapshot = null)
        {
            var current = snapshot ?? StellaeCandidateFontNative.Snapshot(Families);
            return Families.All(name => current.StateOf(name) == StellaeCandidateFontNative.FaceState.Installed);
        }

        private bool Owns(RegistryKey key)
        {
            return key != null && String.Equals(key.GetValue(registration) as string, InstalledPath,
                                                 StringComparison.OrdinalIgnoreCase);
        }

        internal bool Managed()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(FontKey))
            {
                var path = key == null ? null : key.GetValue(registration) as string;
                return (Owns(key) || IsPreviousBuild(path)) && File.Exists(path);
            }
        }

        internal static string Open(string archive)
        {
            archive = Pack.LocalPath(archive);
            using (var zip = ZipFile.OpenRead(archive))
                foreach (var font in All.Where(f => !f.Core))
                {
                    var entry = zip.GetEntry(font.PathInPack);
                    if (entry == null || entry.Length != font.length) throw new PackException(PackError.Invalid);
                }
            return archive;
        }

        private byte[] Load(string archive)
        {
            if (Core) return File.ReadAllBytes(Path.Combine(Library, FileName));
            // Only materialize the selected font. The catalog is embedded in Settings.
            using (var zip = ZipFile.OpenRead(Pack.LocalPath(archive)))
            {
                var entry = zip.GetEntry(PathInPack);
                if (entry == null || entry.Length != length) throw new PackException(PackError.Invalid);
                using (var reader = new BinaryReader(entry.Open()))
                using (var sha = SHA256.Create())
                {
                    var bytes = reader.ReadBytes(length);
                    var actual = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
                    if (actual != digest) throw new PackException(PackError.Invalid);
                    return bytes;
                }
            }
        }

        private void Remember(bool value)
        {
            if (!Core) return;
            using (var user = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry32))
            using (var key = user.CreateSubKey(@"Software\RimeStellae"))
                key.SetValue(Preference, value ? "1" : "0");
        }

        internal bool Install(string archive, bool replaceSingles = false, UserFile update = null)
        {
            // All faces may already exist as separate files. In that case the
            // collection must be installed before any of those files is removed.
            if (update == null && !replaceSingles && Available()) return true;
            var data = Load(archive);
            Directory.CreateDirectory(WindowsFonts);
            string path = InstalledPath;
            using (var key = Registry.CurrentUser.CreateSubKey(FontKey))
            {
                if (update != null && (update.Font != this || !update.CanUpdate ||
                    !String.Equals(update.Name, registration, StringComparison.OrdinalIgnoreCase) || !update.Matches(key)))
                    throw new IOException("Font changed. Refresh the list and try again. " + Family);
                if (update == null && key.GetValue(registration) != null && !Owns(key))
                    throw new IOException("Windows already has a registration for " + Family);
                bool created = !File.Exists(path);
                if (created)
                {
                    using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write)) file.Write(data, 0, data.Length);
                }
                else if (!File.ReadAllBytes(path).SequenceEqual(data)) throw new IOException(path);
                bool registered = Owns(key), loaded = false, detached = false;
                try
                {
                    loaded = StellaeCandidateFontNative.LoadFont(path);
                    if (!loaded) throw new IOException("Windows could not load " + Family);
                    key.SetValue(registration, path);
                    if (update != null && !update.Referenced(key))
                        detached = StellaeCandidateFontNative.UnloadFont(update.FilePath);
                    StellaeCandidateFontNative.NotifyFontChange();
                    if (!Available()) throw new IOException("Windows could not find " + Family);
                    Remember(true);
                }
                catch
                {
                    if (update != null && Owns(key)) key.SetValue(registration, update.FilePath);
                    else if (!registered && Owns(key)) key.DeleteValue(registration);
                    if (detached) StellaeCandidateFontNative.LoadFont(update.FilePath);
                    if (loaded) StellaeCandidateFontNative.UnloadFont(path);
                    if (loaded) StellaeCandidateFontNative.NotifyFontChange();
                    if (created) File.Delete(path);
                    throw;
                }
                return update == null || ReleaseFiles(key, new[] { update });
            }
        }

        // A row can represent several independently installed styles. Keep the
        // exact registrations the user reviewed, even if Windows changes later.
        internal sealed class UserFile
        {
            internal readonly FontAsset Font;
            internal readonly string Name, FilePath, Style;
            internal readonly bool Managed, Regular;
            internal bool CanUpdate { get { return Managed && Font.IsPreviousBuild(FilePath); } }
            private readonly DateTime modified;

            internal UserFile(FontAsset font, string name, string path, string style, bool managed, bool regular = true)
            {
                Font = font; Name = name; FilePath = path; Style = style; Managed = managed; Regular = regular;
                modified = File.GetLastWriteTimeUtc(path);
            }

            internal bool Matches(RegistryKey key)
            {
                return key != null && String.Equals(key.GetValue(Name) as string, FilePath, StringComparison.OrdinalIgnoreCase)
                    && File.Exists(FilePath) && File.GetLastWriteTimeUtc(FilePath) == modified;
            }

            internal bool Referenced(RegistryKey key)
            {
                return key.GetValueNames().Any(n => String.Equals(key.GetValue(n) as string, FilePath, StringComparison.OrdinalIgnoreCase));
            }

            internal bool DeleteUnregistered(RegistryKey key)
            {
                if (Referenced(key) || File.GetLastWriteTimeUtc(FilePath) != modified) return true;
                try { File.Delete(FilePath); return true; }
                catch (IOException) { return false; }
                catch (UnauthorizedAccessException) { return false; }
            }
        }

        private static UserFile IdentifyFile(string name, string path)
        {
            var owned = All.Concat(Previous).FirstOrDefault(f => String.Equals(f.registration, name, StringComparison.OrdinalIgnoreCase)
                && (String.Equals(f.InstalledPath, path, StringComparison.OrdinalIgnoreCase) || f.IsPreviousBuild(path)));
            if (owned != null) return new UserFile(owned, name, path, "", true);

            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension == ".ttc" || extension == ".otc")
            {
                // A shared collection must not take unrelated families with it.
                var cjk = All.Concat(new[] { PreviousKai }).FirstOrDefault(f =>
                    String.Equals(Path.GetFileName(path), f.FileName, StringComparison.OrdinalIgnoreCase));
                if (cjk == null) return null;
                var families = Fonts.GetFontFamilies(new Uri(Path.GetDirectoryName(path) + "\\"), "./" + Path.GetFileName(path));
                var allowed = cjk.Families.SelectMany(n => new[] { n, n.Replace("Sans CJK", "Sans Mono CJK"),
                    n.Replace("Source Han Sans", "Source Han Sans HW") }).ToArray();
                if (!cjk.Families.All(n => families.Any(f => f.FamilyNames.Values.Contains(n))) ||
                    !families.All(f => f.FamilyNames.Values.Any(allowed.Contains))) return null;
                return new UserFile(cjk, name, path, cjk.FileName, false);
            }
            if (extension != ".ttf" && extension != ".otf") return null;
            var face = new GlyphTypeface(new Uri(path));
            // WPF groups LM Roman Demi and Slanted under Roman 10. Use the
            // actual font names, not a filename prefix or the WPF display group.
            var font = Singles.Concat(All.Where(f => !f.FileName.EndsWith(".ttc"))).FirstOrDefault(f => f.Id == "roman"
                ? face.Win32FamilyNames.Values.Any(n => n == "LM Roman 10" || n == f.Family)
                : face.FamilyNames.Values.Contains(f.Family, StringComparer.OrdinalIgnoreCase));
            if (font == null) return null;
            string style;
            if (!face.FaceNames.TryGetValue(CultureInfo.GetCultureInfo("en-US"), out style)) style = Path.GetFileName(path);
            if (font.Id == "roman" && style.StartsWith("10 ", StringComparison.Ordinal)) style = style.Substring(3);
            bool regular = face.Weight == System.Windows.FontWeights.Normal && face.Style == System.Windows.FontStyles.Normal
                && face.Stretch == System.Windows.FontStretches.Normal;
            return new UserFile(font, name, path, style, false, regular);
        }

        internal static UserFile[] UserFiles()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(FontKey))
                return UserFiles(key, WindowsFonts).ToArray();
        }

        internal static IEnumerable<UserFile> UserFiles(RegistryKey key, string directory)
        {
            if (key == null) yield break;
            foreach (string name in key.GetValueNames())
            {
                string path = key.GetValue(name) as string;
                UserFile entry;
                try
                {
                    if (String.IsNullOrEmpty(path) || !String.Equals(Path.GetDirectoryName(path), directory,
                        StringComparison.OrdinalIgnoreCase) || !File.Exists(path)
                        || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) continue;
                    entry = IdentifyFile(name, path);
                }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                catch (FileFormatException) { continue; }
                catch (ArgumentException) { continue; }
                catch (NotSupportedException) { continue; }
                if (entry != null) yield return entry;
            }
        }

        internal static bool Unregister(RegistryKey key, UserFile[] files, Action notify = null)
        {
            foreach (var file in files)
                if (!file.Matches(key)) throw new IOException("Font changed. Refresh the list and try again. " + file.Font.Family);

            var unloaded = new List<UserFile>();
            foreach (var file in files)
            {
                key.DeleteValue(file.Name);
                if (file.Referenced(key)) continue;
                StellaeCandidateFontNative.UnloadFont(file.FilePath);
                unloaded.Add(file);
            }
            // Let consumers release their old font collection before deleting files.
            if (notify != null) notify();
            return ReleaseFiles(key, unloaded);
        }

        private static bool ReleaseFiles(RegistryKey key, IEnumerable<UserFile> unloaded)
        {
            var held = unloaded.Where(file => !file.DeleteUnregistered(key)).ToArray();
            if (held.Length == 0) return true;
            // The Windows font cache can briefly retain a mapping after WM_FONTCHANGE.
            // Refresh and retry only those files once on the Apply worker.
            StellaeCandidateFontNative.Snapshot(held.SelectMany(f => f.Font.Families).ToArray());
            System.Threading.Thread.Sleep(250);
            bool released = true;
            foreach (var file in held) released &= file.DeleteUnregistered(key);
            return released;
        }

        internal static bool Remove(UserFile[] files)
        {
            if (files.Length == 0) return true;
            bool released;
            using (var key = Registry.CurrentUser.OpenSubKey(FontKey, true))
                released = Unregister(key, files, StellaeCandidateFontNative.NotifyFontChange);
            foreach (var font in files.Select(f => f.Font).Distinct()) font.Remember(false);
            return released;
        }
    }
}
