using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCombat : MonoBehaviour
{
    [Header("Attacking")]
    public int attackDamage = 10;
    public float attackRange = 1f;
    public Transform attackPoint;
    public LayerMask enemyLayer;
    [Tooltip("Short wind-up before the hit lands (gives the opponent a chance to block)")]
    public float attackWindup = 0.1f;
    [Header("Cooldown")]
    public float attackCooldown = 0.5f;

    [Header("Super attack")]
    public float specialMax = 100f;
    public float specialMeter = 0f;
    public float specialDamageMultiplier = 2.6f;
    public float specialRangeMultiplier = 1.6f;
    [Tooltip("The ULT reaches the opponent anywhere on the screen")]
    public bool specialHitsAnywhere = false;

    [Header("Control")]
    public bool controlsEnabled = true;

    public bool IsBlocking { get; private set; }
    public bool IsWindingUp { get; private set; }
    public bool SpecialReady => specialMeter >= specialMax;
    public float SpecialFill => specialMax > 0f ? Mathf.Clamp01(specialMeter / specialMax) : 0f;
    public int ComboCount => comboCount;

    /// <summary>attacker, target, damage, special, blocked, combo</summary>
    public event Action<PlayerCombat, PlayerHealth, int, bool, bool, int> OnHitLanded;
    /// <summary>Raised the moment a ULT starts (used for the full-screen cut-in).</summary>
    public event Action<PlayerCombat> OnSpecialStarted;

    private float nextAttackTime = 0f;
    private int comboCount;
    private float lastHitTime = -10f;
    private FighterVisual visual;
    private PlayerKnockback knockback;
    private Coroutine attackRoutine;

    void Awake()
    {
        knockback = GetComponent<PlayerKnockback>();
        if (enemyLayer.value == 0) enemyLayer = 1 << gameObject.layer;
    }

    public void SetVisual(FighterVisual v) { visual = v; }

    public void SetBlocking(bool value)
    {
        bool canBlock = controlsEnabled && !IsWindingUp && !(knockback != null && knockback.isKnockedBack);
        IsBlocking = value && canBlock;
        if (visual != null) visual.SetBlocking(IsBlocking);
    }

    public bool TryAttack()
    {
        if (!controlsEnabled || IsBlocking || IsWindingUp || Time.time < nextAttackTime) return false;
        nextAttackTime = Time.time + attackCooldown;
        if (visual != null) visual.PlayAttack(attackWindup + 0.12f);
        attackRoutine = StartCoroutine(AttackRoutine(false));
        return true;
    }

    public bool TrySpecial()
    {
        if (!controlsEnabled || IsBlocking || IsWindingUp || !SpecialReady) return false;
        specialMeter = 0f;
        nextAttackTime = Time.time + attackCooldown * 1.5f;
        if (visual != null) visual.PlaySpecial();
        attackRoutine = StartCoroutine(AttackRoutine(true));
        OnSpecialStarted?.Invoke(this);
        return true;
    }

    private IEnumerator AttackRoutine(bool special)
    {
        IsWindingUp = true;
        yield return new WaitForSeconds(special ? Mathf.Max(0.18f, attackWindup) : attackWindup);
        IsWindingUp = false;
        attackRoutine = null;
        if (!controlsEnabled) yield break;

        float range = special ? (specialHitsAnywhere ? 1000f : attackRange * specialRangeMultiplier) : attackRange;
        Collider2D[] enemies = Physics2D.OverlapCircleAll(attackPoint.position, range, enemyLayer);
        HashSet<PlayerHealth> alreadyHit = new HashSet<PlayerHealth>();

        foreach (Collider2D enemy in enemies)
        {
            if (enemy.gameObject == gameObject) continue;
            PlayerHealth health = enemy.GetComponentInParent<PlayerHealth>();
            if (health == null || health.gameObject == gameObject || health.IsDead || alreadyHit.Contains(health)) continue;
            alreadyHit.Add(health);

            PlayerCombat targetCombat = health.GetComponent<PlayerCombat>();
            bool blocked = targetCombat != null && targetCombat.IsBlocking;

            if (Time.time - lastHitTime < 1.0f) comboCount++;
            else comboCount = 1;
            lastHitTime = Time.time;

            int damage = special ? Mathf.RoundToInt(attackDamage * specialDamageMultiplier) : attackDamage;
            if (!special && comboCount >= 3 && comboCount % 3 == 0) damage = Mathf.RoundToInt(damage * 1.5f);

            int applied = health.TakeDamage(damage);

            if (!blocked)
            {
                PlayerKnockback targetKnockback = health.GetComponent<PlayerKnockback>();
                if (targetKnockback != null) targetKnockback.PlayerFeedback(gameObject, special ? 2.2f : 1f);
                if (targetCombat != null) targetCombat.CancelAttack();
            }

            if (!special) AddMeter(blocked ? 4f : 14f);
            if (targetCombat != null) targetCombat.AddMeter(blocked ? 5f : 9f);

            OnHitLanded?.Invoke(this, health, applied, special, blocked, comboCount);
        }
    }

    public void AddMeter(float amount)
    {
        specialMeter = Mathf.Clamp(specialMeter + amount, 0f, specialMax);
    }

    public void CancelAttack()
    {
        if (attackRoutine != null) StopCoroutine(attackRoutine);
        attackRoutine = null;
        IsWindingUp = false;
    }

    public void ResetCombat(bool resetMeter)
    {
        CancelAttack();
        IsBlocking = false;
        if (visual != null) visual.SetBlocking(false);
        comboCount = 0;
        nextAttackTime = 0f;
        if (resetMeter) specialMeter = 0f;
    }

    // Kept for the PlayerInput events that are set up in the scene
    public void Attack(InputAction.CallbackContext context)
    {
        if (context.performed) TryAttack();
    }

    private void OnDrawGizmosSelected()
    {
        if (attackPoint == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(attackPoint.position, attackRange);
    }
}
