// Part 2, generator source: runs a LevelScript script and turns its output
// into a Level. Which tag becomes which object, and which definition value
// sets which script parameter, both come from the game definition. This is
// the only place in the C# tool that uses LevelScript, through the bridge
// library (LsBridge.cs).

using System;
using System.Collections.Generic;

namespace Playtester.Core
{
    public sealed class GeneratorSource : ILevelSource, IDisposable
    {
        IntPtr handle = IntPtr.Zero;
        string path = "";
        string error = "";
        List<string> scriptParams = new List<string>();

        // Whether the bridge library could be loaded: 0 not tried yet, 1 yes, -1 no.
        static int bridgeState;
        static string bridgeError = "";

        public bool Ready => handle != IntPtr.Zero;
        public string Path => path;
        public string Error => error;

        // Param names the script declares (derived params are left out).
        public IReadOnlyList<string> ScriptParams => scriptParams;

        // Compile warnings, then those of the last run.
        public string Warnings => Ready ? LsBridge.Read(LsBridge.lsb_warnings(handle)) : "";

        // Whether the native library is there and has the right version. When
        // it is not, `problem` says what is wrong in words.
        public static bool BridgeAvailable(out string problem)
        {
            if (bridgeState == 0)
            {
                try
                {
                    int version = LsBridge.lsb_version();
                    if (version == LsBridge.ExpectedVersion)
                    {
                        bridgeState = 1;
                    }
                    else
                    {
                        bridgeState = -1;
                        bridgeError = "The ls_bridge library has version " + version + ", but this tool needs version " +
                                      LsBridge.ExpectedVersion + ". Build the library again from this repository.";
                    }
                }
                catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException ||
                                          e is BadImageFormatException)
                {
                    bridgeState = -1;
                    bridgeError = "The ls_bridge library was not found (" + e.GetType().Name + "). " +
                                  "Build it with the C++ project and put it where the tool can find it.";
                }
            }
            problem = bridgeError;
            return bridgeState == 1;
        }

        // (Re)reads the script. On a compile error the previous version stays
        // usable and Error says what went wrong.
        public bool Load(string scriptPath)
        {
            path = scriptPath;
            if (!BridgeAvailable(out string problem))
            {
                error = problem;
                return false;
            }

            IntPtr g = LsBridge.lsb_load(LsBridge.Utf8(scriptPath));
            string loadError = LsBridge.Read(LsBridge.lsb_error(g));
            if (g == IntPtr.Zero || loadError.Length > 0)
            {
                error = loadError.Length > 0 ? loadError : "Cannot load " + scriptPath;
                if (g != IntPtr.Zero) LsBridge.lsb_free(g);   // keep the previous generator
                return false;
            }

            var names = new List<string>();
            int count = LsBridge.lsb_param_count(g);
            for (int i = 0; i < count; ++i) names.Add(LsBridge.Read(LsBridge.lsb_param_name(g, i)));

            Free();
            handle = g;
            scriptParams = names;
            error = "";
            return true;
        }

        // Bound definition values that the script has no param for. These are
        // mistakes of the programmer and are worth showing.
        public List<string> UnknownParams(GameDefinition game)
        {
            var unknown = new List<string>();
            foreach (var v in Def.GeneratorValues(game))
                if (!scriptParams.Contains(v.Name)) unknown.Add(v.Name);
            return unknown;
        }

        // Generates a level for this game and seed. The definition's bound
        // values are passed to the script's params of the same name.
        public Level Generate(GameDefinition game, ulong seed)
        {
            var level = new Level();
            if (!Ready) return level;

            var names = new List<string>();
            var values = new List<int>();
            foreach (var v in Def.GeneratorValues(game))
                if (scriptParams.Contains(v.Name))
                {
                    names.Add(v.Name);
                    values.Add(v.Value);
                }

            IntPtr[] ptrs = LsBridge.AllocAll(names.ToArray());
            int ok;
            try
            {
                ok = LsBridge.lsb_generate(handle, seed, ptrs, values.ToArray(), names.Count);
            }
            finally
            {
                LsBridge.FreeAll(ptrs);
            }
            if (ok == 0) return level;

            int w = LsBridge.lsb_width(handle), h = LsBridge.lsb_height(handle);
            level.Resize(w, h);

            // Each object's tags as one mask, in definition order.
            var grounds = new List<(int Object, int Mask)>();
            var things = new List<(int Object, int Mask)>();
            for (int i = 0; i < game.Objects.Count; ++i)
            {
                ObjectDef o = game.Objects[i];
                int mask = 0;
                foreach (var t in o.GeneratorTags) mask |= LsBridge.lsb_tag(handle, LsBridge.Utf8(t));
                if (mask == 0) continue;
                if (o.Layer == Layer.Ground) grounds.Add((i, mask));
                if (o.Layer == Layer.Thing) things.Add((i, mask));
            }

            int[] geo = ReadGrid(game.Generator.GroundGrid, w * h);
            int[] ents = ReadGrid(game.Generator.ThingGrid, w * h);
            for (int y = 0; y < level.Height; ++y)
            {
                for (int x = 0; x < level.Width; ++x)
                {
                    int i = level.Cell(x, y);
                    foreach (var m in grounds)
                        if ((geo[i] & m.Mask) != 0) { level.Ground[i] = m.Object; break; }
                    foreach (var m in things)
                        if ((ents[i] & m.Mask) != 0) { level.Thing[i] = m.Object; break; }
                }
            }
            return level;
        }

        // One grid of the last level; all empty (0) when the script has no such grid.
        int[] ReadGrid(string layer, int cells)
        {
            var cellsOut = new int[cells];
            if (cells == 0) return cellsOut;
            int n = LsBridge.lsb_read_grid(handle, LsBridge.Utf8(layer), cellsOut, cells);
            if (n < 0) Array.Clear(cellsOut, 0, cells);
            return cellsOut;
        }

        void Free()
        {
            if (handle != IntPtr.Zero)
            {
                LsBridge.lsb_free(handle);
                handle = IntPtr.Zero;
            }
        }

        public void Dispose()
        {
            Free();
            GC.SuppressFinalize(this);
        }

        ~GeneratorSource()
        {
            Free();
        }
    }
}
