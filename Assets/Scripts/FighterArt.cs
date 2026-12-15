using System.Collections.Generic;
using UnityEngine;

/// <summary>Hand-drawn frames of one fighter.</summary>
public class FighterArtSet
{
    public Sprite idle;
    public Sprite[] attack = new Sprite[0];
}

/// <summary>
/// Loads a fighter's drawn frames from Resources:
///   {artFolder}/idle.png, {artFolder}/attack_0.png, attack_1.png, ...
/// To add a new animated fighter just drop PNGs with these names into a folder
/// under Assets/Resources and set artFolder in FighterRoster.
/// </summary>
public static class FighterArt
{
    static readonly Dictionary<FighterDefinition, FighterArtSet> cache = new Dictionary<FighterDefinition, FighterArtSet>();

    public static FighterArtSet Get(FighterDefinition d)
    {
        if (d == null) return null;
        if (cache.TryGetValue(d, out FighterArtSet set)) return set;

        set = new FighterArtSet();
        if (!string.IsNullOrEmpty(d.artFolder))
        {
            set.idle = Load(d, d.artFolder + "/idle");
            List<Sprite> frames = new List<Sprite>();
            for (int i = 0; i < 64; i++)
            {
                Sprite s = Load(d, d.artFolder + "/attack_" + i);
                if (s == null) break;
                frames.Add(s);
            }
            set.attack = frames.ToArray();
            if (set.idle == null && set.attack.Length > 0) set.idle = set.attack[0];
        }
        cache[d] = set;
        return set;
    }

    static Sprite Load(FighterDefinition d, string path)
    {
        Texture2D tex = Resources.Load<Texture2D>(path);
        if (tex == null) return null;
        tex.filterMode = FilterMode.Point; // crisp pixel art
        Sprite s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), d.artPivot, d.artPixelsPerUnit);
        s.name = tex.name;
        return s;
    }
}
