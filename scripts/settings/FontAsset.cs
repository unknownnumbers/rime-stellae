// SPDX-License-Identifier: GPL-3.0-only
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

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

        internal bool Available()
        {
            if (Id != "cjk") return StellaeCandidateFontNative.HasFontFamily(Family);
            return StellaeCandidateFontNative.GetMissingFamilies(new[] {
                "Noto Sans CJK SC", "Noto Sans CJK TC", "Noto Sans CJK HK", "Noto Sans CJK JP", "Noto Sans CJK KR"
            }).Length == 0;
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

        internal bool Remove()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(FontKey, true))
            {
                if (!Owns(key)) throw new IOException("Windows manages " + Family);
                bool shared = key.GetValueNames().Any(name => !String.Equals(name, registration, StringComparison.OrdinalIgnoreCase) &&
                    String.Equals(key.GetValue(name) as string, InstalledPath, StringComparison.OrdinalIgnoreCase));
                key.DeleteValue(registration);
                Remember(false);
                if (shared) return true;
                StellaeCandidateFontNative.UnloadFont(InstalledPath);
                StellaeCandidateFontNative.NotifyFontChange();
                try { File.Delete(InstalledPath); }
                catch (IOException) { return false; }
                catch (UnauthorizedAccessException) { return false; }
                return true;
            }
        }
    }
}
