using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// The pixel font for all game text: "Press Start 2P" (SIL Open Font License,
/// Assets/Resources/Cataclysm/Fonts). Has Latin, Ukrainian Cyrillic and arrows.
/// The TextMesh Pro font asset is made at runtime, so nothing has to be generated in the editor.
/// </summary>
public static class GameFont
{
    /// <summary>Press Start 2P letters are wide and tall, so sizes written for a normal font are scaled down.</summary>
    public const float SizeScale = 0.62f;

    static TMP_FontAsset asset;
    static bool tried;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { asset = null; tried = false; }

    public static TMP_FontAsset Get()
    {
        if (tried) return asset;
        tried = true;

        Font font = Resources.Load<Font>("Cataclysm/Fonts/PressStart2P");
        if (font != null)
        {
            // 48 pt is plenty for a pixel font and much cheaper to build than the default 90 pt
            asset = TMP_FontAsset.CreateFontAsset(font, 48, 6, GlyphRenderMode.SDFAA, 1024, 1024);
            if (asset != null)
            {
                // prepare every letter the game uses now, instead of during the fight
                asset.TryAddCharacters(Preload, out string _);
                asset.name = "PressStart2P (runtime)";
                // any symbol the pixel font lacks is taken from the default font
                if (TMP_Settings.defaultFontAsset != null)
                    asset.fallbackFontAssetTable = new List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };
            }
        }
        if (asset == null) asset = TMP_Settings.defaultFontAsset;
        return asset;
    }

    const string Preload =
        "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789" +
        "абвгґдеєжзиіїйклмнопрстуфхцчшщьюяАБВГҐДЕЄЖЗИІЇЙКЛМНОПРСТУФХЦЧШЩЬЮЯ" +
        " .,:;!?'\"-+/()[]«»—–•←→↑↓…%&*#";

    public static bool IsPixel => Get() != null && Get() != TMP_Settings.defaultFontAsset;
}
