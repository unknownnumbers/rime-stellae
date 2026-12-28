// SPDX-License-Identifier: GPL-3.0-only
using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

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

        internal virtual FontCatalog ReadFonts(string[] selections = null)
        {
            return new FontCatalog(null, selections);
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
                // Older candidate windows use Roman when ScriptFonts is absent.
                key.SetValue("ScriptFonts", names, RegistryValueKind.MultiString);
            }
        }

        internal virtual string[] ReadCandidateLabels()
        {
            using (var user = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry32))
            using (var key = user.OpenSubKey(@"Software\RimeStellae"))
            {
                var value = key == null ? null : key.GetValue("CandidateLabels") as string[];
                return value != null && value.Length == 3 ? value : LabelDefaults();
            }
        }

        internal static string[] LabelDefaults() { return new[] { "follow", "auto", "@default" }; }

        internal virtual void SetCandidateLabels(string[] value)
        {
            using (var user = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry32))
            using (var key = user.OpenSubKey(@"Software\RimeStellae", true))
            {
                if (value.SequenceEqual(LabelDefaults())) key.DeleteValue("CandidateLabels", false);
                else key.SetValue("CandidateLabels", value, RegistryValueKind.MultiString);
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
            return RunLines(exe, null, args);
        }

        internal virtual void ApplyPacks(string user, IList<Pack.Change> plan, Action<PackProgress> report)
        {
            new PackDeployment(this, user, plan, report).Run();
        }

        // Same short maintenance handshake as StellaeDeployer. It must release
        // its mutex before EndMaintenance, or the server stays disabled.
        internal virtual void ActivatePacks(Action swap)
        {
            string username = Environment.UserName;
            Mutex server;
            using (var exclusive = Enter("RimeStellaeDeployerExclusiveMutex"))
            {
                if (!Mutex.TryOpenExisting("RimeStellaeServer-" + username, out server))
                {
                    using (Enter("RimeStellaeDeployerMutex")) swap();
                    return;
                }
                using (server)
                using (var channel = new NamedPipeClientStream(".", username + @"\RimeStellaeNamedPipe",
                                                                PipeDirection.InOut, PipeOptions.Asynchronous))
                {
                    channel.Connect(1500);
                    SwitchPacks(channel, "RimeStellaeDeployerMutex", swap);
                }
            }
        }

        private static Mutex Enter(string name)
        {
            bool created;
            var gate = new Mutex(false, name, out created);
            if (created) return gate;
            gate.Dispose();
            throw new PackException(PackError.Busy);
        }

        internal static void SwitchPacks(Stream channel, string mutex, Action swap)
        {
            // WeaselIPC.h: PipeMessage is three DWORDs, reply is one DWORD.
            const int startMaintenance = 0x8009, endMaintenance = 0x800A;
            bool started = false, committed = false;
            try
            {
                using (Enter(mutex))
                {
                    started = true;
                    Maintenance(channel, startMaintenance);
                    swap();
                    committed = true;
                }
            }
            finally
            {
                if (started)
                {
                    try { Maintenance(channel, endMaintenance); }
                    // Preserve the original failure (and the recovery path) if the swap failed.
                    catch (IOException) { if (committed) throw new PackException(PackError.Reload); }
                }
            }
        }

        private static void Maintenance(Stream channel, int message)
        {
            var request = new byte[12];
            BitConverter.GetBytes(message).CopyTo(request, 0);
            channel.Write(request, 0, request.Length);
            var reply = channel.ReadAsync(new byte[4], 0, 4);
            if (System.Threading.Tasks.Task.WaitAny(new[] { reply }, 15000) == -1 ||
                reply.GetAwaiter().GetResult() != 4) throw new IOException();
        }

        internal virtual Result RunLines(string exe, Action<string> receive, params string[] args)
        {
            var start = new ProcessStartInfo {
                FileName = Path.Combine(Home, exe),
                Arguments = String.Join(" ", Array.ConvertAll(args, Quote)),
                WorkingDirectory = Home, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8
            };
            using (var child = Process.Start(start))
            {
                var result = new Result();
                if (receive == null) result.Output = child.StandardOutput.ReadToEnd().TrimEnd('\n', '\r');
                else
                {
                    string line;
                    while ((line = child.StandardOutput.ReadLine()) != null) receive(line);
                }
                child.WaitForExit();
                result.Exit = child.ExitCode;
                return result;
            }
        }
    }
}
