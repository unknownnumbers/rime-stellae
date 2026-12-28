// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public static class StellaeCandidateFontNative {
    [DllImport("dwrite.dll")]
    private static extern int DWriteCreateFactory(int type, ref Guid iid, out IntPtr factory);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern int AddFontResourceEx(string path, uint flags, IntPtr reserved);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern bool RemoveFontResourceEx(string path, uint flags, IntPtr reserved);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wParam,
        IntPtr lParam, uint flags, uint milliseconds, out IntPtr result);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetFontCollection(IntPtr factory, out IntPtr collection, int refresh);
    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Unicode)]
    private delegate int FindFamily(IntPtr collection, string family, out uint index, out int exists);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetFamily(IntPtr collection, uint index, out IntPtr family);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetFirstMatchingFont(IntPtr family, int weight, int stretch, int style, out IntPtr font);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetFontProperty(IntPtr font);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetCount(IntPtr collection);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetFamilyNames(IntPtr family, out IntPtr names);
    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Unicode)]
    private delegate int FindLocale(IntPtr names, string locale, out uint index, out int exists);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetNameLength(IntPtr names, uint index, out uint length);
    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Unicode)]
    private delegate int GetName(IntPtr names, uint index, [Out] System.Text.StringBuilder buffer, uint size);

    private static T Method<T>(IntPtr instance, int index) where T : class {
        IntPtr pointer = Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), index * IntPtr.Size);
        return Marshal.GetDelegateForFunctionPointer(pointer, typeof(T)) as T;
    }

    // DirectWrite can group Demi and Slanted under Roman 10 even when the
    // regular face is gone. GetFirstMatchingFont returns the closest substitute.
    private static bool HasRegularFace(IntPtr collection, uint index) {
        const int weight = 400, stretch = 5, style = 0;
        IntPtr family = IntPtr.Zero, font = IntPtr.Zero;
        try {
            Marshal.ThrowExceptionForHR(Method<GetFamily>(collection, 4)(collection, index, out family));
            Marshal.ThrowExceptionForHR(Method<GetFirstMatchingFont>(family, 7)(family, weight, stretch, style, out font));
            return Method<GetFontProperty>(font, 4)(font) == weight
                && Method<GetFontProperty>(font, 5)(font) == stretch
                && Method<GetFontProperty>(font, 6)(font) == style
                && Method<GetFontProperty>(font, 10)(font) == 0; // No synthetic styles.
        } finally {
            if (font != IntPtr.Zero) Marshal.Release(font);
            if (family != IntPtr.Zero) Marshal.Release(family);
        }
    }

    private static string ReadFamilyName(IntPtr collection, uint index) {
        IntPtr family = IntPtr.Zero, names = IntPtr.Zero;
        try {
            Marshal.ThrowExceptionForHR(Method<GetFamily>(collection, 4)(collection, index, out family));
            Marshal.ThrowExceptionForHR(Method<GetFamilyNames>(family, 6)(family, out names));
            uint locale, length;
            int found;
            Marshal.ThrowExceptionForHR(Method<FindLocale>(names, 4)(names, "en-us", out locale, out found));
            if (found == 0) locale = 0;
            Marshal.ThrowExceptionForHR(Method<GetNameLength>(names, 7)(names, locale, out length));
            var buffer = new System.Text.StringBuilder((int)length + 1);
            Marshal.ThrowExceptionForHR(Method<GetName>(names, 8)(names, locale, buffer, length + 1));
            return buffer.ToString();
        } finally {
            if (names != IntPtr.Zero) Marshal.Release(names);
            if (family != IntPtr.Zero) Marshal.Release(family);
        }
    }

    public enum FaceState { Missing, RegularMissing, Installed }

    public sealed class FontSnapshot {
        private readonly Dictionary<string, FaceState> states =
            new Dictionary<string, FaceState>(StringComparer.OrdinalIgnoreCase);

        public IEnumerable<string> Names { get { return states.Keys; } }

        public FaceState StateOf(string name) {
            FaceState state;
            return states.TryGetValue(name, out state) ? state : FaceState.Missing;
        }

        private void Add(IntPtr collection, uint index, string name) {
            try {
                if (name == null) name = ReadFamilyName(collection, index);
                states[name] = HasRegularFace(collection, index) ? FaceState.Installed : FaceState.RegularMissing;
            } catch (System.IO.FileNotFoundException) {
                // A family can remain enumerable while its backing file is gone.
                if (name != null) states[name] = FaceState.Missing;
            }
        }

        internal FontSnapshot(IntPtr collection, string[] requested, bool listAll) {
            if (listAll) {
                int count = Method<GetCount>(collection, 3)(collection);
                for (uint i = 0; i < count; ++i) Add(collection, i, null);
            }
            var lookup = Method<FindFamily>(collection, 5);
            foreach (string name in requested) {
                if (states.ContainsKey(name)) continue;
                uint index;
                int exists;
                Marshal.ThrowExceptionForHR(lookup(collection, name, out index, out exists));
                if (exists != 0) Add(collection, index, name);
            }
        }
    }

    public static FontSnapshot Snapshot(string[] requested, bool listAll = false) {
        var iid = new Guid("b859ee5a-d838-4b5b-a2e8-1adc7d93db48");
        IntPtr factory, collection = IntPtr.Zero;
        Marshal.ThrowExceptionForHR(DWriteCreateFactory(0, ref iid, out factory));
        try {
            var getCollection = Method<GetFontCollection>(factory, 3);
            Marshal.ThrowExceptionForHR(getCollection(factory, out collection, 1));
            return new FontSnapshot(collection, requested, listAll);
        } finally {
            if (collection != IntPtr.Zero) Marshal.Release(collection);
            Marshal.Release(factory);
        }
    }
    public static bool HasFontFamily(string family) {
        return Snapshot(new[] { family }).StateOf(family) != FaceState.Missing;
    }

    public static string[] GetMissingRegularFaces(string[] families) {
        var snapshot = Snapshot(families);
        return Array.FindAll(families, name => snapshot.StateOf(name) != FaceState.Installed);
    }

    public static bool LoadFont(string path) {
        return AddFontResourceEx(path, 0, IntPtr.Zero) > 0;
    }

    public static bool UnloadFont(string path) {
        return RemoveFontResourceEx(path, 0, IntPtr.Zero);
    }

    public static void NotifyFontChange() {
        IntPtr result;
        SendMessageTimeout(new IntPtr(0xFFFF), 0x001D, IntPtr.Zero, IntPtr.Zero, 2, 500, out result);
    }
}
