// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using FaceState = StellaeCandidateFontNative.FaceState;

namespace Stellae.Settings
{
    // Capture one view per page. No WPF font objects survive a font change.
    internal sealed class FontCatalog
    {
        private readonly StellaeCandidateFontNative.FontSnapshot windows;
        private readonly Dictionary<string, FontAsset> assets;
        internal readonly Dictionary<FontAsset, FontAsset.UserFile[]> Registrations;

        internal FontCatalog(FontAsset.UserFile[] files, string[] selections = null)
        {
            assets = new Dictionary<string, FontAsset>(StringComparer.OrdinalIgnoreCase);
            foreach (var asset in FontAsset.All)
                foreach (var name in asset.Families) assets[name] = asset;
            var names = assets.Keys.Concat(FontAsset.Previous.SelectMany(f => f.Families))
                .Concat(selections ?? new string[0]).Distinct(StringComparer.OrdinalIgnoreCase);
            windows = StellaeCandidateFontNative.Snapshot(names.ToArray(), selections != null);
            // A managed copy is removed separately from independently installed styles.
            Registrations = (files ?? FontAsset.UserFiles()).GroupBy(f => f.Font)
                .Where(g => g.Any(f => f.Regular)).ToDictionary(g => g.Key,
                    g => g.Any(f => f.Managed) ? g.Where(f => f.Managed).ToArray() : g.ToArray());
            foreach (var older in FontAsset.Previous.Where(Registrations.ContainsKey))
                foreach (var name in older.Families)
                    if (!assets.ContainsKey(name) || !Registrations.ContainsKey(assets[name]))
                        assets[name] = older;
        }

        internal IEnumerable<string> Names { get { return windows.Names.Concat(assets.Keys.Where(Installed)); } }

        internal FontAsset Asset(string name)
        {
            FontAsset asset;
            return assets.TryGetValue(name, out asset) ? asset : null;
        }

        internal FaceState Status(string name)
        {
            var asset = Asset(name);
            if (asset != null && Registrations.ContainsKey(asset)) return FaceState.Installed;
            return windows.StateOf(name);
        }

        internal bool Installed(string name) { return Status(name) == FaceState.Installed; }

        internal bool Managed(string name)
        {
            var asset = Asset(name);
            FontAsset.UserFile[] files;
            return asset != null && Registrations.TryGetValue(asset, out files) && files[0].Managed;
        }

        internal FontFamily Preview(string name)
        {
            if (!Installed(name)) return null;
            var asset = Asset(name);
            if (asset != null && Managed(name))
            {
                // Render defaults from the immutable bundle only while installed.
                // WPF may still hold the previous system font collection after Apply.
                string path = asset.Core ? Path.Combine(FontAsset.Library, asset.FileName) : Registrations[asset][0].FilePath;
                if (File.Exists(path))
                    return new FontFamily(new Uri(Path.GetDirectoryName(path) + "\\"), "./" +
                        Path.GetFileName(path).Replace(",", ",,") + "#" + name);
            }
            return new FontFamily(name);
        }
    }
}
