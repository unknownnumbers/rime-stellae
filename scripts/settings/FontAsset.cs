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
        private readonly string digest, registration;
        private readonly int length;
        internal bool Core { get { return Preference != null; } }
        internal string PathInPack { get { return "stellae_fonts/" + Id + "/" + FileName; } }
        internal string InstalledPath { get { return Path.Combine(WindowsFonts, "RymCp-" + digest.Substring(0, 12) + "-" + FileName); } }

        private FontAsset(string id, string family, string file, string hash, int size, string preference)
        {
            Id = id; Family = family; FileName = file; digest = hash; length = size; Preference = preference;
            registration = (id == "cjk" ? "Noto Sans CJK Regular Collection" : family) +
                           (file.EndsWith(".ttf") ? " (TrueType)" : " (OpenType)");
        }

        private static IEnumerable<FontAsset> Catalog()
        {
            yield return new FontAsset("cjk", "Noto Sans CJK Regular", "NotoSansCJK-Regular.ttc",
                "b76b04332030", 19484784, "InstallCjkFont");
            yield return new FontAsset("roman", "Latin Modern Roman 10", "lmroman10-regular.otf",
                "1aa18cfefa58", 111536, "InstallRomanFont");
            yield return new FontAsset("math-symbols", "Latin Modern Math", "latinmodern-math.otf",
                "6075562b771f", 733736, "InstallMathFont");
            using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream("extra-fonts.tsv"))
            using (var reader = new StreamReader(input, Encoding.UTF8))
            {
                reader.ReadLine();
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var fields = line.Split('\t');
                    yield return new FontAsset(fields[0], fields[1], fields[2], fields[3], Int32.Parse(fields[4]), null);
                }
            }
        }

        internal static readonly FontAsset[] All = Catalog().ToArray();

        internal string[] Families
        {
            get { return Id == "cjk" ? new[] {
                "Noto Sans CJK SC", "Noto Sans CJK TC", "Noto Sans CJK HK", "Noto Sans CJK JP", "Noto Sans CJK KR"
            } : new[] { Family }; }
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
                return Owns(key) && File.Exists(InstalledPath);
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

        internal void Install(string archive)
        {
            if (Available()) return;
            var data = Load(archive);
            Directory.CreateDirectory(WindowsFonts);
            string path = InstalledPath;
            using (var key = Registry.CurrentUser.CreateSubKey(FontKey))
            {
                if (key.GetValue(registration) != null && !Owns(key))
                    throw new IOException("Windows already has a registration for " + Family);
                bool created = !File.Exists(path);
                if (created)
                {
                    using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write)) file.Write(data, 0, data.Length);
                }
                else if (!File.ReadAllBytes(path).SequenceEqual(data)) throw new IOException(path);
                bool loaded = StellaeCandidateFontNative.LoadFont(path);
                bool registered = Owns(key);
                try
                {
                    if (!loaded) throw new IOException("Windows could not load " + Family);
                    key.SetValue(registration, path);
                    StellaeCandidateFontNative.NotifyFontChange();
                    if (!Available()) throw new IOException("Windows could not find " + Family);
                    Remember(true);
                }
                catch
                {
                    if (!registered && Owns(key)) key.DeleteValue(registration);
                    if (loaded) StellaeCandidateFontNative.UnloadFont(path);
                    if (created) File.Delete(path);
                    throw;
                }
            }
        }

        // A row can represent several independently installed styles. Keep the
        // exact registrations the user reviewed, even if Windows changes later.
        internal sealed class UserFile
        {
            internal readonly FontAsset Font;
            internal readonly string Name, FilePath, Style;
            internal readonly bool Managed, Regular;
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
            var owned = All.FirstOrDefault(f => String.Equals(f.registration, name, StringComparison.OrdinalIgnoreCase)
                && String.Equals(f.InstalledPath, path, StringComparison.OrdinalIgnoreCase));
            if (owned != null) return new UserFile(owned, name, path, "", true);

            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension == ".ttc" || extension == ".otc")
            {
                // A shared collection must not take unrelated families with it.
                var cjk = All.First(f => f.Id == "cjk");
                if (!String.Equals(Path.GetFileName(path), cjk.FileName, StringComparison.OrdinalIgnoreCase)) return null;
                var families = Fonts.GetFontFamilies(new Uri(Path.GetDirectoryName(path) + "\\"), "./" + Path.GetFileName(path));
                if (families.Count == 0 || !families.All(f => f.FamilyNames.Values.Any(family =>
                    System.Text.RegularExpressions.Regex.IsMatch(family, @"^Noto Sans (Mono )?CJK (SC|TC|HK|JP|KR)$")))) return null;
                return new UserFile(cjk, name, path, cjk.FileName, false);
            }
            if (extension != ".ttf" && extension != ".otf") return null;
            var face = new GlyphTypeface(new Uri(path));
            // WPF groups LM Roman Demi and Slanted under Roman 10. Use the
            // actual font names, not a filename prefix or the WPF display group.
            var font = All.FirstOrDefault(f => f.Id == "roman"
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
