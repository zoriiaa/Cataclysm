using UnityEngine;

/// <summary>
/// Simple computer opponent: walks up, attacks, sometimes blocks, jumps and uses the super attack.
/// </summary>
public class FighterAI : MonoBehaviour
{
    public Transform opponent;
    [Range(0f, 1f)] public float aggression = 0.7f;
    [Range(0f, 1f)] public float blockChance = 0.35f;

    private PlayerMovement movement;
    private PlayerCombat combat;
    private PlayerCombat opponentCombat;
    private PlayerHealth opponentHealth;

    private float thinkTimer;
    private float desiredMove;
    private float blockUntil;
    private bool reactedToWindup;

    void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        combat = GetComponent<PlayerCombat>();
    }

    public void SetOpponent(Transform t)
    {
        opponent = t;
        opponentCombat = t != null ? t.GetComponent<PlayerCombat>() : null;
        opponentHealth = t != null ? t.GetComponent<PlayerHealth>() : null;
    }

    void Update()
    {
        if (opponent == null || movement == null || combat == null) return;
        if (opponentHealth != null && opponentHealth.IsDead)
        {
            movement.SetMoveInput(0f);
            combat.SetBlocking(false);
            return;
        }

        float dx = opponent.position.x - transform.position.x;
        float dist = Mathf.Abs(dx);
        float reach = combat.attackRange + 1.9f;

        // React to the opponent winding up an attack
        if (opponentCombat != null && opponentCombat.IsWindingUp && dist < reach + 0.5f)
        {
            if (!reactedToWindup)
            {
                reactedToWindup = true;
                if (Random.value < blockChance) blockUntil = Time.time + 0.45f;
            }
        }
        else reactedToWindup = false;

        thinkTimer -= Time.deltaTime;
        if (thinkTimer <= 0f)
        {
            thinkTimer = Random.Range(0.12f, 0.3f);
            Think(dx, dist, reach);
        }

        bool blocking = Time.time < blockUntil;
        combat.SetBlocking(blocking);
        movement.SetMoveInput(blocking ? 0f : desiredMove);
    }

    void Think(float dx, float dist, float reach)
    {
        float dir = Mathf.Sign(dx);

        if (combat.SpecialReady && dist < reach * 1.3f && Random.value < 0.6f)
        {
            movement.SetFacing(dx > 0f);
            combat.TrySpecial();
            return;
        }

        if (dist > reach)
        {
            desiredMove = dir;
            bool opponentAbove = opponent.position.y > transform.position.y + 1f;
            if ((opponentAbove && Random.value < 0.4f) || Random.value < 0.05f) movement.TryJump();
        }
        else
        {
            float r = Random.value;
            if (r < aggression)
            {
                desiredMove = 0f;
                movement.SetFacing(dx > 0f);
                combat.TryAttack();
            }
            else if (r < aggression + 0.15f)
            {
                desiredMove = -dir; // step back
            }
            else
            {
                desiredMove = 0f;
                if (Random.value < 0.3f) movement.TryJump();
            }
        }
    }

    void OnDisable()
    {
        if (movement != null) movement.SetMoveInput(0f);
        if (combat != null) combat.SetBlocking(false);
    }
}
