using System.Collections.Generic;
using UnityEngine;

/// <summary>Hand-drawn frames of one fighter.</summary>
public class FighterArtSet
{
    public Sprite[] idleFrames = new Sprite[0];
    public Sprite[] walk = new Sprite[0];
    public Sprite[] attack = new Sprite[0];
    public Sprite ult; // full-screen ULT picture
    public Sprite portrait; // tight crop of the first idle frame for small portraits
    public Sprite idle => idleFrames.Length > 0 ? idleFrames[0] : null;
}

/// <summary>
/// Loads a fighter's drawn animation from Resources/{artFolder}:
///   idle.png, walk.png, attack.png — sprite sheets with the frames side by side,
///   each frame artFrameWidth pixels wide (extra pixels at the right edge are ignored).
/// Single frames attack_0.png, attack_1.png ... also work if there is no attack.png.
/// To animate another fighter: drop the sheets into a new folder under
/// Assets/Resources and set artFolder for that fighter in FighterRoster.
/// </summary>
public static class FighterArt
{
    static readonly Dictionary<FighterDefinition, FighterArtSet> cache = new Dictionary<FighterDefinition, FighterArtSet>();

    // "Enter Play Mode Options" can keep static data between runs: start clean every time
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { cache.Clear(); }

    public static FighterArtSet Get(FighterDefinition d)
    {
        if (d == null) return null;
        if (cache.TryGetValue(d, out FighterArtSet set)) return set;

        set = new FighterArtSet();
        if (!string.IsNullOrEmpty(d.artFolder))
        {
            set.idleFrames = LoadSheet(d, d.artFolder + "/idle");
            set.walk = LoadSheet(d, d.artFolder + "/walk");
            set.attack = LoadSheet(d, d.artFolder + "/attack");

            if (set.attack.Length == 0)
            {
                List<Sprite> frames = new List<Sprite>();
                for (int i = 0; i < 64; i++)
                {
                    Sprite[] one = LoadSheet(d, d.artFolder + "/attack_" + i);
                    if (one.Length == 0) break;
                    frames.Add(one[0]);
                }
                set.attack = frames.ToArray();
            }
            if (set.idleFrames.Length == 0 && set.attack.Length > 0) set.idleFrames = new[] { set.attack[0] };
        }
        if (set.idle != null && d.artPortraitRect.width > 0f && d.artPortraitRect.height > 0f)
        {
            Rect r = d.artPortraitRect;
            Rect f = set.idle.rect;
            set.portrait = Sprite.Create(set.idle.texture,
                new Rect(f.x + r.x, f.y + r.y, Mathf.Min(r.width, f.width - r.x), Mathf.Min(r.height, f.height - r.y)),
                new Vector2(0.5f, 0.5f), 100f);
        }
        if (set.portrait == null) set.portrait = set.idle;
        if (!string.IsNullOrEmpty(d.ultArt))
        {
            Texture2D tex = Resources.Load<Texture2D>(d.ultArt);
            if (tex != null)
            {
                tex.filterMode = FilterMode.Point;
                set.ult = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
        }
        cache[d] = set;
        return set;
    }

    static Sprite[] LoadSheet(FighterDefinition d, string path)
    {
        Texture2D tex = Resources.Load<Texture2D>(path);
        if (tex == null) return new Sprite[0];
        tex.filterMode = FilterMode.Point; // crisp pixel art

        int fw = d.artFrameWidth > 0 ? d.artFrameWidth : tex.width;
        int count = Mathf.Max(1, tex.width / fw);
        if (count == 1) fw = Mathf.Min(fw, tex.width);

        Sprite[] frames = new Sprite[count];
        for (int i = 0; i < count; i++)
        {
            frames[i] = Sprite.Create(tex, new Rect(i * fw, 0, fw, tex.height), d.artPivot, d.artPixelsPerUnit);
            frames[i].name = tex.name + "_" + i;
        }
        return frames;
    }
}
