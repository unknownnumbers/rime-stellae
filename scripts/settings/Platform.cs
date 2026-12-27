// SPDX-License-Identifier: GPL-3.0-only
using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows.Media;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Stellae.Settings
{
    internal sealed class Preferences
    {
        internal string Language, Group, Output, Glyph, Folder;
        internal bool Matches(Preferences other)
        {
            return other.Group == Group && other.Output == Output && other.Glyph == Glyph &&
                   String.Equals(Folder, other.Folder, StringComparison.OrdinalIgnoreCase);
        }
        internal Preferences Copy() { return (Preferences)MemberwiseClone(); }
    }

    internal sealed class Result
    {
        internal int Exit;
        internal string Output = "";
        internal string[] Lines { get { return Output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries); } }
    }

    // Use the existing setup and deployer entry points as the single writers.
    // The settings window does not need administrator rights.
    internal class Platform
    {
        internal const string Setup = "StellaeSetup.exe";
        internal const string Deployer = "StellaeDeployer.exe";
        internal static string Home { get { return AppDomain.CurrentDomain.BaseDirectory; } }
        internal static string BundleVersion()
        {
            // A scheme-only release can carry a settings executable built for an earlier bundle.
            string path = Path.Combine(Home, "bundle-inputs.json");
            if (File.Exists(path))
            {
                var version = Regex.Match(File.ReadAllText(path), @"""bundleVersion""\s*:\s*""([0-9.]+)""");
                if (version.Success) return version.Groups[1].Value;
            }
            return typeof(Platform).Assembly.GetName().Version.ToString();
        }

        internal static string DefaultFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RimeStellae"); }
        }

        internal virtual Preferences Read()
        {
            using (var user = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry32))
            using (var key = user.OpenSubKey(@"Software\RimeStellae"))
            {
                if (key == null) throw new InvalidOperationException("Stellae is not installed.");
                var language = key.GetValue("Language", "eng") as string;
                var path = key.GetValue("RimeUserDir", "") as string;
                return new Preferences {
                    Language = language,
                    Group = key.GetValue("InputLanguage", "zh-HK") as string,
                    Output = key.GetValue("OutputScript", "SC") as string,
                    Glyph = key.GetValue("GlyphRegion", "SC") as string,
                    Folder = String.IsNullOrEmpty(path) ? DefaultFolder : path
                };
            }
        }

        internal virtual IEnumerable<FontFamily> PreviewFamilies()
        {
            // Per-user fonts can be available before WPF refreshes its system list.
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                      @"Microsoft\Windows\Fonts");
            if (Directory.Exists(folder))
            {
                foreach (string file in Directory.GetFiles(folder, "RymCp-*-NotoSansCJK-Regular.ttc"))
                    foreach (var family in Fonts.GetFontFamilies(new Uri(folder + "\\"), "./" + Path.GetFileName(file)))
                        yield return family;
            }
            foreach (var family in Fonts.SystemFontFamilies) yield return family;
        }

        internal virtual string[] ReadScriptFonts()
        {
            using (var user = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry32))
            using (var key = user.OpenSubKey(@"Software\RimeStellae"))
            {
                var names = key == null ? null : key.GetValue("ScriptFonts") as string[];
                return names != null && names.Length == 3 ? names : ScriptFont.Defaults();
            }
        }

        internal virtual void SetScriptFonts(string[] names)
        {
            using (var user = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry32))
            using (var key = user.OpenSubKey(@"Software\RimeStellae", true))
            {
                if (names.SequenceEqual(ScriptFont.Defaults())) key.DeleteValue("ScriptFonts", false);
                else key.SetValue("ScriptFonts", names, RegistryValueKind.MultiString);
            }
        }

        private static string Quote(string text)
        {
            // CommandLineToArgvW doubles trailing backslashes before a closing quote.
            if (text.IndexOf('"') >= 0) throw new ArgumentException();
            if (text.Length != 0 && text.IndexOfAny(new[] { ' ', '\t' }) < 0) return text;
            return "\"" + Regex.Replace(text, @"\\+$", m => m.Value + m.Value) + "\"";
        }

        internal virtual Result Run(string exe, params string[] args)
        {
            var start = new ProcessStartInfo {
                FileName = Path.Combine(Home, exe),
                Arguments = String.Join(" ", Array.ConvertAll(args, Quote)),
                WorkingDirectory = Home, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8
            };
            using (var child = Process.Start(start))
            {
                var result = new Result { Output = child.StandardOutput.ReadToEnd().TrimEnd('\n', '\r') };
                child.WaitForExit();
                result.Exit = child.ExitCode;
                return result;
            }
        }
    }
}
