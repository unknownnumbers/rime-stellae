// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stellae.Settings
{
    // The picker uses family names. DirectWrite and the persisted Rime patch
    // need the actual face name, including upstream's HC, J and K suffixes.
    internal sealed class CjkFamily
    {
        internal static readonly string[] Regions = { "SC", "TC", "HK", "JP", "KR" };
        internal const string Original = "Original";
        internal static readonly CjkFamily PreviousKai = new CjkFamily("Stellae WenKai", "GB", "TC", null, null, "KR", "");
        internal static readonly CjkFamily Kai = new CjkFamily("Stellae Kai", Regions);
        internal static readonly CjkFamily[] All = {
            new CjkFamily("Noto Sans CJK", "SC", "TC", "HK", "JP", "KR"),
            new CjkFamily("Source Han Sans", "SC", "TC", "HC", "", "K"),
            new CjkFamily("Source Han Serif", "SC", "TC", "HC", "", "K"),
            new CjkFamily("Sarasa Gothic", "SC", "TC", "HC", "J", "K"),
            new CjkFamily("Sarasa Fixed", "SC", "TC", "HC", "J", "K"),
            Kai
        };

        internal readonly string Label;
        internal readonly string[] Codes;
        private readonly string[] faces;

        private CjkFamily(string name, params string[] suffixes)
        {
            Label = name;
            Codes = suffixes.Length == Regions.Length ? Regions : Regions.Concat(new[] { Original }).ToArray();
            faces = suffixes.Select(s => s == null ? null : s == "" ? name : name + " " + s).ToArray();
        }

        internal IEnumerable<string> Names { get { return faces.Where(n => n != null); } }

        internal static string CurrentName(string name)
        {
            return name == "LXGW WenKai" || name == "LXGW WenKai GB" || name == "LXGW WenKai TC" ||
                name == "LXGW WenKai KR" ? "Stellae" + name.Substring(4) : name;
        }

        internal static CjkFamily Find(string name)
        {
            name = CurrentName(name);
            if (PreviousKai.Names.Contains(name, StringComparer.OrdinalIgnoreCase)) return PreviousKai;
            return All.FirstOrDefault(f => f.Names.Contains(name, StringComparer.OrdinalIgnoreCase));
        }

        internal static string KaiReplacement(string name, string region)
        {
            string code = PreviousKai.Code(name);
            if (code == null) return name;
            return Kai.Face(code == Original ? region : code) ?? Kai.Face("SC");
        }

        internal static string Display(string name)
        {
            var family = Find(name);
            if (CurrentName(name) != name) return "LXGW WenKai";
            return family == null ? name : family.Label;
        }

        internal string Face(string code)
        {
            int index = Array.IndexOf(Codes, code);
            return index < 0 ? null : faces[index];
        }

        internal string InstalledFace(string code, Func<string, bool> installed)
        {
            string name = Face(code);
            if (name == null || installed(name) || this != PreviousKai) return name;
            string previous = "LXGW" + name.Substring("Stellae".Length);
            return installed(previous) ? previous : name;
        }

        internal string Code(string name)
        {
            name = CurrentName(name);
            int index = Array.FindIndex(faces, n => String.Equals(n, name, StringComparison.OrdinalIgnoreCase));
            return index < 0 ? null : Codes[index];
        }

        internal string Preferred(string glyph, Func<string, bool> installed)
        {
            string target = InstalledFace(glyph, installed);
            if (target != null && installed(target)) return target;
            string original = InstalledFace(Original, installed);
            if (original != null && installed(original)) return original;
            return Codes.Select(c => InstalledFace(c, installed)).FirstOrDefault(n => n != null && installed(n))
                ?? target ?? original ?? Names.First();
        }
    }
}
