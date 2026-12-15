using System;
using UnityEngine;
using UnityEngine.UI;

public class PlayerHealth : MonoBehaviour
{
    [Header("Health")]
    public int maxHealth = 100;
    public int currentHealth;
    public Image healthBar;

    [Tooltip("Menu demo fight: takes hits but never dies")]
    public bool demoMode = false;

    public event Action<PlayerHealth, int, bool> OnDamaged; // target, damage, blocked

    public bool IsDead => currentHealth <= 0;
    public float HealthPercent => maxHealth > 0 ? (float)currentHealth / maxHealth : 0f;

    private FighterVisual visual;
    private PlayerCombat combat;
    private float shownFill = 1f;

    private void OnEnable()
    {
        GameController.OnReset += ResetHealth;
    }

    private void OnDisable()
    {
        GameController.OnReset -= ResetHealth;
    }

    void Awake()
    {
        currentHealth = maxHealth;
        combat = GetComponent<PlayerCombat>();
    }

    void Start()
    {
        if (visual == null) visual = GetComponentInChildren<FighterVisual>();
        shownFill = HealthPercent;
        UpdateHealthBar(true);
    }

    void Update()
    {
        UpdateHealthBar(false);
    }

    public void SetVisual(FighterVisual v) { visual = v; }

    public int TakeDamage(int damage)
    {
        if (currentHealth <= 0) return 0;

        bool blocked = combat != null && combat.IsBlocking;
        if (blocked) damage = Mathf.Max(1, Mathf.RoundToInt(damage * 0.2f));

        currentHealth = Mathf.Max(currentHealth - damage, 0);
        if (demoMode)
        {
            if (currentHealth < maxHealth * 0.25f) currentHealth = maxHealth;
        }

        if (visual == null) visual = GetComponentInChildren<FighterVisual>();
        if (visual != null) visual.PlayHit(blocked);
        OnDamaged?.Invoke(this, damage, blocked);

        if (currentHealth <= 0)
        {
            GameController controller = FindAnyObjectByType<GameController>();
            if (controller != null) controller.CheckWinner();
        }
        return damage;
    }

    private void UpdateHealthBar(bool instant)
    {
        if (healthBar == null) return;
        float target = HealthPercent;
        if (!instant && Mathf.Approximately(shownFill, target) && Mathf.Approximately(healthBar.fillAmount, target)) return;
        shownFill = instant ? target : Mathf.MoveTowards(shownFill, target, Time.unscaledDeltaTime * 1.5f);
        healthBar.fillAmount = shownFill;

        Color full = new Color(0f, 0.475f, 0.06f); // green from the HUD art
        Color mid = new Color(1f, 0.8f, 0.15f);
        Color low = new Color(0.95f, 0.2f, 0.2f);
        healthBar.color = shownFill > 0.5f ? Color.Lerp(mid, full, (shownFill - 0.5f) * 2f)
                                           : Color.Lerp(low, mid, shownFill * 2f);
    }

    public void ResetHealth()
    {
        currentHealth = maxHealth;
        UpdateHealthBar(false);
    }
}
