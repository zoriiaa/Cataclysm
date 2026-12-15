using UnityEngine;

/// <summary>
/// Animation of a fighter: plays hand-drawn frames when the fighter has them
/// (idle + attack), and adds procedural motion on top: idle bob, walk sway,
/// jump stretch, hit shake, block crouch, victory hops and the knock-out fall.
/// Lives on a child object, so it never moves the physics body or collider.
/// </summary>
public class FighterVisual : MonoBehaviour
{
    public SpriteRenderer spriteRenderer;
    public PlayerMovement movement;
    public Rigidbody2D body;

    enum Mode { Normal, Victory, Defeat }
    Mode mode = Mode.Normal;

    float attackTimer, attackDuration;
    float specialTimer, specialDuration = 0.45f;
    float hitTimer;
    bool hitWasBlocked;
    bool blocking;
    float modeTime;
    float lastFlipTime;
    bool danceFacingRight = true;
    bool facingRight = true;

    // hand-drawn frames
    Sprite idleSprite;
    Sprite[] attackFrames;
    Sprite[] idleFrames;
    Sprite[] walkFrames;
    float frameTime = 0.07f;
    float idleFrameTime = 0.45f;
    float walkFrameTime = 0.13f;
    bool hasArt;
    Vector3 baseOffset;

    public bool IsBusyAttacking => attackTimer > 0f || specialTimer > 0f;
    public bool HasAttackFrames => attackFrames != null && attackFrames.Length > 0;
    float AttackAnimDuration => HasAttackFrames ? attackFrames.Length * frameTime : 0f;

    public void Init(SpriteRenderer sr, PlayerMovement mv, Rigidbody2D rb)
    {
        spriteRenderer = sr;
        movement = mv;
        body = rb;
    }

    public void SetSprite(Sprite s)
    {
        idleSprite = s;
        if (spriteRenderer != null) spriteRenderer.sprite = s;
    }

    /// <summary>Uses the fighter's drawn frames if it has them, otherwise the generated pixel cat.</summary>
    public void SetFighter(FighterDefinition d)
    {
        FighterArtSet art = FighterArt.Get(d);
        hasArt = art != null && art.idle != null;
        attackFrames = hasArt ? art.attack : null;
        idleFrames = hasArt ? art.idleFrames : null;
        walkFrames = hasArt ? art.walk : null;
        frameTime = d != null ? Mathf.Max(0.02f, d.attackFrameTime) : 0.07f;
        idleFrameTime = d != null ? Mathf.Max(0.05f, d.idleFrameTime) : 0.45f;
        walkFrameTime = d != null ? Mathf.Max(0.03f, d.walkFrameTime) : 0.13f;
        // drawn frames have their pivot between the feet, so put the feet on the bottom of the collider
        baseOffset = hasArt ? new Vector3(0f, -0.5f, 0f) : Vector3.zero;
        SetSprite(CatSpriteFactory.Get(d));
    }

    public void PlayAttack(float duration)
    {
        attackDuration = Mathf.Max(0.05f, duration, AttackAnimDuration);
        attackTimer = attackDuration;
    }

    public void PlaySpecial()
    {
        specialDuration = Mathf.Max(0.45f, AttackAnimDuration);
        specialTimer = specialDuration;
    }

    public void PlayHit(bool blocked)
    {
        hitTimer = 0.25f;
        hitWasBlocked = blocked;
    }

    public void SetBlocking(bool value) { blocking = value; }

    public void PlayVictory()
    {
        mode = Mode.Victory;
        modeTime = 0f;
        lastFlipTime = 0f;
        danceFacingRight = facingRight;
    }

    public void PlayDefeat()
    {
        mode = Mode.Defeat;
        modeTime = 0f;
    }

    public void ResetPose()
    {
        mode = Mode.Normal;
        attackTimer = specialTimer = hitTimer = 0f;
        blocking = false;
        transform.localPosition = baseOffset;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;
        if (spriteRenderer != null)
        {
            spriteRenderer.color = Color.white;
            if (idleSprite != null) spriteRenderer.sprite = idleSprite;
        }
    }

    void Update()
    {
        if (spriteRenderer == null) return;
        float dt = Time.deltaTime;
        float t = Time.time;
        modeTime += Time.unscaledDeltaTime;

        if (movement != null) facingRight = movement.FacingRight;

        Vector3 pos = Vector3.zero;
        float rot = 0f;
        Vector3 scale = Vector3.one;
        Color tint = Color.white;
        bool flipX = !facingRight;
        Sprite frame = Loop(idleFrames, idleFrameTime, t) ?? idleSprite;

        if (mode == Mode.Victory)
        {
            // Happy hopping (and a spin for the generated cats), turning around while dancing
            float ut = modeTime;
            pos.y = Mathf.Abs(Mathf.Sin(ut * 6f)) * 0.35f;
            float squash = 1f - Mathf.Abs(Mathf.Cos(ut * 6f)) * 0.12f;
            scale = new Vector3(2f - squash, squash, 1f);
            if (ut < 0.7f && !hasArt) rot = Mathf.Lerp(0f, 360f, ut / 0.7f);
            else rot = Mathf.Sin(ut * 6f) * 8f;
            if (ut - lastFlipTime > 0.55f && ut > 0.7f)
            {
                lastFlipTime = ut;
                danceFacingRight = !danceFacingRight;
            }
            flipX = !danceFacingRight;
        }
        else if (mode == Mode.Defeat)
        {
            float p = Mathf.Clamp01(modeTime / 0.4f);
            float side = facingRight ? 1f : -1f;
            rot = Mathf.Lerp(0f, 90f * side, EaseOutBack(p));
            pos.y = Mathf.Lerp(0f, hasArt ? 0f : -0.25f, p);
            tint = Color.Lerp(Color.white, new Color(0.55f, 0.55f, 0.6f), p);
        }
        else
        {
            bool grounded = movement == null || movement.IsGrounded();
            float vx = body != null ? body.linearVelocity.x : 0f;

            bool hasWalk = walkFrames != null && walkFrames.Length > 0;
            bool hasIdle = idleFrames != null && idleFrames.Length > 1;
            if (!grounded)
            {
                float vy = body != null ? body.linearVelocity.y : 0f;
                float stretch = Mathf.Clamp(vy * 0.03f, -0.12f, 0.15f);
                scale = new Vector3(1f - stretch * 0.7f, 1f + stretch, 1f);
                rot = (facingRight ? -1f : 1f) * Mathf.Clamp(vy * 1.5f, -10f, 10f);
                if (hasWalk) frame = walkFrames[Mathf.Min(1, walkFrames.Length - 1)]; // mid-stride pose for jumps
            }
            else if (Mathf.Abs(vx) > 0.1f)
            {
                if (hasWalk)
                {
                    // the drawn walk cycle; a touch faster when the fighter is fast
                    frame = Loop(walkFrames, walkFrameTime, t);
                }
                else
                {
                    rot = Mathf.Sin(t * 16f) * (hasArt ? 4f : 7f);
                    pos.y = Mathf.Abs(Mathf.Sin(t * 16f)) * 0.05f;
                }
            }
            else if (!hasIdle)
            {
                float breathe = Mathf.Sin(t * 3.5f);
                pos.y = hasArt ? 0f : breathe * 0.012f;
                scale = new Vector3(1f - breathe * 0.015f, 1f + breathe * 0.02f, 1f);
            }

            if (blocking)
            {
                scale = new Vector3(1.08f, 0.82f, 1f);
                pos.y = hasArt ? 0f : -0.09f;
                rot = 0f;
                tint = new Color(0.65f, 0.8f, 1f);
            }

            float dir = facingRight ? 1f : -1f;
            if (attackTimer > 0f)
            {
                float elapsed = attackDuration - attackTimer;
                attackTimer -= dt;
                if (HasAttackFrames)
                {
                    // the drawing does the motion: just show the right frame
                    frame = attackFrames[Mathf.Clamp((int)(elapsed / frameTime), 0, attackFrames.Length - 1)];
                    rot = 0f;
                }
                else
                {
                    float p = 1f - Mathf.Clamp01(attackTimer / attackDuration);
                    // wind up (lean back) then lunge forward
                    float lunge = p < 0.4f ? -Mathf.Sin(p / 0.4f * Mathf.PI * 0.5f) * 0.08f
                                           : Mathf.Sin((p - 0.4f) / 0.6f * Mathf.PI) * 0.28f;
                    pos.x += lunge * dir;
                    rot += -dir * (p < 0.4f ? -8f * (p / 0.4f) : 12f * Mathf.Sin((p - 0.4f) / 0.6f * Mathf.PI));
                }
            }

            if (specialTimer > 0f)
            {
                float elapsed = specialDuration - specialTimer;
                specialTimer -= dt;
                float p = 1f - Mathf.Clamp01(specialTimer / specialDuration);
                float grow = 1f + Mathf.Sin(p * Mathf.PI) * 0.3f;
                scale *= grow;
                if (HasAttackFrames)
                {
                    frame = attackFrames[Mathf.Clamp((int)(elapsed / specialDuration * attackFrames.Length), 0, attackFrames.Length - 1)];
                }
                else
                {
                    rot += -dir * p * 360f;
                }
                pos.x += Mathf.Sin(p * Mathf.PI) * 0.35f * dir;
                tint = Color.Lerp(tint, new Color(1f, 0.9f, 0.3f), Mathf.Sin(p * Mathf.PI));
            }

            if (hitTimer > 0f)
            {
                hitTimer -= dt;
                pos.x += Random.Range(-0.05f, 0.05f);
                tint = hitWasBlocked ? new Color(0.6f, 0.85f, 1f) : new Color(1f, 0.35f, 0.35f);
            }
        }

        if (frame != null && spriteRenderer.sprite != frame) spriteRenderer.sprite = frame;
        spriteRenderer.color = tint;
        spriteRenderer.flipX = flipX;
        transform.localPosition = pos + baseOffset;
        transform.localRotation = Quaternion.Euler(0f, 0f, rot);
        transform.localScale = scale;
    }

    static Sprite Loop(Sprite[] frames, float frameDuration, float time)
    {
        if (frames == null || frames.Length == 0) return null;
        return frames[(int)(time / frameDuration) % frames.Length];
    }

    static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }
}
