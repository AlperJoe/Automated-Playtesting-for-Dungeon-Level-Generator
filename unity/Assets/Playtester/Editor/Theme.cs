// Part 5 in Unity, the Vanguard look: the colours, the two type faces and the
// pictures. Every screen of the window takes them from here.
//
// The look is a poster on a dungeon guild's wall: ink black, bone white, blood
// red and brass, big stencil letters, halftone dots. The map keeps the colours
// of the game definition; only the frame and the print style around them come
// from here (see MapView).
//
// Type: Big Shoulders Stencil for headlines, numbers and buttons, Big
// Shoulders for labels, and Inter for the small lines that are read as
// sentences (flavour lines, descriptions, notes), because a condensed face
// is hard to read that small. Big Shoulders is from Google Fonts (SIL Open
// Font License, see Resources/VanguardFonts/OFL.txt) and Inter is under the
// same licence (OFL-Inter.txt). The Big Shoulders faces are made into fixed weights,
// because Unity's text cannot use a variable font's axes. The fonts are set
// from code, because the editor's own theme sets a font that wins over a font
// set in USS. A text gets a face by its class:
//   vg-stencil        stencil, black (900)
//   vg-stencil-bold   stencil, bold (700)
//   vg-heavy          plain, extra bold (800)
//   vg-body           Inter, regular, for sentences in small type
//   (no class)        plain, bold (700)
// Texts inside Unity's own controls (the number boxes, the buttons) get the
// plain face too, so no text falls back to the editor's own font.
//
// The pictures (the five category emblems, the poster drawings, the halftone
// dots and the Scout's portrait) were drawn for this project.

using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class Theme
    {
        public static readonly Color Ink = new Color32(0x12, 0x10, 0x16, 255);
        public static readonly Color InkDeep = new Color32(0x0A, 0x09, 0x0C, 255);
        public static readonly Color Soot = new Color32(0x1E, 0x1A, 0x20, 255);
        public static readonly Color Raised = new Color32(0x2A, 0x24, 0x2B, 255);
        public static readonly Color Line = new Color32(0x5A, 0x4E, 0x57, 255);
        public static readonly Color Bone = new Color32(0xED, 0xE3, 0xCF, 255);
        public static readonly Color Muted = new Color32(0xB5, 0xAA, 0x9C, 255);
        public static readonly Color Faint = new Color32(0xA3, 0x9A, 0x8E, 255);
        public static readonly Color Blood = new Color32(0xC8, 0x35, 0x2B, 255);
        public static readonly Color BloodDark = new Color32(0x8E, 0x21, 0x1B, 255);
        public static readonly Color Brass = new Color32(0xD9, 0xA4, 0x41, 255);
        public static readonly Color Alive = new Color32(0x7C, 0xC5, 0x76, 255);   // a full HP bar, a passed order

        const string FontFolder = "Assets/Playtester/Resources/VanguardFonts/";
        const string ArtFolder = "Assets/Playtester/Editor/Art/";

        static Font stencil, stencilBold, plain, heavy, body;

        static Font Load(ref Font cache, string file)
        {
            if (cache == null) cache = AssetDatabase.LoadAssetAtPath<Font>(FontFolder + file);
            return cache;
        }

        public static Font Stencil => Load(ref stencil, "BigShouldersStencil-Black.ttf");
        public static Font StencilBold => Load(ref stencilBold, "BigShouldersStencil-Bold.ttf");
        public static Font Plain => Load(ref plain, "BigShoulders-Bold.ttf");
        public static Font Heavy => Load(ref heavy, "BigShoulders-ExtraBold.ttf");
        public static Font Body => Load(ref body, "Inter-Regular.otf");

        // Sets the faces on `part` and everything inside it.
        public static void ApplyFonts(VisualElement root, VisualElement part)
        {
            if (Plain != null)
            {
                var plainFace = new StyleFontDefinition(FontDefinition.FromFont(Plain));
                root.style.unityFontDefinition = plainFace;
                // The editor's theme sets its own font on its controls, which
                // wins over the font they would take from the window. So each
                // text without a face of its own gets the face of the nearest
                // element around it that has one, else the plain face.
                part.Query<TextElement>().ForEach(e =>
                {
                    if (HasFace(e)) return;
                    Font around = FaceAround(e);
                    Set(e, around != null ? new StyleFontDefinition(FontDefinition.FromFont(around)) : plainFace);
                });
            }
            Apply(part, "vg-stencil", Stencil);
            Apply(part, "vg-stencil-bold", StencilBold);
            Apply(part, "vg-heavy", Heavy);
            Apply(part, "vg-body", Body);
        }

        static void Apply(VisualElement part, string className, Font font)
        {
            if (font == null) return;
            var face = new StyleFontDefinition(FontDefinition.FromFont(font));
            if (part.ClassListContains(className)) Set(part, face);
            part.Query<VisualElement>(className: className).ForEach(e => Set(e, face));
        }

        static Font FaceAround(VisualElement e)
        {
            for (VisualElement a = e.parent; a != null; a = a.parent)
            {
                if (a.ClassListContains("vg-stencil")) return Stencil;
                if (a.ClassListContains("vg-stencil-bold")) return StencilBold;
                if (a.ClassListContains("vg-heavy")) return Heavy;
                if (a.ClassListContains("vg-body")) return Body;
            }
            return null;
        }

        static bool HasFace(VisualElement e)
        {
            return e.ClassListContains("vg-stencil") || e.ClassListContains("vg-stencil-bold") ||
                   e.ClassListContains("vg-heavy") || e.ClassListContains("vg-body");
        }

        static void Set(VisualElement e, StyleFontDefinition face)
        {
            e.style.unityFontDefinition = face;
            e.style.unityFontStyleAndWeight = FontStyle.Normal;   // the weight is in the font itself
        }

        // A picture from the Art folder, or null.
        public static Texture2D Art(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + name + ".png");
        }

        // A label in one of the faces.
        public static Label Text(string text, string face, params string[] classes)
        {
            var label = new Label(text);
            if (!string.IsNullOrEmpty(face)) label.AddToClassList(face);
            foreach (string c in classes) label.AddToClassList(c);
            return label;
        }

        // Halftone dots over an element, like a printed poster. `tile` is one
        // of the halftone pictures; the element must not be a text.
        public static VisualElement Halftone(string tile, float size)
        {
            var dots = new VisualElement { pickingMode = PickingMode.Ignore };
            dots.AddToClassList("vg-halftone");
            Texture2D t = Art(tile);
            if (t != null)
            {
                dots.style.backgroundImage = new StyleBackground(t);
                dots.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(size, size));
                dots.style.backgroundRepeat = new StyleBackgroundRepeat(new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat));
            }
            return dots;
        }

        // A picture as an element of a fixed size.
        public static VisualElement Picture(string name, float width, float height, string className = null)
        {
            var image = new VisualElement { pickingMode = PickingMode.Ignore };
            image.style.width = width;
            image.style.height = height;
            image.style.flexShrink = 0;
            Texture2D t = Art(name);
            if (t != null) image.style.backgroundImage = new StyleBackground(t);
            if (className != null) image.AddToClassList(className);
            return image;
        }

        // The emblem of one of the tool's five categories.
        public static string Emblem(Playtester.Core.Category c)
        {
            switch (c)
            {
                case Playtester.Core.Category.Environment:   return "emblem-environment";
                case Playtester.Core.Category.MainCharacter: return "emblem-character";
                case Playtester.Core.Category.Threat:        return "emblem-threat";
                case Playtester.Core.Category.Supplement:    return "emblem-supplement";
                case Playtester.Core.Category.Goal:          return "emblem-goal";
            }
            return "emblem-environment";
        }
    }
}
