using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class GameController : MonoBehaviour
{
    [Header("Players")]
    public PlayerHealth player1;
    public PlayerHealth player2;
    [Header("Spawn Positions")]
    public Transform player1Spawn;
    public Transform player2Spawn;
    [Header("UI (old game over screen, replaced by GameUI)")]
    public GameObject gameOverPanel;
    public TMP_Text winnerText;
    [Header("Match")]
    public int roundsToWin = 2;
    public float roundTime = 90f;

    public static event Action OnReset;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { OnReset = null; }

    public enum State { Menu, CharacterSelect, Countdown, Fighting, RoundOver, Victory }
    public State CurrentState { get; private set; } = State.Menu;
    public bool IsPaused { get; private set; }
    public bool VsComputer { get; private set; }
    public FighterDefinition Fighter1 { get; private set; }
    public FighterDefinition Fighter2 { get; private set; }
    public int Wins1 { get; private set; }
    public int Wins2 { get; private set; }
    public int RoundNumber { get; private set; }
    public float TimeLeft { get; private set; }

    public class Rig
    {
        public int index;
        public PlayerHealth health;
        public PlayerMovement movement;
        public PlayerCombat combat;
        public PlayerKnockback knockback;
        public Rigidbody2D body;
        public FighterVisual visual;
        public FighterKeyboardInput keyboard;
        public FighterAI ai;
        public Transform spawn;
        public TMP_Text nameLabel;
        public FighterDefinition def;
    }

    public Rig P1 { get; private set; }
    public Rig P2 { get; private set; }

    private GameUI ui;
    private CameraFX cameraFX;
    private Coroutine flowRoutine;

    void Awake()
    {
        Time.timeScale = 1f;
        // steady 60 fps instead of "as fast as possible": laptops otherwise overheat and start to stutter
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;

        Material spriteMaterial = null;
        SpriteRenderer anyRenderer = player1 != null ? player1.GetComponent<SpriteRenderer>() : null;
        if (anyRenderer != null) spriteMaterial = anyRenderer.sharedMaterial;

        P1 = BuildRig(player1, player1Spawn, 1);
        P2 = BuildRig(player2, player2Spawn, 2);
        P1.movement.opponent = P2.movement.transform;
        P2.movement.opponent = P1.movement.transform;
        P1.ai.SetOpponent(P2.movement.transform);
        P2.ai.SetOpponent(P1.movement.transform);

        ArenaDecorator.Build(spriteMaterial);

        Camera cam = Camera.main;
        if (cam != null)
        {
            cameraFX = cam.GetComponent<CameraFX>();
            if (cameraFX == null) cameraFX = cam.gameObject.AddComponent<CameraFX>();
        }

        ui = GetComponent<GameUI>();
        if (ui == null) ui = gameObject.AddComponent<GameUI>();
        ui.Init(this);
    }

    Rig BuildRig(PlayerHealth health, Transform spawn, int index)
    {
        Rig r = new Rig { index = index, health = health, spawn = spawn };
        GameObject go = health.gameObject;
        r.movement = go.GetComponent<PlayerMovement>();
        r.combat = go.GetComponent<PlayerCombat>();
        r.knockback = go.GetComponent<PlayerKnockback>();
        r.body = go.GetComponent<Rigidbody2D>();

        // The old PlayerInput components are replaced by FighterKeyboardInput
        // (two PlayerInputs can't share one keyboard reliably).
        PlayerInput playerInput = go.GetComponent<PlayerInput>();
        if (playerInput != null) playerInput.enabled = false;

        // Visual child with the generated cat sprite
        SpriteRenderer rootRenderer = go.GetComponent<SpriteRenderer>();
        GameObject visualGo = new GameObject("Visual");
        visualGo.transform.SetParent(go.transform, false);
        SpriteRenderer sr = visualGo.AddComponent<SpriteRenderer>();
        if (rootRenderer != null)
        {
            sr.sharedMaterial = rootRenderer.sharedMaterial;
            sr.sortingLayerID = rootRenderer.sortingLayerID;
            rootRenderer.enabled = false;
        }
        sr.sortingOrder = 10 + index;
        r.visual = visualGo.AddComponent<FighterVisual>();
        r.visual.Init(sr, r.movement, r.body);
        health.SetVisual(r.visual);

        // coloured shadow on the floor: blue for P1, red for P2
        Color shadowColor = index == 1 ? new Color(0.25f, 0.55f, 1f, 0.75f) : new Color(1f, 0.22f, 0.28f, 0.75f);
        FighterShadow.Create(go.transform, shadowColor, r.movement.groundLayer, sr.sharedMaterial, sr.sortingLayerID, 5);
        r.combat.SetVisual(r.visual);

        r.keyboard = go.AddComponent<FighterKeyboardInput>();
        r.keyboard.Setup(index);
        r.keyboard.enabled = false;
        r.ai = go.AddComponent<FighterAI>();
        r.ai.enabled = false;

        // "Player 1" / "Player 2" label above the health bar
        if (health.healthBar != null && health.healthBar.transform.parent != null)
            r.nameLabel = health.healthBar.transform.parent.GetComponentInChildren<TMP_Text>(true);

        health.OnDamaged += OnFighterDamaged;
        r.combat.OnHitLanded += OnHitLanded;
        r.combat.OnSpecialStarted += c => OnSpecialStarted(r);
        return r;
    }

    void Start()
    {
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        ShowMainMenu();
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            if (CurrentState == State.Fighting || CurrentState == State.Countdown) SetPaused(!IsPaused);
            else ui.OnEscape();
        }

        if (CurrentState == State.Fighting && !IsPaused)
        {
            TimeLeft -= Time.deltaTime;
            if (TimeLeft <= 0f)
            {
                TimeLeft = 0f;
                float h1 = P1.health.HealthPercent, h2 = P2.health.HealthPercent;
                int winner = Mathf.Approximately(h1, h2) ? 0 : (h1 > h2 ? 1 : 2);
                EndRound(winner, false);
            }
        }
    }

    // ------------------------------------------------------------------ flow

    public void ShowMainMenu()
    {
        StopFlow();
        SetPaused(false);
        CurrentState = State.Menu;
        if (cameraFX != null) { cameraFX.ResetView(); cameraFX.allowShake = false; }

        // Demo fight between two random cats in the background
        FighterDefinition[] all = FighterRoster.All;
        int a = UnityEngine.Random.Range(0, all.Length);
        int b = (a + UnityEngine.Random.Range(1, all.Length)) % all.Length;
        ApplyFighter(P1, all[a]);
        ApplyFighter(P2, all[b]);
        ResetFighters(true);
        SetDemoMode(true);
        SetControls(true, demo: true);
        ui.ShowMainMenu();
    }

    public void ShowCharacterSelect(bool vsComputer)
    {
        StopFlow();
        SetPaused(false);
        VsComputer = vsComputer;
        CurrentState = State.CharacterSelect;
        SetControls(false);
        SetDemoMode(false);
        if (cameraFX != null) cameraFX.ResetView();
        ResetFighters(true);
        ui.ShowCharacterSelect(vsComputer);
    }

    public void ShowCharacterSelect() { ShowCharacterSelect(VsComputer); }

    public void StartMatch(FighterDefinition f1, FighterDefinition f2)
    {
        StopFlow();
        SetPaused(false);
        Fighter1 = f1;
        Fighter2 = f2;
        ApplyFighter(P1, f1);
        ApplyFighter(P2, f2);
        SetDemoMode(false);
        Wins1 = Wins2 = 0;
        RoundNumber = 0;
        P1.combat.ResetCombat(true);
        P2.combat.ResetCombat(true);
        if (cameraFX != null) { cameraFX.ResetView(); cameraFX.allowShake = true; }
        flowRoutine = StartCoroutine(RoundRoutine());
    }

    public void Rematch()
    {
        if (Fighter1 == null || Fighter2 == null) { ShowMainMenu(); return; }
        StartMatch(Fighter1, Fighter2);
    }

    // Called by the old RESTART button in the scene
    public void ResetGame()
    {
        Rematch();
    }

    IEnumerator RoundRoutine()
    {
        RoundNumber++;
        CurrentState = State.Countdown;
        SetControls(false);
        ResetFighters(false);
        TimeLeft = roundTime;
        ui.ShowHud();

        bool finalRound = Wins1 == roundsToWin - 1 && Wins2 == roundsToWin - 1;
        yield return ui.PlayCountdown(finalRound ? "FINAL ROUND" : "ROUND " + RoundNumber);

        CurrentState = State.Fighting;
        SetControls(true);
        flowRoutine = null;
    }

    public void CheckWinner()
    {
        if (CurrentState != State.Fighting) return;
        bool dead1 = P1.health.IsDead, dead2 = P2.health.IsDead;
        if (!dead1 && !dead2) return;
        int winner = dead1 && dead2 ? 0 : (dead1 ? 2 : 1);
        EndRound(winner, true);
    }

    void EndRound(int winner, bool knockout)
    {
        if (CurrentState != State.Fighting) return;
        CurrentState = State.RoundOver;
        SetControls(false);
        if (winner == 1) Wins1++;
        else if (winner == 2) Wins2++;
        StopFlow();
        flowRoutine = StartCoroutine(RoundOverRoutine(winner, knockout));
    }

    IEnumerator RoundOverRoutine(int winner, bool knockout)
    {
        Rig loser = winner == 1 ? P2 : winner == 2 ? P1 : null;
        if (knockout)
        {
            if (loser != null) loser.visual.PlayDefeat();
            else { P1.visual.PlayDefeat(); P2.visual.PlayDefeat(); }
            if (cameraFX != null) cameraFX.Shake(0.35f, 0.4f);
            Time.timeScale = 0.3f;
            yield return new WaitForSecondsRealtime(0.8f);
            Time.timeScale = 1f;
        }

        string headline = knockout ? "K.O.!" : "TIME!";
        string sub = winner == 0 ? "DRAW — replay the round"
                                 : NameOf(winner).ToUpper() + " takes the round";
        yield return ui.PlayRoundResult(headline, sub);

        if (Wins1 >= roundsToWin || Wins2 >= roundsToWin)
        {
            ShowVictory(Wins1 >= roundsToWin ? 1 : 2);
        }
        else
        {
            flowRoutine = StartCoroutine(RoundRoutine());
        }
    }

    void ShowVictory(int winner)
    {
        CurrentState = State.Victory;
        flowRoutine = null;
        Rig w = winner == 1 ? P1 : P2;
        Rig l = winner == 1 ? P2 : P1;
        SetControls(false);
        w.visual.PlayVictory();
        l.visual.PlayDefeat();
        if (cameraFX != null) cameraFX.Focus(w.health.transform, 3.2f);

        FighterDefinition def = winner == 1 ? Fighter1 : Fighter2;
        bool computerWon = VsComputer && winner == 2;
        ui.ShowVictory(def, winner, computerWon, Wins1, Wins2);
    }

    void StopFlow()
    {
        if (flowRoutine != null) StopCoroutine(flowRoutine);
        flowRoutine = null;
        if (ui != null) ui.StopAnnouncements();
        Time.timeScale = 1f;
    }

    public void SetPaused(bool paused)
    {
        IsPaused = paused;
        Time.timeScale = paused ? 0f : 1f;
        if (ui != null) ui.ShowPause(paused);
    }

    public string NameOf(int player)
    {
        FighterDefinition d = player == 1 ? Fighter1 : Fighter2;
        string n = d != null ? d.fighterName : "P" + player;
        if (player == 2 && VsComputer) n += " (CPU)";
        return n;
    }

    // ------------------------------------------------------------------ fighters

    void ApplyFighter(Rig r, FighterDefinition d)
    {
        if (d == null) return;
        r.def = d;
        r.combat.specialHitsAnywhere = d.ultHitsAnywhere;
        r.health.maxHealth = d.maxHealth;
        r.movement.moveSpeed = d.moveSpeed;
        r.movement.jumpPower = d.jumpPower;
        r.combat.attackDamage = d.damage;
        r.combat.attackRange = d.attackRange;
        r.combat.attackCooldown = d.attackCooldown;
        r.visual.SetFighter(d);
        // with a drawn attack animation the hit lands on the frame where the blow connects
        r.combat.attackWindup = r.visual.HasAttackFrames ? Mathf.Max(0.05f, d.attackHitFrame * d.attackFrameTime) : 0.1f;
        if (r.nameLabel != null)
        {
            r.nameLabel.text = d.fighterName.ToUpper();
            r.nameLabel.textWrappingMode = TextWrappingModes.NoWrap;
        }
    }

    void ResetFighters(bool resetMeter)
    {
        OnReset?.Invoke();
        foreach (Rig r in new[] { P1, P2 })
        {
            if (r.spawn != null) r.health.transform.position = r.spawn.position;
            r.knockback.Cancel();
            r.movement.Stop();
            r.combat.ResetCombat(resetMeter);
            r.visual.ResetPose();
        }
        P1.movement.SetFacing(true);
        P2.movement.SetFacing(false);
    }

    void SetDemoMode(bool demo)
    {
        P1.health.demoMode = demo;
        P2.health.demoMode = demo;
        P1.ai.aggression = demo ? 0.45f : 0.7f;
        P2.ai.aggression = demo ? 0.45f : 0.7f;
    }

    void SetControls(bool on, bool demo = false)
    {
        foreach (Rig r in new[] { P1, P2 })
        {
            bool cpu = demo || (r.index == 2 && VsComputer);
            r.movement.controlsEnabled = on;
            r.combat.controlsEnabled = on;
            r.keyboard.enabled = on && !cpu;
            r.ai.enabled = on && cpu;
            if (!on)
            {
                r.movement.SetMoveInput(0f);
                r.combat.SetBlocking(false);
                r.combat.CancelAttack();
            }
        }
    }

    // ------------------------------------------------------------------ fx

    bool cutInPlaying;

    /// <summary>Full-screen ULT picture: the fight freezes for a moment, then the ULT lands.</summary>
    void OnSpecialStarted(Rig r)
    {
        if (CurrentState != State.Fighting || cutInPlaying) return;
        FighterArtSet art = FighterArt.Get(r.def);
        if (art == null || art.ult == null) return;
        StartCoroutine(UltCutIn(art.ult));
    }

    IEnumerator UltCutIn(Sprite picture)
    {
        cutInPlaying = true;
        Time.timeScale = 0f;
        float duration = ui.PlayUltCutIn(picture);
        yield return new WaitForSecondsRealtime(duration);
        cutInPlaying = false;
        if (!IsPaused && (CurrentState == State.Fighting || CurrentState == State.Countdown)) Time.timeScale = 1f;
        if (cameraFX != null) cameraFX.Shake(0.35f, 0.4f);
    }

    void OnFighterDamaged(PlayerHealth target, int damage, bool blocked)
    {
        if (CurrentState == State.Menu) return;
        ui.SpawnPopup(blocked ? "BLOCK" : "-" + damage, target.transform.position + Vector3.up * 1.3f,
            blocked ? new Color(0.6f, 0.85f, 1f) : new Color(1f, 0.9f, 0.3f), blocked ? 40 : 52);
    }

    void OnHitLanded(PlayerCombat attacker, PlayerHealth target, int damage, bool special, bool blocked, int combo)
    {
        if (CurrentState == State.Menu) return;
        Vector3 pos = target.transform.position + Vector3.up * 2.1f;
        if (special)
        {
            ui.SpawnPopup("ULT!", pos, new Color(0.95f, 0.2f, 0.25f), 80);
            if (cameraFX != null) cameraFX.Shake(0.3f, 0.35f);
        }
        else
        {
            if (cameraFX != null) cameraFX.Shake(blocked ? 0.04f : 0.1f, 0.15f);
            if (!blocked && combo >= 2) ui.SpawnPopup("COMBO x" + combo, pos, new Color(1f, 0.9f, 0.9f), 44);
        }
    }
}
