// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Stellae.Settings
{
    // The native frontend already supports ordered, range-limited font families.
    // Keep its three ScriptFonts registry entries and the setup-owned glyph file intact.
    internal sealed class CjkFonts
    {
        private const string Header = "# Stellae Settings CJK v1";
        private const string Automatic = "@glyph";
        private static readonly string[] Ranges = {
            "1100:11FF", "2E80:9FFF", "A960:A97F", "AC00:D7FF", "F900:FAFF",
            "FE10:FE1F", "FE30:FE6F", "FF01:FFEF", "1AFF0:1B16F", "20000:3347F"
        };
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private readonly string path;
        private readonly string original;
        internal readonly string List;
        internal readonly bool External;

        internal static string Default(string glyph) { return "Noto Sans CJK " + glyph; }

        internal CjkFonts(Preferences preferences)
        {
            path = Path.Combine(preferences.Folder, "stellae_candidate_font.yaml");
            original = File.Exists(path) ? File.ReadAllText(path) : null;
            List = Default(preferences.Glyph);
            if (original == null) return;
            var lines = original.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length < 2 || lines[0] != Header || !lines[1].StartsWith("# "))
            {
                External = true;
                return;
            }
            List = Substitute(lines[1].Substring(2), Automatic, List);
        }

        private static string Substitute(string list, string from, string to)
        {
            return String.Join("\t", ScriptFont.Parse(list).Select(n => n == from ? to : n)
                .Distinct(StringComparer.OrdinalIgnoreCase));
        }

        internal static string ChangeGlyph(string list, string region, Func<string, bool> installed)
        {
            return String.Join("\t", ScriptFont.Parse(list).Select(name => {
                var family = CjkFamily.Find(name);
                string face = family == null ? null : family.InstalledFace(region, installed);
                return face != null && installed(face) ? face : name;
            }).Distinct(StringComparer.OrdinalIgnoreCase));
        }

        private static string Face(string list, string glyph)
        {
            var parts = new List<string>();
            foreach (string name in ScriptFont.Parse(list))
                foreach (string range in Ranges) parts.Add(name + ":" + range);
            // Preserve the existing fallback for numbers, other scripts and rare ideographs.
            parts.Add(Default(glyph));
            parts.Add("Microsoft YaHei");
            parts.Add("SimSun-ExtB:20000:2EBE0");
            parts.Add("SimSun-ExtG:2EBF0:2EE5D");
            parts.Add("SimSun-ExtG:30000:323AF");
            parts.Add("Jigmo2:20000:2EE5D");
            parts.Add("Jigmo2:2F800:2FA1D");
            parts.Add("Jigmo3:30000:33479");
            return String.Join(",", parts);
        }

        // StellaeStyle.h reads each UTF-8 face setting into a 2047-byte buffer.
        internal static bool Fits(string list, string glyph)
        {
            return Utf8.GetByteCount(Face(list, glyph)) < 2047;
        }

        private static string Contents(string list, string glyph)
        {
            if (list == Default(glyph)) return null;
            string face = "'" + Face(list, glyph).Replace("'", "''") + "'";
            return Header + "\n# " + Substitute(list, Default(glyph), Automatic) +
                "\npatch:\n  style/font_face: " + face + "\n  style/label_font_face: " + face +
                "\n  style/comment_font_face: " + face + "\n";
        }

        internal bool Current()
        {
            return original == (File.Exists(path) ? File.ReadAllText(path) : null);
        }

        private void Write(string value)
        {
            if (value == null) { File.Delete(path); return; }
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, value, Utf8);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        internal Action Save(string list, string glyph)
        {
            if (External || !Current()) throw new IOException(Path.GetFileName(path));
            string next = Contents(list, glyph);
            if (next == original) return delegate { };
            Write(next);
            return () => Write(original);
        }
    }
}
