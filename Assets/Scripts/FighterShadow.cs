using UnityEngine;

/// <summary>
/// Coloured shadow on the floor under a fighter, so you can tell P1 (blue) from P2 (red).
/// It stays on the ground while the fighter jumps and gets smaller and fainter the higher they are.
/// </summary>
public class FighterShadow : MonoBehaviour
{
    public Transform owner;
    public Color color = Color.blue;
    public LayerMask groundLayer;
    public float width = 1.7f;

    SpriteRenderer sr;
    static Sprite blobSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { blobSprite = null; }

    public static FighterShadow Create(Transform owner, Color color, LayerMask groundLayer, Material mat, int sortingLayerId, int order)
    {
        GameObject go = new GameObject(owner.name + "_Shadow");
        FighterShadow s = go.AddComponent<FighterShadow>();
        s.owner = owner;
        s.color = color;
        s.groundLayer = groundLayer;
        s.sr = go.AddComponent<SpriteRenderer>();
        s.sr.sprite = Blob;
        if (mat != null) s.sr.sharedMaterial = mat;
        s.sr.sortingLayerID = sortingLayerId;
        s.sr.sortingOrder = order;
        s.LateUpdate();
        return s;
    }

    void LateUpdate()
    {
        if (owner == null || sr == null) return;

        // feet = bottom of the 1 x 1 collider
        float feetY = owner.position.y - 0.5f * Mathf.Abs(owner.lossyScale.y);
        float groundY = feetY;
        if (groundLayer.value != 0)
        {
            RaycastHit2D hit = Physics2D.Raycast(owner.position, Vector2.down, 30f, groundLayer);
            if (hit.collider != null) groundY = hit.point.y;
        }

        float height = Mathf.Max(0f, feetY - groundY);
        float k = Mathf.Clamp01(1f - height / 4f); // 1 on the ground, smaller in the air

        transform.position = new Vector3(owner.position.x, groundY + 0.05f, 0f);
        // shrink in whole-pixel steps so the pixel art stays crisp while jumping
        float w = width * (0.55f + 0.45f * k);
        w = Mathf.Round(w * 12f) / 12f;
        transform.localScale = new Vector3(w, w, 1f);
        Color c = color;
        c.a = color.a * (0.35f + 0.65f * k);
        sr.color = c;
        sr.enabled = owner.gameObject.activeInHierarchy;
    }

    /// <summary>
    /// Pixel-art oval, 48 x 12 px with hard edges: a solid 1-px rim and a see-through middle,
    /// so it matches the pixel art instead of a smooth round blob.
    /// </summary>
    static Sprite Blob
    {
        get
        {
            if (blobSprite != null) return blobSprite;
            const int w = 48, h = 12;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            bool Inside(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return false;
                float dx = (x + 0.5f - w / 2f) / (w / 2f), dy = (y + 0.5f - h / 2f) / (h / 2f);
                return dx * dx + dy * dy <= 1f;
            }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float a = 0f;
                    if (Inside(x, y))
                    {
                        bool rim = !Inside(x + 1, y) || !Inside(x - 1, y) || !Inside(x, y + 1) || !Inside(x, y - 1);
                        a = rim ? 1f : 0.45f;
                    }
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            // 48 px = 1 unit, scaled to the shadow width in LateUpdate
            blobSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
            return blobSprite;
        }
    }
}
