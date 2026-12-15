using UnityEngine;

/// <summary>
/// Paints the arena from the concept art in code: grey brick wall with posters,
/// a dark passage with a chain-link net on the right, and a plank floor.
/// Uses the scene's sprite material so it is lit like the rest of the scene.
/// </summary>
public static class ArenaDecorator
{
    const float PPU = 16f;

    public static void Build(Material mat)
    {
        if (BuildFromArt(mat)) return;

        GameObject root = new GameObject("ArenaBackground");
        Transform t = root.transform;

        const float wallRight = 3.4f;
        const float floorTop = -3.24f;

        // Brick wall (x from -10.5 to wallRight, y from floorTop to 5.5)
        float wallW = wallRight + 10.5f, wallH = 5.5f - floorTop;
        Sprite bricks = BuildBricks(Mathf.CeilToInt(wallW * PPU), Mathf.CeilToInt(wallH * PPU));
        MakeSprite(t, "BrickWall", bricks, mat, new Vector3(-10.5f + wallW / 2f, floorTop + wallH / 2f, 5f), Vector3.one, Color.white, -100);

        // Dark passage with a net
        float netW = 10.5f - wallRight;
        Sprite net = BuildNet(Mathf.CeilToInt(netW * PPU), Mathf.CeilToInt(wallH * PPU));
        MakeSprite(t, "NetPassage", net, mat, new Vector3(wallRight + netW / 2f, floorTop + wallH / 2f, 5f), Vector3.one, Color.white, -100);
        MakeSprite(t, "WallEdge", CatSpriteFactory.White, mat, new Vector3(wallRight, floorTop + wallH / 2f, 5f), new Vector3(0.18f, wallH, 1f), new Color(0.18f, 0.18f, 0.18f), -95);

        // Posters on the wall
        MakeSprite(t, "Poster1", BuildPoster(false, 1), mat, new Vector3(-6.6f, 1.9f, 5f), new Vector3(1f, 1f, 1f), Color.white, -90)
            .transform.rotation = Quaternion.Euler(0, 0, 4f);
        MakeSprite(t, "Poster2", BuildPoster(true, 2), mat, new Vector3(-4.1f, 1.6f, 5f), new Vector3(0.95f, 0.95f, 1f), Color.white, -89)
            .transform.rotation = Quaternion.Euler(0, 0, -7f);
        MakeSprite(t, "Poster3", BuildPoster(false, 3), mat, new Vector3(-8.2f, -0.3f, 5f), new Vector3(0.7f, 0.7f, 1f), Color.white, -91)
            .transform.rotation = Quaternion.Euler(0, 0, -3f);

        // Shadow where the wall meets the floor
        MakeSprite(t, "WallShadow", CatSpriteFactory.White, mat, new Vector3(0f, floorTop + 0.25f, 5f), new Vector3(22f, 0.5f, 1f), new Color(0f, 0f, 0f, 0.35f), -80);

        // Plank floor on top of the ground collider
        GameObject ground = GameObject.Find("Ground");
        if (ground != null)
        {
            Bounds b = GetBounds(ground);
            Recolor(ground, new Color(0.16f, 0.16f, 0.16f));
            Sprite planks = BuildPlanks(Mathf.CeilToInt(b.size.x * PPU), Mathf.CeilToInt(b.size.y * PPU));
            MakeSprite(t, "Planks", planks, mat, b.center, Vector3.one, Color.white, 1);
            MakeSprite(t, "FloorEdge", CatSpriteFactory.White, mat, new Vector3(b.center.x, b.max.y - 0.04f, 0f), new Vector3(b.size.x, 0.08f, 1f), new Color(0.08f, 0.08f, 0.08f), 2);
        }

        Recolor(GameObject.Find("SideWallL"), new Color(0.1f, 0.1f, 0.1f));
        Recolor(GameObject.Find("SideWallR"), new Color(0.05f, 0.05f, 0.05f));
    }

    /// <summary>
    /// Uses the drawn arena Assets/Resources/Cataclysm/Arena/fightbg.png (16:9) as the whole background.
    /// The ground and walls stay as invisible colliders.
    /// </summary>
    static bool BuildFromArt(Material mat)
    {
        Texture2D tex = Resources.Load<Texture2D>("Cataclysm/Arena/fightbg");
        if (tex == null) return false;
        tex.filterMode = FilterMode.Point;

        Camera cam = Camera.main;
        float viewHeight = cam != null && cam.orthographic ? cam.orthographicSize * 2f : 10f;
        float viewWidth = viewHeight * (cam != null ? cam.aspect : 16f / 9f);
        Vector3 center = cam != null ? new Vector3(cam.transform.position.x, cam.transform.position.y, 5f) : new Vector3(0f, 0f, 5f);

        // the picture fills the camera view; a bit bigger if the screen is wider than 16:9
        float ppu = tex.height / viewHeight;
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu);
        float cover = Mathf.Max(1f, viewWidth / (tex.width / ppu));

        GameObject root = new GameObject("ArenaBackground");
        MakeSprite(root.transform, "FightBackground", sprite, mat, center, Vector3.one * cover, Color.white, -100);

        foreach (string n in new[] { "Ground", "SideWallL", "SideWallR", "SideWallUP" })
        {
            GameObject go = GameObject.Find(n);
            if (go == null) continue;
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr != null) sr.enabled = false;
        }
        return true;
    }

    // ---------------------------------------------------------------- textures

    static Sprite BuildBricks(int w, int h)
    {
        Color[] px = new Color[w * h];
        System.Random rng = new System.Random(5);
        const int bw = 16, bh = 8;
        Color mortar = new Color(0.27f, 0.27f, 0.27f);
        for (int row = 0; row * bh < h; row++)
        {
            int offset = (row % 2) * (bw / 2);
            for (int col = -1; col * bw < w + bw; col++)
            {
                float g = 0.42f + (float)rng.NextDouble() * 0.1f;
                Color brick = new Color(g, g, g);
                int x0 = col * bw + offset;
                for (int y = row * bh; y < row * bh + bh && y < h; y++)
                    for (int x = x0; x < x0 + bw; x++)
                    {
                        if (x < 0 || x >= w) continue;
                        bool isMortar = y == row * bh || x == x0;
                        Color c = isMortar ? mortar : brick;
                        // sketchy texture and darker towards the floor
                        float noise = (float)rng.NextDouble() * 0.03f;
                        float shade = Mathf.Lerp(0.75f, 1f, (float)y / h);
                        px[y * w + x] = new Color((c.r + noise) * shade, (c.g + noise) * shade, (c.b + noise) * shade, 1f);
                    }
            }
        }
        return ToSprite(px, w, h, new Vector2(0.5f, 0.5f));
    }

    static Sprite BuildNet(int w, int h)
    {
        Color[] px = new Color[w * h];
        Color bg = new Color(0.05f, 0.05f, 0.05f);
        Color line = new Color(0.62f, 0.62f, 0.62f);
        for (int i = 0; i < px.Length; i++) px[i] = bg;
        const int spacing = 14;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int wobble = (int)(Mathf.Sin(y * 0.15f) * 1.5f);
                bool a = ((x + y + wobble) % spacing) == 0;
                bool b = ((x - y + 1000 * spacing - wobble) % spacing) == 0;
                if (a || b)
                {
                    float fade = Mathf.Lerp(0.55f, 1f, (float)y / h);
                    px[y * w + x] = Color.Lerp(bg, line, fade);
                }
            }
        return ToSprite(px, w, h, new Vector2(0.5f, 0.5f));
    }

    static Sprite BuildPoster(bool catDoodle, int seed)
    {
        const int w = 34, h = 42;
        Color[] px = new Color[w * h];
        Color paper = new Color(0.72f, 0.72f, 0.72f);
        Color ink = new Color(0.32f, 0.32f, 0.32f);
        System.Random rng = new System.Random(seed);
        for (int i = 0; i < px.Length; i++)
        {
            float n = (float)rng.NextDouble() * 0.04f;
            px[i] = new Color(paper.r + n, paper.g + n, paper.b + n, 1f);
        }
        // border
        for (int x = 0; x < w; x++) { px[x] = ink * 1.4f; px[(h - 1) * w + x] = ink * 1.4f; }
        for (int y = 0; y < h; y++) { px[y * w] = ink * 1.4f; px[y * w + w - 1] = ink * 1.4f; }

        if (catDoodle)
        {
            // simple cat head outline and an arrow
            for (int a = 0; a < 360; a += 4)
            {
                float r = a * Mathf.Deg2Rad;
                int x = 15 + Mathf.RoundToInt(Mathf.Cos(r) * 8f), y = 24 + Mathf.RoundToInt(Mathf.Sin(r) * 7f);
                Put(px, w, h, x, y, ink);
            }
            for (int i = 0; i < 6; i++) { Put(px, w, h, 8 + i / 2, 29 + i, ink); Put(px, w, h, 22 - i / 2, 29 + i, ink); }
            Put(px, w, h, 12, 25, ink); Put(px, w, h, 18, 25, ink);
            for (int x = 26; x < 31; x++) Put(px, w, h, x, 24, ink);
            Put(px, w, h, 29, 25, ink); Put(px, w, h, 29, 23, ink);
        }
        else
        {
            // a frame with "text" scribbles
            for (int x = 6; x < 28; x++) { Put(px, w, h, x, 34, ink); Put(px, w, h, x, 20, ink); }
            for (int y = 20; y < 35; y++) { Put(px, w, h, 6, y, ink); Put(px, w, h, 27, y, ink); }
            for (int row = 0; row < 3; row++)
                for (int x = 6; x < 6 + rng.Next(10, 20); x++)
                    if (x % 3 != 0) Put(px, w, h, x, 14 - row * 4, ink);
        }
        return ToSprite(px, w, h, new Vector2(0.5f, 0.5f));
    }

    static Sprite BuildPlanks(int w, int h)
    {
        Color[] px = new Color[w * h];
        Color dark = new Color(0.17f, 0.17f, 0.17f);
        Color light = new Color(0.32f, 0.32f, 0.32f);
        for (int i = 0; i < px.Length; i++) px[i] = dark;
        // perspective plank lines: narrow at the top (wall side), wide at the bottom (camera side)
        int lines = 16;
        for (int i = 0; i <= lines; i++)
        {
            float topX = w / 2f + (i - lines / 2f) * (w / (float)lines) * 0.8f;
            float bottomX = w / 2f + (i - lines / 2f) * (w / (float)lines) * 1.35f;
            for (int y = 0; y < h; y++)
            {
                float t = (float)y / (h - 1);
                int x = Mathf.RoundToInt(Mathf.Lerp(bottomX, topX, t));
                Put(px, w, h, x, y, light);
            }
        }
        // a lighter band near the top edge
        for (int y = h - 4; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = Color.Lerp(px[y * w + x], light, 0.35f);
        return ToSprite(px, w, h, new Vector2(0.5f, 0.5f));
    }

    // ---------------------------------------------------------------- helpers

    static void Put(Color[] px, int w, int h, int x, int y, Color c)
    {
        if (x < 0 || y < 0 || x >= w || y >= h) return;
        c.a = 1f;
        px[y * w + x] = c;
    }

    static Sprite ToSprite(Color[] px, int w, int h, Vector2 pivot)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), pivot, PPU);
    }

    static Bounds GetBounds(GameObject go)
    {
        Collider2D c = go.GetComponent<Collider2D>();
        if (c != null) return c.bounds;
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) return r.bounds;
        return new Bounds(go.transform.position, go.transform.lossyScale);
    }

    static void Recolor(GameObject go, Color c)
    {
        if (go == null) return;
        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
        if (sr != null) sr.color = c;
    }

    static SpriteRenderer MakeSprite(Transform parent, string name, Sprite sprite, Material mat, Vector3 pos, Vector3 scale, Color color, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (mat != null) sr.sharedMaterial = mat;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }
}
