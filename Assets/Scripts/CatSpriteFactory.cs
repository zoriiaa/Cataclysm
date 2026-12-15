using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draws pixel-art cats in code, so the game needs no imported sprites.
/// The cat faces right; flip the SpriteRenderer to face left.
/// </summary>
public static class CatSpriteFactory
{
    const int S = 64;
    static readonly Dictionary<FighterDefinition, Sprite> cache = new Dictionary<FighterDefinition, Sprite>();

    static Color[] px;
    static bool[] filled;

    // "Enter Play Mode Options" can keep static data between runs: start clean every time
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        cache.Clear();
        roundedSprite = circleSprite = whiteSprite = frameSprite = pipSprite = null;
    }

    public static Sprite Get(FighterDefinition d)
    {
        if (d == null) return null;
        if (d.customSprite != null) return d.customSprite;
        FighterArtSet art = FighterArt.Get(d);
        if (art != null && art.idle != null) return art.idle;
        if (cache.TryGetValue(d, out Sprite s) && s != null) return s;
        s = Build(d);
        cache[d] = s;
        return s;
    }

    /// <summary>Small portrait for the UI: the drawn fighter cropped to the body, or the generated cat.</summary>
    public static Sprite Portrait(FighterDefinition d)
    {
        if (d == null) return null;
        FighterArtSet art = FighterArt.Get(d);
        if (art != null && art.portrait != null) return art.portrait;
        return Get(d);
    }

    static Sprite Build(FighterDefinition d)
    {
        if (d.customSprite != null) return d.customSprite;

        px = new Color[S * S];
        filled = new bool[S * S];

        if (d.isTank) DrawTank(d);
        else DrawCat(d);

        Color fur = d.isTank ? new Color(0.2f, 0.2f, 0.2f) : d.furColor;
        Color outline = fur.r + fur.g + fur.b > 0.8f ? fur * 0.3f : new Color(0.03f, 0.03f, 0.04f);
        outline.a = 1f;
        Color[] result = (Color[])px.Clone();
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                if (filled[y * S + x]) continue;
                if (IsFilled(x + 1, y) || IsFilled(x - 1, y) || IsFilled(x, y + 1) || IsFilled(x, y - 1))
                    result[y * S + x] = outline;
            }

        Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels(result);
        tex.Apply();
        tex.name = "Cat_" + d.fighterName;

        Sprite sprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);
        sprite.name = tex.name;
        return sprite;
    }

    static readonly Color Pink = new Color(1f, 0.62f, 0.7f);
    static readonly Color Dark = new Color(0.1f, 0.08f, 0.1f);

    static void DrawCat(FighterDefinition d)
    {
        Color fur = d.furColor;
        Color light = d.lightColor;
        bool dressed = d.outfit != CatOutfit.None;
        Color body = dressed ? d.outfitColor : fur;

        float cx = 29f, cy = 18f;
        float rx = Mathf.Min(26f, Mathf.Round(19f * d.bodyWidth));
        float ry = 12f;
        int hx = (int)cx + 11, hy = 38;

        // Tail
        float tailR = d.sphynx ? 2.4f : 3.2f;
        for (int i = 0; i < 40; i++)
        {
            float t = i / 39f;
            Ellipse(cx - rx + 4f - 7f * t + 3f * Mathf.Sin(t * 3.1f), cy + 2f + 24f * t, tailR, tailR, fur);
        }

        // Legs
        float[] legs = { cx - rx + 5f, cx - rx + 12f, cx + rx - 15f, cx + rx - 8f };
        foreach (float lxf in legs)
        {
            int lx = (int)lxf;
            Rect(lx, 1, lx + 4, (int)cy - 4, body);
            Rect(lx, 1, lx + 4, 2, dressed ? fur : light);
            if (d.outfit == CatOutfit.Tracksuit) Rect(lx + 4, 3, lx + 4, (int)cy - 4, d.stripeColor);
        }

        // Body
        Ellipse(cx, cy, rx, ry, body);
        if (d.outfit == CatOutfit.Tracksuit)
        {
            int[] stripes = { (int)cy + 3, (int)cy };
            foreach (int yy in stripes)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f - cx) / rx, dy = (yy + 0.5f - cy) / ry;
                    if (dx * dx + dy * dy <= 0.9f) Set(x, yy, d.stripeColor);
                }
            int zx = (int)(cx + rx - 6f);
            Rect(zx, (int)cy - 6, zx, (int)cy + 9, Color.Lerp(d.outfitColor, Color.black, 0.4f));
        }
        else if (d.outfit == CatOutfit.Suit)
        {
            Triangle(new Vector2(cx + rx - 12, cy + 11), new Vector2(cx + rx - 2, cy + 11), new Vector2(cx + rx - 6, cy - 4), new Color(0.95f, 0.95f, 0.95f));
            int tx = (int)(cx + rx - 7f);
            Rect(tx, (int)cy + 1, tx + 1, (int)cy + 9, new Color(0.75f, 0.12f, 0.15f));
            Rect(tx, (int)cy + 9, tx + 1, (int)cy + 10, new Color(0.6f, 0.08f, 0.1f));
        }
        else
        {
            if (d.pattern == CatPattern.Tabby) TabbyStripes(cx, cy, rx, ry, d.accentColor);
            Ellipse(cx + 5f, cy - 4f, rx * 0.55f, 6.5f, light);
        }

        DrawHead(hx, hy, fur, light, d.eyeColor, true, d.earScale, d.sphynx, d.angryBrows);

        if (d.pattern == CatPattern.Tabby)
        {
            Rect(hx - 3, hy + 7, hx - 3, hy + 10, d.accentColor);
            Rect(hx, hy + 7, hx, hy + 10, d.accentColor);
            Rect(hx + 3, hy + 7, hx + 3, hy + 10, d.accentColor);
        }

        if (d.hat == CatHat.Cap)
        {
            Ellipse(hx - 1, hy + 12, 12f, 4f, d.hatColor);
            Rect(hx - 12, hy + 9, hx + 11, hy + 11, d.hatColor);
            Rect(hx + 6, hy + 9, hx + 18, hy + 10, Color.Lerp(d.hatColor, Color.black, 0.35f));
            Set(hx - 1, hy + 16, Color.Lerp(d.hatColor, Color.black, 0.2f));
        }
        else if (d.hat == CatHat.FlatCap)
        {
            Ellipse(hx - 1, hy + 11, 14f, 4f, d.hatColor);
            Rect(hx + 4, hy + 8, hx + 16, hy + 9, Color.Lerp(d.hatColor, Color.black, 0.3f));
            for (int x = hx - 13; x < hx + 12; x += 3) Set(x, hy + 11, Color.Lerp(d.hatColor, Color.black, 0.2f));
        }
    }

    static void TabbyStripes(float cx, float cy, float rx, float ry, Color c)
    {
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                if (dx * dx + dy * dy <= 0.95f && y > cy - 3 && (x + y / 3) % 7 < 2) Set(x, y, c);
            }
    }

    static void DrawHead(int hx, int hy, Color fur, Color light, Color eye, bool ears, float earScale, bool sphynx, bool angry)
    {
        const float hr = 12f;
        if (ears)
        {
            float e = earScale;
            Color inner = sphynx ? new Color(0.95f, 0.55f, 0.6f) : Pink;
            Triangle(new Vector2(hx - 12, hy + 4), new Vector2(hx - 2, hy + 10), new Vector2(hx - 12 + e, hy + 4 + 17 * e), fur);
            Triangle(new Vector2(hx + 2, hy + 10), new Vector2(hx + 12, hy + 4), new Vector2(hx + 12 - e, hy + 4 + 17 * e), fur);
            Triangle(new Vector2(hx - 9.5f, hy + 7), new Vector2(hx - 4.5f, hy + 10), new Vector2(hx - 10, hy + 4 + 13 * e), inner);
            Triangle(new Vector2(hx + 4.5f, hy + 10), new Vector2(hx + 9.5f, hy + 7), new Vector2(hx + 10, hy + 4 + 13 * e), inner);
        }

        Ellipse(hx, hy, hr + 1f, hr, fur);

        if (sphynx)
        {
            Color wrinkle = Color.Lerp(fur, new Color(0.6f, 0.3f, 0.35f), 0.35f);
            Rect(hx - 4, hy + 6, hx + 3, hy + 6, wrinkle);
            Rect(hx - 3, hy + 8, hx + 2, hy + 8, wrinkle);
        }

        Ellipse(hx + 3f, hy - 4f, 6.5f, 4f, light);

        int[] eyes = { hx - 4, hx + 6 };
        foreach (int ex in eyes)
        {
            Ellipse(ex, hy + 2f, 2.6f, 3.2f, eye);
            Rect(ex + 1, hy, ex + 1, hy + 3, new Color(0.05f, 0.05f, 0.08f));
            Set(ex - 1, hy + 3, Color.white);
        }

        if (angry)
        {
            Color brow = new Color(0.25f, 0.05f, 0.08f);
            for (int i = 0; i < 4; i++)
            {
                Set(hx - 7 + i, hy + 7 - i / 2, brow);
                Set(hx + 3 + i, hy + 5 + i / 2, brow);
            }
        }

        Rect(hx + 2, hy - 2, hx + 4, hy - 2, Pink);
        Set(hx + 3, hy - 3, Pink);
        Set(hx + 3, hy - 4, Dark);
        Set(hx + 2, hy - 5, Dark);
        Set(hx + 4, hy - 5, Dark);

        Color whisker = fur.r + fur.g + fur.b < 1.5f ? new Color(0.9f, 0.9f, 0.9f) : new Color(0.25f, 0.25f, 0.25f);
        for (int i = 0; i < 4; i++)
        {
            Set(hx + 10 + i, hy - 3 + i / 2, whisker);
            Set(hx + 10 + i, hy - 5 - i / 2, whisker);
        }
    }

    static void DrawTank(FighterDefinition d)
    {
        Color hull = new Color(0.42f, 0.46f, 0.34f);
        Color hullDark = new Color(0.3f, 0.33f, 0.24f);
        Color tread = new Color(0.2f, 0.2f, 0.22f);

        // Cat commander in the hatch, wearing a tanker helmet
        int hx = 26, hy = 44;
        DrawHead(hx, hy, d.furColor, d.lightColor, d.eyeColor, false, 1f, false, false);
        Ellipse(hx - 1, hy + 10, 13f, 5f, hullDark);
        Rect(hx - 13, hy + 6, hx + 12, hy + 8, hullDark);
        Rect(hx - 13, hy + 6, hx + 13, hy + 6, new Color(0.22f, 0.24f, 0.18f));

        // Barrel
        Rect(36, 28, 63, 31, hullDark);
        Rect(58, 27, 63, 32, new Color(0.25f, 0.27f, 0.2f));

        // Turret
        Ellipse(30, 29, 13f, 6f, hull);
        Rect(17, 24, 43, 29, hull);

        // Hull
        Triangle(new Vector2(4, 12), new Vector2(10, 24), new Vector2(4, 24), hull);
        Rect(8, 12, 56, 24, hull);
        Triangle(new Vector2(56, 12), new Vector2(62, 12), new Vector2(56, 24), hull);
        Rect(8, 22, 56, 23, hullDark);

        // Tracks and wheels
        Ellipse(32, 7, 30f, 6.5f, tread);
        for (int wx = 9; wx < 58; wx += 8)
        {
            Ellipse(wx, 7, 3.4f, 3.4f, new Color(0.5f, 0.5f, 0.52f));
            Set(wx, 7, tread);
        }

        // Paw emblem
        Color paint = new Color(0.9f, 0.9f, 0.85f);
        Ellipse(30, 17, 2.2f, 2f, paint);
        Set(27, 20, paint); Set(30, 20, paint); Set(33, 20, paint);
    }

    static bool IsFilled(int x, int y)
    {
        return x >= 0 && x < S && y >= 0 && y < S && filled[y * S + x];
    }

    static void Set(int x, int y, Color c)
    {
        if (x < 0 || x >= S || y < 0 || y >= S) return;
        c.a = 1f;
        px[y * S + x] = c;
        filled[y * S + x] = true;
    }

    static void Rect(int x0, int y0, int x1, int y1, Color c)
    {
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                Set(x, y, c);
    }

    static void Ellipse(float cx, float cy, float rx, float ry, Color c)
    {
        int minX = Mathf.Max(0, Mathf.FloorToInt(cx - rx - 1)), maxX = Mathf.Min(S - 1, Mathf.CeilToInt(cx + rx + 1));
        int minY = Mathf.Max(0, Mathf.FloorToInt(cy - ry - 1)), maxY = Mathf.Min(S - 1, Mathf.CeilToInt(cy + ry + 1));
        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                if (dx * dx + dy * dy <= 1f) Set(x, y, c);
            }
    }

    static float Side(Vector2 p1, Vector2 p2, Vector2 p3)
    {
        return (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);
    }

    static void Triangle(Vector2 a, Vector2 b, Vector2 c, Color col)
    {
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float d1 = Side(p, a, b), d2 = Side(p, b, c), d3 = Side(p, c, a);
                bool neg = d1 < 0 || d2 < 0 || d3 < 0;
                bool pos = d1 > 0 || d2 > 0 || d3 > 0;
                if (!(neg && pos)) Set(x, y, col);
            }
    }

    // ---------- Simple shapes reused by the UI and the arena ----------

    static Sprite roundedSprite, circleSprite, whiteSprite;

    /// <summary>White rounded rectangle, 9-sliced (border 12px).</summary>
    public static Sprite Rounded
    {
        get
        {
            if (roundedSprite != null) return roundedSprite;
            const int size = 48; const float r = 12f;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Max(Mathf.Abs(x + 0.5f - size / 2f) - (size / 2f - r), 0f);
                    float qy = Mathf.Max(Mathf.Abs(y + 0.5f - size / 2f) - (size / 2f - r), 0f);
                    float dist = Mathf.Sqrt(qx * qx + qy * qy);
                    float a = Mathf.Clamp01(r - dist + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            roundedSprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            return roundedSprite;
        }
    }

    /// <summary>White anti-aliased circle (64px, 64 pixels per unit = 1 unit wide).</summary>
    public static Sprite Circle
    {
        get
        {
            if (circleSprite != null) return circleSprite;
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(size / 2f - d)));
                }
            tex.Apply();
            circleSprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return circleSprite;
        }
    }

    static Sprite frameSprite, pipSprite;

    /// <summary>Pixel-art round marker, 11 x 11 px: black outline, white middle (tint changes only the middle).</summary>
    public static Sprite PixelPip
    {
        get
        {
            if (pipSprite != null) return pipSprite;
            string[] rows =
            {
                "...#####...",
                "..#.....#..",
                ".#.......#.",
                "#.........#",
                "#.........#",
                "#.........#",
                "#.........#",
                "#.........#",
                ".#.......#.",
                "..#.....#..",
                "...#####...",
            };
            int n = rows.Length;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
            {
                string row = rows[n - 1 - y];
                int first = row.IndexOf('#'), last = row.LastIndexOf('#');
                for (int x = 0; x < n; x++)
                {
                    Color c = new Color(0f, 0f, 0f, 0f);
                    if (row[x] == '#') c = Color.black;
                    else if (x > first && x < last) c = Color.white;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            pipSprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return pipSprite;
        }
    }

    /// <summary>White box with a black 3px border, 9-sliced. Tint changes only the fill.</summary>
    public static Sprite Frame
    {
        get
        {
            if (frameSprite != null) return frameSprite;
            const int size = 24; const int b = 3;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool border = x < b || y < b || x >= size - b || y >= size - b;
                    tex.SetPixel(x, y, border ? Color.black : Color.white);
                }
            tex.Apply();
            frameSprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(b + 1, b + 1, b + 1, b + 1));
            return frameSprite;
        }
    }

    /// <summary>1x1 unit white square.</summary>
    public static Sprite White
    {
        get
        {
            if (whiteSprite != null) return whiteSprite;
            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color[] c = new Color[16];
            for (int i = 0; i < c.Length; i++) c[i] = Color.white;
            tex.SetPixels(c);
            tex.Apply();
            whiteSprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            return whiteSprite;
        }
    }
}
