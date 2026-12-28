// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Stellae.Settings
{
    // A short-lived process gives librime its own config cache and releases all
    // mappings before the settings window swaps the completed files.
    internal static class PackCompiler
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Traits
        {
            internal int Size;
            [MarshalAs(UnmanagedType.LPUTF8Str)] internal string Shared;
            [MarshalAs(UnmanagedType.LPUTF8Str)] internal string User;
            internal IntPtr Name, Code, Version;
            [MarshalAs(UnmanagedType.LPUTF8Str)] internal string App;
            internal IntPtr Modules;
            internal int Level;
            [MarshalAs(UnmanagedType.LPUTF8Str)] internal string Logs;
            [MarshalAs(UnmanagedType.LPUTF8Str)] internal string Prebuilt;
            [MarshalAs(UnmanagedType.LPUTF8Str)] internal string Build;
        }

        [DllImport("rime.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void RimeSetup(ref Traits traits);
        [DllImport("rime.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void RimeDeployerInitialize(IntPtr traits);
        [DllImport("rime.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int RimeDeploySchema([MarshalAs(UnmanagedType.LPUTF8Str)] string path);
        [DllImport("rime.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int RimeDeployConfigFile(string file, string version);
        [DllImport("rime.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void RimeFinalize();

        internal static int Run(string[] args)
        {
            try
            {
                string stage = Pack.LocalPath(args[1]);
                if (!Path.GetFileName(stage).StartsWith(".stellae-packs-", StringComparison.Ordinal)) return 2;
                bool config = args.Length == 2;
                if (!args.Skip(2).All(PackDeployment.Tables.Contains)) return 2;
                string prebuilt = Path.Combine(stage, "build");
                string build = config ? prebuilt : Directory.CreateDirectory(Path.Combine(stage, args[2])).FullName;
                var traits = new Traits {
                    Size = Marshal.SizeOf(typeof(Traits)) - sizeof(int),
                    Shared = Path.Combine(Platform.Home, "data"),
                    User = config ? Path.Combine(stage, "headers") : stage,
                    App = "rime.stellae.packs", Level = 2, Logs = stage,
                    Prebuilt = prebuilt, Build = build
                };
                RimeSetup(ref traits);
                RimeDeployerInitialize(IntPtr.Zero);
                try
                {
                    if (config)
                        return RimeDeployConfigFile(PackDeployment.Schema, "schema/version") == 1 ? 0 : 1;

                    // Reuse the running profile's Chinese syllabary. The small
                    // private prism has no spelling rules and is never installed.
                    foreach (string name in args.Skip(2))
                    {
                        string id = "index_" + name;
                        string path = Path.Combine(stage, id + ".schema.yaml");
                        File.WriteAllText(path, "schema:\n  schema_id: " + id + "\n  name: Pack\n  version: '1'\n" +
                            "translator:\n  dictionary: cn_stellae\n  prism: " + id + "\n  packs: [" + name + "]\n",
                            Encoding.ASCII);
                        if (RimeDeploySchema(path) != 1 || new FileInfo(Path.Combine(build, name + ".table.bin")).Length == 0)
                            return 1;
                        if (File.Exists(Path.Combine(build, "cn_stellae.table.bin"))) return 3;
                        Console.WriteLine(name);
                    }
                    return 0;
                }
                finally { RimeFinalize(); }
            }
            catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
        }
    }
}
