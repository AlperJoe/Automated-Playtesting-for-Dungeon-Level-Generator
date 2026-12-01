// Part 2, generator source: the C functions of the LevelScript bridge
// library (src/bridge/ls_bridge.h). This file only declares them and
// converts strings; GeneratorSource.cs is the part that uses them.
//
// Strings go to the library as UTF-8 bytes with a 0 at the end, and come
// back as pointers read with Marshal.PtrToStringUTF8. Doing the conversion
// here, by hand, works the same in .NET, in Unity's Mono and in IL2CPP.

using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Playtester.Core
{
    internal static class LsBridge
    {
        // ls_bridge.dll on Windows, libls_bridge.so on Linux, libls_bridge.dylib on macOS.
        const string Lib = "ls_bridge";

        // Must match LSB_VERSION in ls_bridge.h.
        public const int ExpectedVersion = 1;

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern int lsb_version();

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr lsb_load(byte[] scriptPath);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern void lsb_free(IntPtr g);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr lsb_error(IntPtr g);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr lsb_warnings(IntPtr g);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern int lsb_param_count(IntPtr g);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr lsb_param_name(IntPtr g, int index);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern int lsb_tag(IntPtr g, byte[] qualifiedName);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern int lsb_generate(IntPtr g, ulong seed, IntPtr[] names, int[] values, int count);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern int lsb_width(IntPtr g);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern int lsb_height(IntPtr g);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern int lsb_read_grid(IntPtr g, byte[] layer, [Out] int[] output, int outLen);

        // ── String helpers ──────────────────────────────────────────────────

        public static byte[] Utf8(string s)
        {
            byte[] text = Encoding.UTF8.GetBytes(s ?? "");
            var z = new byte[text.Length + 1];   // the last byte stays 0
            Buffer.BlockCopy(text, 0, z, 0, text.Length);
            return z;
        }

        public static string Read(IntPtr p)
        {
            return p == IntPtr.Zero ? "" : (Marshal.PtrToStringUTF8(p) ?? "");
        }

        // Copies each name into unmanaged memory, for a `const char* const*`.
        // FreeAll must be called afterwards.
        public static IntPtr[] AllocAll(string[] names)
        {
            var ptrs = new IntPtr[names.Length];
            for (int i = 0; i < names.Length; ++i)
            {
                byte[] z = Utf8(names[i]);
                ptrs[i] = Marshal.AllocHGlobal(z.Length);
                Marshal.Copy(z, 0, ptrs[i], z.Length);
            }
            return ptrs;
        }

        public static void FreeAll(IntPtr[] ptrs)
        {
            foreach (var p in ptrs)
                if (p != IntPtr.Zero) Marshal.FreeHGlobal(p);
        }
    }
}
