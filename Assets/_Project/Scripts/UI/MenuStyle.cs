using UnityEngine;

namespace MyShooter.UI
{
    /// <summary>
    /// Shared visual language for the front-end (main menu + loading screen): a dark, high-contrast
    /// palette with a single warm accent, plus code-generated sprites (vertical gradient, soft vignette)
    /// so the front-end looks like a modern shooter without shipping any image assets. Pure static helper
    /// — not a component.
    /// </summary>
    public static class MenuStyle
    {
        public static readonly Color BgTop = new(0.05f, 0.06f, 0.09f, 1f);
        public static readonly Color BgBottom = new(0.015f, 0.018f, 0.03f, 1f);
        public static readonly Color Accent = new(1f, 0.45f, 0.12f, 1f);
        public static readonly Color AccentDim = new(0.7f, 0.3f, 0.08f, 1f);
        public static readonly Color Panel = new(0.10f, 0.11f, 0.14f, 0.88f);
        public static readonly Color ButtonIdle = new(0.16f, 0.17f, 0.21f, 0.96f);
        public static readonly Color Text = new(0.93f, 0.94f, 0.96f, 1f);
        public static readonly Color Muted = new(0.55f, 0.58f, 0.64f, 1f);

        private static Sprite _gradient;
        private static Sprite _hGradient;
        private static Sprite _vignette;

        /// <summary>A reusable horizontal gradient sprite (left→right). Cached after first build. Used to
        /// darken the menu side of the screen so text stays readable over the 3D character.</summary>
        public static Sprite HorizontalGradient(Color left, Color right)
        {
            if (_hGradient != null)
                return _hGradient;
            const int w = 256;
            var tex = new Texture2D(w, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, 0, Color.Lerp(left, right, x / (float)(w - 1)));
            tex.Apply();
            _hGradient = Sprite.Create(tex, new Rect(0, 0, w, 1), new Vector2(0.5f, 0.5f), 100f);
            return _hGradient;
        }

        /// <summary>A reusable vertical gradient sprite (top→bottom). Cached after first build.</summary>
        public static Sprite VerticalGradient(Color top, Color bottom)
        {
            if (_gradient != null)
                return _gradient;
            const int h = 256;
            var tex = new Texture2D(1, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                tex.SetPixel(0, y, Color.Lerp(bottom, top, y / (float)(h - 1)));
            tex.Apply();
            _gradient = Sprite.Create(tex, new Rect(0, 0, 1, h), new Vector2(0.5f, 0.5f), 100f);
            return _gradient;
        }

        /// <summary>A soft radial vignette (transparent centre → dark edges) for framing the screen.</summary>
        public static Sprite Vignette()
        {
            if (_vignette != null)
                return _vignette;
            const int s = 256;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Vector2 c = new(s * 0.5f, s * 0.5f);
            float maxD = c.magnitude;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), c) / maxD;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 0.55f) / 0.45f)) * 0.85f;
                tex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
            }
            tex.Apply();
            _vignette = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            return _vignette;
        }
    }
}
