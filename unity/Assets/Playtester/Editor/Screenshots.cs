// Tools > Vanguard Screenshots: the pictures of Vanguard for the README and
// the portfolio. Run it again after the tool changes, and the pictures show
// the new version the same way.
//
// It opens a second Vanguard window of a fixed size and shows it four ways:
// the start screen, the level page with the VANGUARD tab, the same level with
// GAME RULES, and WATCH halfway through an agent's run. Each view is saved as
// a PNG in docs/screenshots/ at the top of the repository, without Unity's
// title bar or tab. Then the window closes. Your own Vanguard window and its
// values are not touched.
//
// All the pictures use level 233 (The Hidden Chapel) with the game's default
// rules and damage counted like the game. On that level the Scout, Rosa and
// Greta survive and Bruno dies, so the reports differ. The VANGUARD picture
// shows Bruno's report with his way on the map. WATCH shows Greta, whose way
// is the longest, with the tiles she has walked as dots.
//
// The window is 1280 x 800 points, so it fits a laptop screen. On a screen
// with two pixels per point (a Retina Mac) the pictures are 2560 x 1600. On
// other screens the window grows until the pictures are at least 1600 x 1000.
//
// It takes about 15 seconds. Keep the mouse away from the new window while it
// runs, because pointing at the map or a report changes what the map shows.
// The Console says where the pictures went and how each was taken.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class Screenshots
    {
        const long LevelNumber = 233;
        const string ReportOf = "killer";   // Bruno, who dies on this level
        const string Watched = "hunter";    // Greta, who has the longest way
        static readonly Vector2 WindowPoints = new Vector2(1280, 800);
        static readonly Vector2 LeastPixels = new Vector2(1600, 1000);

        // Longer than the poster's rise and every soft entry (Widgets.EnterSoftly).
        const double Settle = 1.2;
        const double GiveUpSeconds = 60;

        public static string Folder => Path.Combine(ToolState.RepoRoot, "docs", "screenshots");

        static PlaytesterWindow window;
        static readonly Stack<IEnumerator> steps = new Stack<IEnumerator>();
        static double resumeAt, giveUpAt;
        static Func<bool> until;
        static readonly List<string> report = new List<string>();

        [MenuItem("Tools/Vanguard Screenshots")]
        static void TakeAll()
        {
            if (steps.Count > 0) return;   // already running
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Vanguard Screenshots: stop Play mode first.");
                return;
            }
            Directory.CreateDirectory(Folder);
            report.Clear();

            window = ScriptableObject.CreateInstance<PlaytesterWindow>();
            window.titleContent = new GUIContent("Vanguard");
            window.Show();
            window.position = Place();

            steps.Push(Script());
            until = () => window != null && window.State != null;   // CreateGUI has run
            giveUpAt = EditorApplication.timeSinceStartup + GiveUpSeconds;
            EditorApplication.update += Tick;
        }

        // The fixed size, near the top left of the Unity window.
        static Rect Place()
        {
            float ppp = EditorGUIUtility.pixelsPerPoint;
            float w = Mathf.Max(WindowPoints.x, Mathf.Ceil(LeastPixels.x / ppp));
            float h = Mathf.Max(WindowPoints.y, Mathf.Ceil(LeastPixels.y / ppp));
            Rect main = EditorGUIUtility.GetMainWindowPosition();
            return new Rect(main.x + 40, main.y + 50, w, h);
        }

        // What the window shows, one view after another. A number waits that
        // many seconds; a condition waits until it is true.
        static IEnumerator Script()
        {
            yield return Settle;
            yield return Shot("start-screen");

            window.OpenGame(0);
            yield return Settle;
            window.ChooseExpedition(ToolMode.Solo, new VisualElement());
            yield return Settle;
            window.SeedChanged(LevelNumber);
            window.SetTab(LeftTab.Scout);
            window.SelectMember(IndexOf(ReportOf));
            yield return Settle;
            window.SetHoverCheck(ToolState.AgentPathPrefix + ReportOf);
            yield return 0.4;
            yield return Shot("level-vanguard");

            window.SetHoverCheck("");
            window.SetTab(LeftTab.Elements);
            yield return Settle;
            yield return Shot("level-rules");

            int half = Math.Max(1, window.State.AgentGameOf(Watched).Moves.Count / 2);
            window.WatchMember(IndexOf(Watched));
            yield return (Func<bool>)(() => window.RunningGame != null && window.RunningGame.Turn >= half);
            window.RunningGame.Pause();
            yield return 0.6;   // the hero's slide ends
            yield return Shot("watch");
        }

        static int IndexOf(string personaId)
        {
            List<ScoutPanel.Member> members = ScoutPanel.Members(window.State.Game);
            for (int i = 0; i < members.Count; ++i)
                if (members[i].Persona != null && members[i].Persona.Id == personaId) return i;
            return 0;
        }

        // The window must have the focus to be captured, and Unity gives it on
        // the next update, so the picture is taken a moment later.
        static IEnumerator Shot(string name)
        {
            window.Focus();
            window.Repaint();
            yield return 0.4;
            window.Focus();
            Texture2D picture = Capture(window, out string how);
            if (picture == null)
            {
                report.Add(name + ".png: not taken");
                yield break;
            }
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), picture.EncodeToPNG());
            report.Add(name + ".png: " + picture.width + " x " + picture.height + " (" + how + ")");
            UnityEngine.Object.DestroyImmediate(picture);
        }

        static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (window == null)
            {
                Finish("the window was closed");
                return;
            }
            if (until != null)
            {
                if (!until() && now < giveUpAt) return;
                until = null;
            }
            else if (now < resumeAt) return;

            try
            {
                while (steps.Count > 0)
                {
                    IEnumerator top = steps.Peek();
                    if (!top.MoveNext())
                    {
                        steps.Pop();
                        continue;
                    }
                    object step = top.Current;
                    if (step is IEnumerator inner)
                    {
                        steps.Push(inner);
                        continue;
                    }
                    if (step is Func<bool> condition)
                    {
                        until = condition;
                        giveUpAt = now + GiveUpSeconds;
                        return;
                    }
                    resumeAt = now + Convert.ToDouble(step ?? 0.0);
                    return;
                }
                Finish(null);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Finish(e.Message);
            }
        }

        static void Finish(string problem)
        {
            EditorApplication.update -= Tick;
            steps.Clear();
            until = null;
            if (window != null) window.Close();
            window = null;
            string list = string.Join("\n", report);
            if (problem == null) Debug.Log("Vanguard Screenshots: saved in " + Folder + "\n" + list);
            else Debug.LogWarning("Vanguard Screenshots stopped: " + problem + "\n" + list);
        }

        // ── Capture ─────────────────────────────────────────────────────────

        // The window's own pixels, at the screen's full resolution. Unity's
        // CaptureEditorWindow is tried first. When a part of its picture stays
        // black, the window is grabbed again with its size in pixels, and as
        // a last way the pixels are read from the screen. `how` says which
        // way worked.
        static Texture2D Capture(EditorWindow w, out string how)
        {
            float ppp = EditorGUIUtility.pixelsPerPoint;
            int width = Mathf.RoundToInt(w.position.width * ppp);
            int height = Mathf.RoundToInt(w.position.height * ppp);

            how = "CaptureEditorWindow";
            Texture2D picture = Grab(w, width, height, false);
            if (Filled(picture)) return picture;
            Destroy(picture);

            how = "GrabPixels in pixels";
            picture = Grab(w, width, height, true);
            if (Filled(picture)) return picture;
            Destroy(picture);

            how = "ReadScreenPixel";
            picture = ReadScreen(w);
            if (picture == null) how = "failed";
            return picture;
        }

        static Texture2D Grab(EditorWindow w, int width, int height, bool rectInPixels)
        {
            // The format Unity's own tools use for this: 8 bits in a Gamma
            // project, half floats in a Linear one, with no sRGB conversion.
            var desc = new RenderTextureDescriptor(width, height,
                PlayerSettings.colorSpace == ColorSpace.Gamma ? RenderTextureFormat.ARGB32 : RenderTextureFormat.ARGBHalf, 0)
            {
                sRGB = false,
                msaaSamples = 1,
                useMipMap = false,
            };
            var rt = new RenderTexture(desc);
            try
            {
                if (!rectInPixels)
                {
                    if (!InternalEditorUtility.CaptureEditorWindow(w, rt)) return null;
                }
                else if (!GrabInPixels(w, rt, width, height)) return null;
                return Read(rt);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Vanguard Screenshots: " + e.Message);
                return null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        // The same as CaptureEditorWindow, with the window's size in pixels.
        // GrabPixels is internal, so it is found by name.
        static bool GrabInPixels(EditorWindow w, RenderTexture rt, int width, int height)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            object host = typeof(EditorWindow).GetField("m_Parent", any)?.GetValue(w);
            if (host == null) return false;
            MethodInfo grab = null;
            for (Type t = host.GetType(); t != null && grab == null; t = t.BaseType)
                grab = t.GetMethod("GrabPixels", any | BindingFlags.DeclaredOnly, null,
                                   new[] { typeof(RenderTexture), typeof(Rect) }, null);
            if (grab == null) return false;

            RenderTexture tmp = RenderTexture.GetTemporary(rt.descriptor);
            grab.Invoke(host, new object[] { tmp, new Rect(0, 0, width, height) });
            var flip = EditorGUIUtility.LoadRequired("SceneView/BlitSceneViewCapture.mat") as Material;
            if (flip != null) Graphics.Blit(tmp, rt, flip);
            else Graphics.Blit(tmp, rt);
            RenderTexture.ReleaseTemporary(tmp);
            return true;
        }

        static Texture2D ReadScreen(EditorWindow w)
        {
            Rect r = w.position;
            int width = Mathf.RoundToInt(r.width), height = Mathf.RoundToInt(r.height);
            Color[] pixels = InternalEditorUtility.ReadScreenPixel(r.position, width, height);
            if (pixels == null || pixels.Length != width * height) return null;
            var picture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            picture.SetPixels(pixels);
            picture.Apply(false);
            Opaque(picture);
            return picture;
        }

        static Texture2D Read(RenderTexture rt)
        {
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = rt;
            var picture = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            picture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
            picture.Apply(false);
            RenderTexture.active = before;
            Opaque(picture);
            return picture;
        }

        // The window has no see-through parts, so the PNG has none either.
        static void Opaque(Texture2D picture)
        {
            Color32[] pixels = picture.GetPixels32();
            for (int i = 0; i < pixels.Length; ++i) pixels[i].a = 255;
            picture.SetPixels32(pixels);
            picture.Apply(false);
        }

        // False when a quarter of the picture is all black. Vanguard's darkest
        // colour is not black, so such a quarter was never drawn.
        static bool Filled(Texture2D picture)
        {
            if (picture == null) return false;
            const int n = 12;
            for (int qx = 0; qx < 2; ++qx)
            for (int qy = 0; qy < 2; ++qy)
            {
                bool drawn = false;
                for (int i = 0; i < n && !drawn; ++i)
                for (int j = 0; j < n && !drawn; ++j)
                {
                    int x = (int)((qx + (i + 0.5f) / n) * picture.width / 2);
                    int y = (int)((qy + (j + 0.5f) / n) * picture.height / 2);
                    Color c = picture.GetPixel(x, y);
                    if (c.r + c.g + c.b > 0.02f) drawn = true;
                }
                if (!drawn) return false;
            }
            return true;
        }

        static void Destroy(Texture2D picture)
        {
            if (picture != null) UnityEngine.Object.DestroyImmediate(picture);
        }
    }
}
