using UnityEngine;

public enum CatPattern { Plain, Tabby }
public enum CatOutfit { None, Tracksuit, Suit }
public enum CatHat { None, Cap, FlatCap }

[System.Serializable]
public class FighterDefinition
{
    public string fighterName;
    public string title;
    [TextArea] public string description;

    [Header("Look (used by CatSpriteFactory)")]
    public Color furColor = Color.gray;
    public Color lightColor = Color.white;
    public Color accentColor = Color.black;
    public Color eyeColor = Color.green;
    public CatPattern pattern;
    public CatOutfit outfit;
    public Color outfitColor = Color.black;
    public Color stripeColor = Color.white;
    public CatHat hat;
    public Color hatColor = Color.gray;
    public bool sphynx;
    public bool angryBrows;
    public float earScale = 1f;
    public float bodyWidth = 1f;
    public bool isTank;

    [Tooltip("Optional hand-drawn art. If set, it is used instead of the generated pixel cat.")]
    public Sprite customSprite;

    [Header("Hand-drawn animation (from a Resources folder)")]
    [Tooltip("Resources path with the sprite sheets idle.png, walk.png, attack.png (frames side by side), e.g. Cataclysm/Fighters/Abibas")]
    public string artFolder;
    [Tooltip("Width of one frame in the sprite sheets, in pixels")]
    public int artFrameWidth = 165;
    [Tooltip("Part of the first idle frame used as the small portrait (x, y from the bottom-left, width, height in pixels)")]
    public Rect artPortraitRect;
    public float idleFrameTime = 0.45f;
    public float walkFrameTime = 0.13f;
    [Tooltip("How many pixels of the drawing make one unit of the fighter's collider (the collider is 1 x 1)")]
    public float artPixelsPerUnit = 83f;
    [Tooltip("Pivot of every frame (0.5, ~0) = between the feet")]
    public Vector2 artPivot = new Vector2(0.5f, 0.03125f);
    public float attackFrameTime = 0.07f;
    [Tooltip("Frame index where the hit lands")]
    public int attackHitFrame = 3;

    [Header("ULT")]
    [Tooltip("Resources path of the full-screen ULT picture shown when the ULT starts (empty = no cut-in)")]
    public string ultArt;
    [Tooltip("The ULT reaches the opponent anywhere on the screen")]
    public bool ultHitsAnywhere;

    [Header("Stats")]
    public int maxHealth = 100;
    public float moveSpeed = 5f;
    public float jumpPower = 7.5f;
    public int damage = 10;
    public float attackRange = 1.4f;
    public float attackCooldown = 0.45f;

    public string[] winQuotes;

    // Normalised values (0..1) for the stat bars
    public float HealthStat => Mathf.Clamp01(maxHealth / 150f);
    public float PowerStat => Mathf.Clamp01(damage / 15f);
    public float SpeedStat => Mathf.Clamp01(moveSpeed / 7f);
    public float JumpStat => Mathf.Clamp01(jumpPower / 10f);

    public string RandomQuote()
    {
        if (winQuotes == null || winQuotes.Length == 0) return "";
        return winQuotes[Random.Range(0, winQuotes.Length)];
    }
}

/// <summary>The fighters from the concept art.</summary>
public static class FighterRoster
{
    public static readonly FighterDefinition[] All =
    {
        new FighterDefinition
        {
            fighterName = "Тарас",
            title = "Пацан у спортивках",
            description = "Виріс на районі, тренувався на турніку біля під'їзду. Швидкий і збалансований — хороший вибір для першого бою.",
            furColor = new Color(0.6f, 0.6f, 0.62f), lightColor = new Color(0.82f, 0.82f, 0.84f),
            accentColor = new Color(0.38f, 0.38f, 0.42f), eyeColor = new Color(0.45f, 0.8f, 0.35f),
            pattern = CatPattern.Tabby,
            outfit = CatOutfit.Tracksuit, outfitColor = new Color(0.13f, 0.13f, 0.15f), stripeColor = Color.white,
            hat = CatHat.Cap, hatColor = new Color(0.88f, 0.88f, 0.9f),
            maxHealth = 100, moveSpeed = 5.4f, jumpPower = 8f,
            damage = 10, attackRange = 1.4f, attackCooldown = 0.42f,
            winQuotes = new[] { "Семки є? А якщо знайду?", "Спортивки ніколи не підводять." }
        },
        new FighterDefinition
        {
            fighterName = "Танкіст",
            title = "Важка артилерія",
            description = "Повільний, зате броньований. Б'є далеко і боляче, а стрибає так собі — танки взагалі не дуже стрибають.",
            furColor = new Color(0.62f, 0.5f, 0.4f), lightColor = new Color(0.85f, 0.75f, 0.65f),
            eyeColor = new Color(0.95f, 0.75f, 0.2f),
            isTank = true,
            maxHealth = 150, moveSpeed = 3.4f, jumpPower = 6f,
            damage = 15, attackRange = 1.7f, attackCooldown = 0.7f,
            winQuotes = new[] { "Броня міцна, а лапи швидкі.", "Бах. І все." }
        },
        new FighterDefinition
        {
            fighterName = "Щелбан",
            title = "Джентльмен у кашкеті",
            description = "Тримає район за наказом кашкета. Сильний удар, стриманий характер і завжди охайна краватка.",
            furColor = new Color(0.95f, 0.95f, 0.96f), lightColor = Color.white,
            eyeColor = new Color(0.55f, 0.65f, 0.85f),
            outfit = CatOutfit.Suit, outfitColor = new Color(0.14f, 0.14f, 0.16f),
            hat = CatHat.FlatCap, hatColor = new Color(0.32f, 0.3f, 0.3f),
            maxHealth = 105, moveSpeed = 4.8f, jumpPower = 7.2f,
            damage = 12, attackRange = 1.45f, attackCooldown = 0.5f,
            winQuotes = new[] { "За наказом кашкета.", "Щелбан — і ти в ауті." }
        },
        new FighterDefinition
        {
            fighterName = "Абібас",
            title = "Лисий, але злий",
            description = "Сфінкс у спортивці з трьома смужками і в улюблених труселях із сердечками. Найшвидший і найстрибучіший, але без шерсті — тримає удар гірше за всіх.",
            furColor = new Color(0.96f, 0.78f, 0.74f), lightColor = new Color(1f, 0.88f, 0.85f),
            eyeColor = new Color(0.85f, 0.12f, 0.15f),
            outfit = CatOutfit.Tracksuit, outfitColor = new Color(0.22f, 0.25f, 0.62f), stripeColor = Color.white,
            sphynx = true, angryBrows = true, earScale = 1.35f, bodyWidth = 0.95f,
            artFolder = "Cataclysm/Fighters/Abibas", artFrameWidth = 165, artPixelsPerUnit = 83f,
            artPivot = new Vector2(0.53f, 0.241f), idleFrameTime = 0.45f, walkFrameTime = 0.13f,
            artPortraitRect = new Rect(32, 36, 100, 102),
            attackFrameTime = 0.07f, attackHitFrame = 3,
            ultArt = "Cataclysm/Fighters/Abibas/ultimate", ultHitsAnywhere = true,
            maxHealth = 85, moveSpeed = 6.6f, jumpPower = 9f,
            damage = 10, attackRange = 1.35f, attackCooldown = 0.45f,
            winQuotes = new[] { "Три смужки — три удари.", "Не дивись на мої вуха." }
        },
    };
}
