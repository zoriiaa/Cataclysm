using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Builds every screen in code, following the concept art:
/// main menu (start / dossier / exit), dossier, character select (cross grid, big portraits,
/// timer, START), VS splash, fight HUD (portraits, HP bars, timer box, ULT bars),
/// countdown, pause and the victory screen.
/// </summary>
public class GameUI : MonoBehaviour
{
    // ---------------------------------------------------------------- palette
    static readonly Color Ink = new Color(0.05f, 0.05f, 0.05f);
    static readonly Color Paper = new Color(0.843f, 0.843f, 0.843f);
    static readonly Color BoxFill = new Color(0.9f, 0.9f, 0.9f);
    static readonly Color MenuButton = new Color(0.66f, 0.66f, 0.66f);
    static readonly Color P1Color = new Color(0.25f, 0.5f, 1f);
    static readonly Color P2Color = new Color(0.9f, 0.2f, 0.25f);
    static readonly Color UltRed = new Color(0.78f, 0.1f, 0.14f);
    static readonly Color TimerRed = new Color(0.86f, 0.33f, 0.38f);

    const float SelectTime = 30f;

    GameController game;
    RectTransform root;

    // screens
    GameObject menuPanel, dossierPanel, selectPanel, vsPanel, hudPanel, pausePanel, victoryPanel;
    RectTransform popupLayer;

    // menu
    RectTransform titleRect;
    Button menuFirstButton;

    // hud
    TextMeshProUGUI timerText, announceText, announceSub;
    Image hp1, hp2, ult1, ult2, hudPortrait1, hudPortrait2;
    TextMeshProUGUI hudName1, hudName2, ultLabel1, ultLabel2;
    readonly List<Image> pips1 = new List<Image>();
    readonly List<Image> pips2 = new List<Image>();

    // select
    class Cell
    {
        public int fighter; // index in roster, -1 = random, -2 = empty
        public RectTransform rect;
        public Image box, portrait;
        public bool rightSide;
    }
    readonly List<Cell> leftCells = new List<Cell>();
    readonly List<Cell> rightCells = new List<Cell>();
    Image highlight1, highlight2;
    Image bigPortrait1, bigPortrait2;
    TextMeshProUGUI bigName1, bigName2, p2BoxText, selectTimerText, startText;
    Image startBox;
    int cursor1, cursor2;      // indices into leftCells / rightCells
    int chosen1, chosen2;      // roster indices after locking
    bool locked1, locked2, vsComputer, cpuPicking, matchStarting;
    float selectTimer;
    Coroutine cpuRoutine;

    // vs
    RectTransform vsLeft, vsRight, vsText;
    Image vsLeftImage, vsRightImage;
    TextMeshProUGUI vsLeftName, vsRightName;

    // pause
    Button pauseFirstButton;

    // victory
    TextMeshProUGUI victoryTitle, victoryName, victoryQuote, victoryScore;
    CanvasGroup victoryButtons;
    Button victoryFirstButton;
    bool victoryWin;
    float victoryTime;
    class Confetti { public RectTransform rect; public Vector2 velocity; public float spin, sway, phase; }
    readonly List<Confetti> confetti = new List<Confetti>();

    Coroutine announceRoutine;
    static Sprite outlineSprite, ultSprite;

    // ================================================================== setup

    public void Init(GameController controller)
    {
        game = controller;

        GameObject canvasGo = new GameObject("GameUI Canvas");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        root = canvasGo.GetComponent<RectTransform>();

        EnsureEventSystem();

        BuildHud();
        popupLayer = Stretch(NewRect("Popups", root));
        BuildVictory();
        BuildMenu();
        BuildDossier();
        BuildSelect();
        BuildVs();
        BuildPause();

        // The old health bar canvases from the scene are replaced by the new HUD bars
        foreach (PlayerHealth h in new[] { game.player1, game.player2 })
        {
            if (h == null || h.healthBar == null) continue;
            Canvas c = h.healthBar.canvas;
            if (c != null) c.rootCanvas.enabled = false;
        }
        if (game.player1 != null) game.player1.healthBar = hp1;
        if (game.player2 != null) game.player2.healthBar = hp2;

        HideAll();
    }

    void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
    }

    void HideAll()
    {
        StopAllCoroutines(); // popups, CPU pick, VS splash, "FIGHT!" banner
        announceRoutine = null;
        cpuRoutine = null;
        cpuPicking = false;
        menuPanel.SetActive(false);
        dossierPanel.SetActive(false);
        selectPanel.SetActive(false);
        vsPanel.SetActive(false);
        hudPanel.SetActive(false);
        pausePanel.SetActive(false);
        victoryPanel.SetActive(false);
        ClearPopups();
        Select(null);
    }

    void Select(Button b)
    {
        EventSystem es = EventSystem.current;
        if (es == null) return;
        es.SetSelectedGameObject(b != null ? b.gameObject : null);
    }

    // ================================================================== public API

    public void ShowMainMenu()
    {
        HideAll();
        menuPanel.SetActive(true);
        Select(menuFirstButton);
    }

    public void ShowCharacterSelect(bool vsCpu)
    {
        HideAll();
        vsComputer = vsCpu;
        locked1 = locked2 = cpuPicking = matchStarting = false;
        selectTimer = SelectTime;
        cursor1 = FirstFilled(leftCells, 2);
        cursor2 = FirstFilled(rightCells, vsCpu ? 0 : 3);
        p2BoxText.text = vsCpu ? "CPU" : "P 2";
        selectPanel.SetActive(true);
    }

    public void ShowHud()
    {
        HideAll();
        hudPanel.SetActive(true);
        announceText.text = "";
        announceSub.text = "";
        hudPortrait1.sprite = CatSpriteFactory.Get(game.Fighter1);
        hudPortrait2.sprite = CatSpriteFactory.Get(game.Fighter2);
        hudName1.text = game.NameOf(1).ToUpper();
        hudName2.text = game.NameOf(2).ToUpper();
        RefreshPips();
    }

    public void ShowPause(bool paused)
    {
        if (pausePanel == null) return;
        pausePanel.SetActive(paused);
        Select(paused ? pauseFirstButton : null);
    }

    public void OnEscape()
    {
        if (dossierPanel.activeSelf) { CloseDossier(); return; }
        if (selectPanel.activeSelf && !matchStarting) { game.ShowMainMenu(); return; }
        if (victoryPanel.activeSelf) { game.ShowMainMenu(); return; }
    }

    public void StopAnnouncements()
    {
        if (announceRoutine != null) StopCoroutine(announceRoutine);
        announceRoutine = null;
        if (announceText != null) { announceText.text = ""; announceSub.text = ""; }
    }

    public IEnumerator PlayCountdown(string roundLabel)
    {
        RefreshPips();
        yield return Announce(roundLabel, "", 1.1f, Color.white, false);
        string[] steps = { "3", "2", "1" };
        foreach (string s in steps) yield return Announce(s, "", 0.6f, Color.white, false);
        announceRoutine = StartCoroutine(Announce("FIGHT!", "", 0.7f, UltRed, false));
    }

    public IEnumerator PlayRoundResult(string headline, string sub)
    {
        RefreshPips();
        yield return Announce(headline, sub, 2.2f, UltRed, true);
    }

    IEnumerator Announce(string text, string sub, float duration, Color color, bool realtime)
    {
        announceText.text = text;
        announceText.color = color;
        announceSub.text = sub;
        RectTransform rt = announceText.rectTransform;
        float t = 0f;
        while (t < duration)
        {
            t += realtime ? Time.unscaledDeltaTime : Time.deltaTime;
            float p = t / duration;
            float pop = p < 0.15f ? Mathf.Lerp(2.2f, 1f, EaseOut(p / 0.15f)) : 1f + (p - 0.15f) * 0.08f;
            rt.localScale = Vector3.one * pop;
            float alpha = p > 0.85f ? Mathf.Lerp(1f, 0f, (p - 0.85f) / 0.15f) : 1f;
            announceText.alpha = alpha;
            announceSub.alpha = alpha;
            yield return null;
        }
        announceText.text = "";
        announceSub.text = "";
    }

    public void ShowVictory(FighterDefinition def, int winner, bool computerWon, int wins1, int wins2)
    {
        HideAll();
        victoryPanel.SetActive(true);
        victoryWin = !computerWon;
        victoryTime = 0f;

        string fighterName = def != null ? def.fighterName.ToUpper() : "P" + winner;
        if (computerWon)
        {
            victoryTitle.text = "YOU LOSE";
            victoryName.text = fighterName + " (CPU)";
        }
        else
        {
            victoryTitle.text = "WINNER!";
            victoryName.text = fighterName + (game.VsComputer ? "" : "  •  P" + winner);
        }
        victoryQuote.text = def != null ? "«" + def.RandomQuote() + "»" : "";
        victoryScore.text = "rounds   " + wins1 + " : " + wins2;

        victoryButtons.alpha = 0f;
        victoryButtons.interactable = false;
        victoryButtons.blocksRaycasts = false;

        foreach (Confetti c in confetti)
        {
            c.rect.gameObject.SetActive(victoryWin);
            c.rect.anchoredPosition = new Vector2(Random.Range(-960f, 960f), Random.Range(560f, 1700f));
        }
    }

    public void SpawnPopup(string text, Vector3 worldPos, Color color, float size)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        TextMeshProUGUI t = NewText(popupLayer, text, size, color);
        t.fontStyle = FontStyles.Bold;
        t.rectTransform.sizeDelta = new Vector2(500, 100);
        t.rectTransform.position = cam.WorldToScreenPoint(worldPos);
        TextMeshProUGUI shadow = NewText(t.rectTransform, text, size, new Color(0, 0, 0, 0.7f));
        shadow.fontStyle = FontStyles.Bold;
        shadow.rectTransform.anchoredPosition = new Vector2(4, -4);
        shadow.rectTransform.sizeDelta = new Vector2(500, 100);
        shadow.transform.SetAsFirstSibling();
        StartCoroutine(PopupRoutine(t, shadow));
    }

    IEnumerator PopupRoutine(TextMeshProUGUI t, TextMeshProUGUI shadow)
    {
        RectTransform rt = t.rectTransform;
        Vector3 start = rt.position;
        float drift = Random.Range(-40f, 40f);
        float scale = root.localScale.x;
        float time = 0f;
        const float duration = 0.9f;
        while (time < duration && t != null)
        {
            time += Time.unscaledDeltaTime;
            float p = time / duration;
            rt.position = start + new Vector3(drift * p, 110f * EaseOut(p), 0f) * scale;
            rt.localScale = Vector3.one * (p < 0.15f ? Mathf.Lerp(0.4f, 1.15f, p / 0.15f) : Mathf.Lerp(1.15f, 1f, (p - 0.15f) / 0.85f));
            float a = p > 0.6f ? 1f - (p - 0.6f) / 0.4f : 1f;
            t.alpha = a;
            shadow.alpha = a * 0.7f;
            yield return null;
        }
        if (t != null) Destroy(t.gameObject);
    }

    void ClearPopups()
    {
        if (popupLayer == null) return;
        for (int i = popupLayer.childCount - 1; i >= 0; i--) Destroy(popupLayer.GetChild(i).gameObject);
    }

    // ================================================================== update

    void Update()
    {
        float ut = Time.unscaledTime;

        if (menuPanel.activeSelf && titleRect != null)
            titleRect.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(ut * 1.1f) * 1.2f);

        if (hudPanel.activeSelf) UpdateHud(ut);
        if (selectPanel.activeSelf) UpdateSelect(ut);
        if (victoryPanel.activeSelf) UpdateVictory(ut);
    }

    void UpdateHud(float ut)
    {
        int seconds = Mathf.CeilToInt(game.TimeLeft);
        timerText.text = seconds.ToString();
        timerText.color = seconds <= 10 && game.CurrentState == GameController.State.Fighting
            ? Color.Lerp(TimerRed, Color.red, Mathf.PingPong(ut * 3f, 1f))
            : TimerRed;

        UpdateUlt(ult1, ultLabel1, game.P1.combat, "[G]", ut);
        UpdateUlt(ult2, ultLabel2, game.P2.combat, game.VsComputer ? "" : "[Num2]", ut);
    }

    void UpdateUlt(Image fill, TextMeshProUGUI label, PlayerCombat combat, string key, float ut)
    {
        fill.fillAmount = Mathf.MoveTowards(fill.fillAmount, combat.SpecialFill, Time.unscaledDeltaTime * 2f);
        if (combat.SpecialReady)
        {
            fill.color = Color.Lerp(Color.white, new Color(1f, 0.7f, 0.7f), Mathf.PingPong(ut * 4f, 1f));
            label.text = ("ULT " + key).Trim() + "!";
        }
        else
        {
            fill.color = Color.white;
            label.text = "ULT";
        }
    }

    void RefreshPips()
    {
        for (int i = 0; i < pips1.Count; i++) pips1[i].color = i < game.Wins1 ? UltRed : new Color(1f, 1f, 1f, 0.6f);
        for (int i = 0; i < pips2.Count; i++) pips2[i].color = i < game.Wins2 ? UltRed : new Color(1f, 1f, 1f, 0.6f);
    }

    void UpdateVictory(float ut)
    {
        float dt = Time.unscaledDeltaTime;
        victoryTime += dt;

        float pop = victoryTime < 0.35f ? Mathf.Lerp(3f, 1f, EaseOut(victoryTime / 0.35f)) : 1f + Mathf.Sin(ut * 3f) * 0.04f;
        victoryTitle.rectTransform.localScale = Vector3.one * pop;
        victoryTitle.color = victoryWin ? Color.Lerp(Color.white, UltRed, Mathf.PingPong(ut * 1.5f, 1f)) : new Color(0.75f, 0.75f, 0.75f);

        float nameP = Mathf.Clamp01((victoryTime - 0.3f) / 0.4f);
        victoryName.alpha = nameP;
        victoryName.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-300f, 0f, EaseOut(nameP)), 265);
        victoryQuote.alpha = Mathf.Clamp01((victoryTime - 0.8f) / 0.4f);
        victoryScore.alpha = Mathf.Clamp01((victoryTime - 1.0f) / 0.4f);

        float b = Mathf.Clamp01((victoryTime - 1.4f) / 0.4f);
        victoryButtons.alpha = b;
        if (b >= 1f && !victoryButtons.interactable)
        {
            victoryButtons.interactable = true;
            victoryButtons.blocksRaycasts = true;
            Select(victoryFirstButton);
        }

        if (!victoryWin) return;
        foreach (Confetti c in confetti)
        {
            Vector2 p = c.rect.anchoredPosition;
            p += c.velocity * dt;
            p.x += Mathf.Sin(ut * c.sway + c.phase) * 60f * dt;
            if (p.y < -600f)
            {
                p.y = Random.Range(560f, 700f);
                p.x = Random.Range(-960f, 960f);
            }
            c.rect.anchoredPosition = p;
            c.rect.localRotation = Quaternion.Euler(0, 0, c.rect.localEulerAngles.z + c.spin * dt);
            c.rect.localScale = new Vector3(1f, Mathf.Sin(ut * c.sway * 2f + c.phase), 1f);
        }
    }

    // ================================================================== character select

    void UpdateSelect(float ut)
    {
        Keyboard kb = Keyboard.current;

        if (!matchStarting)
        {
            selectTimer -= Time.unscaledDeltaTime;
            if (selectTimer <= 0f)
            {
                // time is up: lock whatever is under the cursors and go
                selectTimer = 0f;
                StopCpuPick();
                if (!locked1) Lock(1);
                if (!locked2) Lock(2);
                StartPressed();
            }
        }
        selectTimerText.text = Mathf.CeilToInt(selectTimer).ToString();

        if (kb != null && !matchStarting)
        {
            // START (checked before locking so one key press can't lock and start at once)
            if (locked1 && locked2 && (kb.fKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame ||
                                       kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            {
                StartPressed();
            }
            else
            {
                if (!locked1)
                {
                    if (kb.aKey.wasPressedThisFrame) cursor1 = Step(leftCells, cursor1, Vector2.left);
                    if (kb.dKey.wasPressedThisFrame) cursor1 = Step(leftCells, cursor1, Vector2.right);
                    if (kb.wKey.wasPressedThisFrame) cursor1 = Step(leftCells, cursor1, Vector2.up);
                    if (kb.sKey.wasPressedThisFrame) cursor1 = Step(leftCells, cursor1, Vector2.down);
                    if (kb.fKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Lock(1);
                }
                else if (kb.qKey.wasPressedThisFrame) Unlock(1);

                if (!vsComputer)
                {
                    if (!locked2)
                    {
                        if (kb.leftArrowKey.wasPressedThisFrame) cursor2 = Step(rightCells, cursor2, Vector2.left);
                        if (kb.rightArrowKey.wasPressedThisFrame) cursor2 = Step(rightCells, cursor2, Vector2.right);
                        if (kb.upArrowKey.wasPressedThisFrame) cursor2 = Step(rightCells, cursor2, Vector2.up);
                        if (kb.downArrowKey.wasPressedThisFrame) cursor2 = Step(rightCells, cursor2, Vector2.down);
                        if (kb.numpad1Key.wasPressedThisFrame || kb.slashKey.wasPressedThisFrame ||
                            kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Lock(2);
                    }
                    else if (kb.backspaceKey.wasPressedThisFrame) Unlock(2);
                }
            }
        }

        // cursors
        PlaceHighlight(highlight1, P1Color, leftCells[cursor1], locked1, ut);
        bool showP2 = !vsComputer || locked1;
        highlight2.gameObject.SetActive(showP2);
        if (showP2) PlaceHighlight(highlight2, P2Color, rightCells[cursor2], locked2, ut);

        // big portraits
        ShowBig(bigPortrait1, bigName1, locked1 ? chosen1 : leftCells[cursor1].fighter, ut, 0f);
        if (vsComputer && !locked1)
        {
            bigPortrait2.sprite = CatSpriteFactory.Get(FighterRoster.All[0]);
            bigPortrait2.color = new Color(0f, 0f, 0f, 0.25f);
            bigName2.text = "CPU";
        }
        else ShowBig(bigPortrait2, bigName2, locked2 ? chosen2 : rightCells[cursor2].fighter, ut, 1.5f);

        // START button
        bool ready = locked1 && locked2;
        float pulse = ready ? 1f + Mathf.Sin(ut * 6f) * 0.04f : 1f;
        startBox.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
        startBox.color = ready ? Color.white : new Color(0.75f, 0.75f, 0.75f);
        startText.color = ready ? Ink : new Color(0f, 0f, 0f, 0.35f);

        if (locked1 && vsComputer && !locked2 && !cpuPicking && !matchStarting) cpuRoutine = StartCoroutine(CpuPick());
    }

    void ShowBig(Image img, TextMeshProUGUI label, int fighter, float ut, float phase)
    {
        if (fighter >= 0)
        {
            FighterDefinition d = FighterRoster.All[fighter];
            img.sprite = CatSpriteFactory.Get(d);
            img.color = Color.white;
            label.text = d.fighterName;
        }
        else
        {
            // random: dark silhouette cycling through the roster
            int i = Mathf.FloorToInt(ut * 8f) % FighterRoster.All.Length;
            img.sprite = CatSpriteFactory.Get(FighterRoster.All[i]);
            img.color = new Color(0f, 0f, 0f, 0.85f);
            label.text = "???";
        }
        float bob = Mathf.Sin(ut * 2.2f + phase) * 6f;
        img.rectTransform.anchoredPosition = new Vector2(0, 60 + bob);
    }

    void PlaceHighlight(Image h, Color baseColor, Cell c, bool locked, float ut)
    {
        h.rectTransform.anchoredPosition = c.rect.anchoredPosition;
        float s = locked ? 1f : 1f + Mathf.Sin(ut * 8f) * 0.04f;
        h.rectTransform.localScale = new Vector3(s, s, 1f);
        h.color = locked ? baseColor : Color.Lerp(baseColor, Color.white, Mathf.PingPong(ut * 3f, 0.5f));
    }

    int FirstFilled(List<Cell> cells, int preferredFighter)
    {
        for (int i = 0; i < cells.Count; i++) if (cells[i].fighter == preferredFighter) return i;
        for (int i = 0; i < cells.Count; i++) if (cells[i].fighter != -2) return i;
        return 0;
    }

    /// <summary>Moves to the nearest selectable cell in a direction (screen space).</summary>
    int Step(List<Cell> cells, int from, Vector2 dir)
    {
        Vector2 origin = cells[from].rect.anchoredPosition;
        int best = from;
        float bestScore = float.MaxValue;
        for (int i = 0; i < cells.Count; i++)
        {
            if (i == from || cells[i].fighter == -2) continue;
            Vector2 delta = cells[i].rect.anchoredPosition - origin;
            float along = Vector2.Dot(delta, dir);
            if (along <= 1f) continue;
            float across = Mathf.Abs(delta.x * dir.y - delta.y * dir.x);
            float score = along + across * 2f;
            if (score < bestScore) { bestScore = score; best = i; }
        }
        return best;
    }

    void Lock(int player)
    {
        if (matchStarting) return;
        if (player == 1)
        {
            locked1 = true;
            chosen1 = Resolve(leftCells[cursor1].fighter);
        }
        else
        {
            locked2 = true;
            chosen2 = Resolve(rightCells[cursor2].fighter);
        }
    }

    void Unlock(int player)
    {
        if (matchStarting) return;
        if (player == 1)
        {
            locked1 = false;
            if (vsComputer) { StopCpuPick(); locked2 = false; }
        }
        else locked2 = false;
    }

    void StopCpuPick()
    {
        if (cpuRoutine != null) StopCoroutine(cpuRoutine);
        cpuRoutine = null;
        cpuPicking = false;
    }

    static int Resolve(int fighter)
    {
        return fighter >= 0 ? fighter : Random.Range(0, FighterRoster.All.Length);
    }

    void OnCellClicked(Cell c)
    {
        if (matchStarting) return;
        if (!c.rightSide)
        {
            int idx = leftCells.IndexOf(c);
            if (locked1 && idx == cursor1) { Unlock(1); return; }
            if (!locked1) { cursor1 = idx; Lock(1); }
        }
        else if (!vsComputer)
        {
            int idx = rightCells.IndexOf(c);
            if (locked2 && idx == cursor2) { Unlock(2); return; }
            if (!locked2) { cursor2 = idx; Lock(2); }
        }
    }

    void OnCellHovered(Cell c)
    {
        if (matchStarting) return;
        if (!c.rightSide && !locked1) cursor1 = leftCells.IndexOf(c);
        else if (c.rightSide && !vsComputer && !locked2) cursor2 = rightCells.IndexOf(c);
    }

    void ToggleCpu()
    {
        if (matchStarting) return;
        game.ShowCharacterSelect(!vsComputer);
    }

    void StartPressed()
    {
        if (!locked1 || !locked2 || matchStarting) return;
        matchStarting = true;
        StartCoroutine(VsSplash());
    }

    IEnumerator CpuPick()
    {
        cpuPicking = true;
        int steps = 12 + Random.Range(0, 6);
        for (int i = 0; i < steps; i++)
        {
            int next = cursor2;
            for (int guard = 0; guard < rightCells.Count; guard++)
            {
                next = (next + 1) % rightCells.Count;
                if (rightCells[next].fighter != -2) break;
            }
            cursor2 = next;
            yield return new WaitForSecondsRealtime(0.05f + i * 0.015f);
        }
        if (!locked2) Lock(2);
        cpuPicking = false;
        cpuRoutine = null;
    }

    IEnumerator VsSplash()
    {
        FighterDefinition f1 = FighterRoster.All[chosen1];
        FighterDefinition f2 = FighterRoster.All[chosen2];
        yield return new WaitForSecondsRealtime(0.25f);

        selectPanel.SetActive(false);
        vsPanel.SetActive(true);
        vsLeftImage.sprite = CatSpriteFactory.Get(f1);
        vsRightImage.sprite = CatSpriteFactory.Get(f2);
        vsLeftName.text = f1.fighterName.ToUpper();
        vsRightName.text = f2.fighterName.ToUpper() + (vsComputer ? " (CPU)" : "");

        float t = 0f;
        const float duration = 1.8f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float slide = EaseOut(Mathf.Clamp01(t / 0.4f));
            vsLeft.anchoredPosition = new Vector2(Mathf.Lerp(-1400f, -480f, slide), 0);
            vsRight.anchoredPosition = new Vector2(Mathf.Lerp(1400f, 480f, slide), 0);
            float vsP = Mathf.Clamp01((t - 0.35f) / 0.25f);
            vsText.localScale = Vector3.one * (vsP <= 0f ? 0f : Mathf.Lerp(3f, 1f, EaseOut(vsP)) + Mathf.Sin(t * 10f) * 0.03f);
            yield return null;
        }
        vsPanel.SetActive(false);
        game.StartMatch(f1, f2);
    }

    // ================================================================== builders: menu

    // The menu is laid out in the coordinates of the concept picture (1065 x 794 px)
    const float ArtW = 1065f, ArtH = 794f;
    static Vector2 Art(float x, float y) { return new Vector2(x - ArtW / 2f, ArtH / 2f - y); }

    void BuildMenu()
    {
        menuPanel = Stretch(NewRect("MainMenu", root)).gameObject;
        Image bg = menuPanel.AddComponent<Image>();
        bg.color = Paper;

        RectTransform art = NewRect("Art", menuPanel.transform);
        Place(art, Vector2.zero, new Vector2(ArtW, ArtH));
        art.localScale = Vector3.one * (1080f / ArtH);

        // Sketch from the concept art (Assets/Resources/Cataclysm/menu_art.png) — replace it with the final picture
        Texture2D sketch = Resources.Load<Texture2D>("Cataclysm/menu_art");
        if (sketch != null)
        {
            Sprite sketchSprite = Sprite.Create(sketch, new Rect(0, 0, sketch.width, sketch.height), new Vector2(0.5f, 0.5f));
            Image sketchImage = NewImage(art, Color.white, sketchSprite);
            sketchImage.raycastTarget = false;
            Stretch(sketchImage.rectTransform);
        }

        // "cataclysm" with the jumping letters from the concept
        TextMeshProUGUI title = NewText(art, "cat<voffset=-0.12em>a</voffset>cl<voffset=0.06em><rotate=-6>y</rotate></voffset>" +
                                             "<voffset=0.42em><rotate=-10>s</rotate></voffset><voffset=0.26em><rotate=-26>m</rotate></voffset>",
                                        132, Ink);
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = -6f;
        title.alignment = TextAlignmentOptions.MidlineLeft;
        titleRect = title.rectTransform;
        titleRect.anchorMin = titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.pivot = new Vector2(0f, 0.5f);
        titleRect.anchoredPosition = Art(50, 118);
        titleRect.sizeDelta = new Vector2(700, 200);

        TextMeshProUGUI tagline = NewText(art, "whiskers, tracksuits, and heavy\nartillery", 18, Ink);
        tagline.fontStyle = FontStyles.Bold;
        tagline.alignment = TextAlignmentOptions.TopLeft;
        tagline.lineSpacing = -8f;
        RectTransform tr = tagline.rectTransform;
        tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
        tr.pivot = new Vector2(0f, 1f);
        tr.anchoredPosition = Art(65, 172);
        tr.sizeDelta = new Vector2(320, 60);

        menuFirstButton = MenuButtonAt(art, "start", Art(250, 309.5f), () => game.ShowCharacterSelect(game.VsComputer));
        MenuButtonAt(art, "dossier", Art(250, 374f), OpenDossier);
        MenuButtonAt(art, "exit", Art(250, 439.5f), QuitGame);
    }

    Button MenuButtonAt(Transform parent, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
    {
        Image img = NewImage(parent, MenuButton, CatSpriteFactory.White);
        img.gameObject.name = "Button_" + label;
        Place(img.rectTransform, pos, new Vector2(326, 49));
        Button b = img.gameObject.AddComponent<Button>();
        ColorBlock cb = b.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.82f, 0.82f, 0.82f);
        cb.selectedColor = new Color(0.82f, 0.82f, 0.82f);
        cb.pressedColor = new Color(0.65f, 0.65f, 0.65f);
        b.colors = cb;
        b.onClick.AddListener(onClick);
        img.gameObject.AddComponent<UIHoverScale>().hoverScale = 1.05f;
        TextMeshProUGUI t = NewText(img.rectTransform, label, 30, Ink);
        Stretch(t.rectTransform);
        return b;
    }

    // ================================================================== builders: dossier

    void BuildDossier()
    {
        dossierPanel = Stretch(NewRect("Dossier", root)).gameObject;
        Image bg = dossierPanel.AddComponent<Image>();
        bg.color = Paper;

        TextMeshProUGUI header = NewText(dossierPanel.transform, "dossier", 96, Ink);
        header.fontStyle = FontStyles.Bold;
        header.alignment = TextAlignmentOptions.MidlineLeft;
        Place(header.rectTransform, new Vector2(-560, 450), new Vector2(760, 120));

        FighterDefinition[] all = FighterRoster.All;
        Vector2[] slots = { new Vector2(-440, 175), new Vector2(440, 175), new Vector2(-440, -170), new Vector2(440, -170) };
        for (int i = 0; i < all.Length && i < slots.Length; i++) BuildDossierEntry(all[i], slots[i]);

        TextMeshProUGUI controls = NewText(dossierPanel.transform,
            "<b>P1</b>   A / D — рух   •   W — стрибок   •   S — блок   •   F — удар   •   G — ULT\n" +
            "<b>P2</b>   ← / → — рух   •   ↑ — стрибок   •   ↓ — блок   •   Num1 або / — удар   •   Num2 або . — ULT\n" +
            "<size=80%>Шкала ULT росте, коли б'єш і коли тебе б'ють. Кожен 3-й удар у комбо — посилений. Блок ріже шкоду вп'ятеро. Esc — пауза.</size>",
            26, new Color(0.15f, 0.15f, 0.15f));
        controls.lineSpacing = 18f;
        Place(controls.rectTransform, new Vector2(0, -420), new Vector2(1800, 140));

        FramedButton(dossierPanel.transform, "back", new Vector2(780, 450), new Vector2(220, 80), CloseDossier);
    }

    void BuildDossierEntry(FighterDefinition d, Vector2 pos)
    {
        Image box = NewImage(dossierPanel.transform, BoxFill, CatSpriteFactory.Frame);
        Place(box.rectTransform, pos, new Vector2(840, 320));
        Transform p = box.transform;

        Image portraitBox = NewImage(p, Color.white, CatSpriteFactory.Frame);
        Place(portraitBox.rectTransform, new Vector2(-275, 0), new Vector2(250, 250));
        Image portrait = NewImage(portraitBox.transform, Color.white, CatSpriteFactory.Get(d));
        portrait.preserveAspect = true;
        Place(portrait.rectTransform, Vector2.zero, new Vector2(220, 220));

        TextMeshProUGUI nameText = NewText(p, d.fighterName, 52, Ink);
        nameText.fontStyle = FontStyles.Bold;
        nameText.alignment = TextAlignmentOptions.MidlineLeft;
        Place(nameText.rectTransform, new Vector2(140, 115), new Vector2(520, 64));

        TextMeshProUGUI titleText = NewText(p, d.title, 26, new Color(0.3f, 0.3f, 0.3f));
        titleText.fontStyle = FontStyles.Italic;
        titleText.alignment = TextAlignmentOptions.MidlineLeft;
        Place(titleText.rectTransform, new Vector2(140, 72), new Vector2(520, 36));

        TextMeshProUGUI desc = NewText(p, d.description, 21, new Color(0.15f, 0.15f, 0.15f));
        desc.alignment = TextAlignmentOptions.TopLeft;
        desc.textWrappingMode = TextWrappingModes.Normal;
        Place(desc.rectTransform, new Vector2(140, 10), new Vector2(520, 72));

        string[] labels = { "HP", "сила", "швидкість", "стрибок" };
        float[] values = { d.HealthStat, d.PowerStat, d.SpeedStat, d.JumpStat };
        for (int s = 0; s < labels.Length; s++)
        {
            float x = s % 2 == 0 ? -110 : 150;
            float y = s < 2 ? -70 : -115;
            TextMeshProUGUI l = NewText(p, labels[s], 20, Ink);
            l.alignment = TextAlignmentOptions.MidlineLeft;
            Place(l.rectTransform, new Vector2(x + 50, y), new Vector2(110, 30));
            StatBar(p, new Vector2(x + 180, y), 130f, values[s], s == 0 ? new Color(0.2f, 0.65f, 0.3f) : UltRed);
        }
    }

    void StatBar(Transform parent, Vector2 center, float width, float value, Color color)
    {
        Image bg = NewImage(parent, new Color(0.75f, 0.75f, 0.75f), CatSpriteFactory.Frame);
        Place(bg.rectTransform, center, new Vector2(width, 20));
        Image fill = NewImage(bg.transform, color, CatSpriteFactory.White);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = Mathf.Max(0.08f, value);
        Place(fill.rectTransform, Vector2.zero, new Vector2(width - 8, 12));
    }

    void OpenDossier()
    {
        menuPanel.SetActive(false);
        dossierPanel.SetActive(true);
        Select(dossierPanel.GetComponentInChildren<Button>());
    }

    void CloseDossier()
    {
        dossierPanel.SetActive(false);
        menuPanel.SetActive(true);
        Select(menuFirstButton);
    }

    // ================================================================== builders: select

    void BuildSelect()
    {
        selectPanel = Stretch(NewRect("CharacterSelect", root)).gameObject;
        Image lightSide = selectPanel.AddComponent<Image>();
        lightSide.color = new Color(0.72f, 0.72f, 0.72f);

        // darker right half with a slanted edge, like the concept
        Image darkSide = NewImage(selectPanel.transform, new Color(0.5f, 0.5f, 0.5f), null);
        darkSide.raycastTarget = false;
        RectTransform dr = darkSide.rectTransform;
        dr.anchorMin = dr.anchorMax = new Vector2(0.5f, 0.5f);
        dr.pivot = new Vector2(0f, 0.5f);
        dr.anchoredPosition = new Vector2(60f, 0f);
        dr.sizeDelta = new Vector2(2200f, 2600f);
        dr.localRotation = Quaternion.Euler(0, 0, -11.7f);

        // big portraits
        RectTransform big1 = NewRect("Big1", selectPanel.transform);
        Place(big1, new Vector2(-600, 40), new Vector2(560, 560));
        bigPortrait1 = NewImage(big1, Color.white, null);
        bigPortrait1.preserveAspect = true;
        bigPortrait1.raycastTarget = false;
        Place(bigPortrait1.rectTransform, new Vector2(0, 60), new Vector2(540, 540));

        RectTransform big2 = NewRect("Big2", selectPanel.transform);
        Place(big2, new Vector2(620, 40), new Vector2(560, 560));
        big2.localScale = new Vector3(-1f, 1f, 1f); // face the other player
        bigPortrait2 = NewImage(big2, Color.white, null);
        bigPortrait2.preserveAspect = true;
        bigPortrait2.raycastTarget = false;
        Place(bigPortrait2.rectTransform, new Vector2(0, 60), new Vector2(540, 540));

        bigName1 = ShadowText(selectPanel.transform, "", 72, Color.white, new Vector2(-660, -272), new Vector2(600, 100));
        bigName2 = ShadowText(selectPanel.transform, "", 72, Color.white, new Vector2(690, -272), new Vector2(600, 100));

        // P1 / P2 boxes (the P2 box switches between a second player and the computer)
        Image p1Box = NewImage(selectPanel.transform, BoxFill, CatSpriteFactory.Frame);
        Place(p1Box.rectTransform, new Vector2(-680, -410), new Vector2(270, 100));
        TextMeshProUGUI p1Text = NewText(p1Box.transform, "P 1", 60, Ink);
        Stretch(p1Text.rectTransform);

        Button p2Button = FramedButton(selectPanel.transform, "P 2", new Vector2(700, -410), new Vector2(270, 100), ToggleCpu, 60);
        p2BoxText = p2Button.GetComponentInChildren<TextMeshProUGUI>();
        TextMeshProUGUI p2Hint = NewText(selectPanel.transform, "клацни: гравець ↔ комп'ютер", 20, new Color(1f, 1f, 1f, 0.8f));
        Place(p2Hint.rectTransform, new Vector2(700, -482), new Vector2(400, 30));

        // SELECT title + timer
        Image titleBox = NewImage(selectPanel.transform, BoxFill, CatSpriteFactory.Frame);
        Place(titleBox.rectTransform, new Vector2(0, 416), new Vector2(560, 84));
        TextMeshProUGUI titleText = NewText(titleBox.transform, "SELECT", 60, Ink);
        titleText.characterSpacing = 30f;
        Stretch(titleText.rectTransform);

        Image timerBox = NewImage(selectPanel.transform, BoxFill, CatSpriteFactory.Frame);
        Place(timerBox.rectTransform, new Vector2(0, 342), new Vector2(200, 46));
        selectTimerText = NewText(timerBox.transform, "30", 34, Ink);
        Stretch(selectTimerText.rectTransform);

        // The cross-shaped grid: left half for P1, mirrored right half for P2.
        // col 1 = outermost column, rows from the top. Fighter: roster index, -1 random, -2 empty slot.
        int[,] layout =
        {
            { 1, 3, 3 },  // Абібас
            { 2, 1, -2 },
            { 2, 2, 0 },  // Тарас
            { 2, 3, 1 },  // Танкіст
            { 2, 4, 2 },  // Щелбан
            { 3, 2, -2 },
            { 3, 3, -1 }, // random
            { 3, 4, -2 },
        };
        float[] rowY = { 0f, 150f, 28f, -94f, -216f };
        for (int side = 0; side < 2; side++)
        {
            bool right = side == 1;
            for (int i = 0; i < layout.GetLength(0); i++)
            {
                int col = layout[i, 0], row = layout[i, 1], fighter = layout[i, 2];
                if (fighter >= FighterRoster.All.Length) fighter = -2;
                float x = 65f + (3 - col) * 130f;
                Cell c = BuildCell(new Vector2(right ? x : -x, rowY[row]), fighter, right);
                if (right) rightCells.Add(c);
                else leftCells.Add(c);
            }
        }

        highlight1 = NewImage(selectPanel.transform, P1Color, OutlineSprite);
        highlight1.raycastTarget = false;
        Place(highlight1.rectTransform, Vector2.zero, new Vector2(146, 138));
        highlight2 = NewImage(selectPanel.transform, P2Color, OutlineSprite);
        highlight2.raycastTarget = false;
        Place(highlight2.rectTransform, Vector2.zero, new Vector2(146, 138));

        // START
        Button start = FramedButton(selectPanel.transform, "START", new Vector2(0, -410), new Vector2(450, 104), StartPressed, 62);
        startBox = start.GetComponent<Image>();
        startText = start.GetComponentInChildren<TextMeshProUGUI>();
        startText.characterSpacing = 12f;

        TextMeshProUGUI hint = NewText(selectPanel.transform,
            "P1: WASD + F  (Q — передумати)     •     P2: стрілки + Num1 або /  (Backspace — передумати)     •     мишка теж працює",
            21, new Color(0f, 0f, 0f, 0.55f));
        Place(hint.rectTransform, new Vector2(0, 280), new Vector2(1800, 34));
    }

    Cell BuildCell(Vector2 pos, int fighter, bool right)
    {
        Cell c = new Cell { fighter = fighter, rightSide = right };
        bool empty = fighter == -2;
        c.box = NewImage(selectPanel.transform, empty ? new Color(0.8f, 0.8f, 0.8f) : BoxFill, CatSpriteFactory.Frame);
        c.rect = c.box.rectTransform;
        Place(c.rect, pos, new Vector2(130, 122));

        if (fighter >= 0)
        {
            c.portrait = NewImage(c.rect, Color.white, CatSpriteFactory.Get(FighterRoster.All[fighter]));
            c.portrait.preserveAspect = true;
            c.portrait.raycastTarget = false;
            Place(c.portrait.rectTransform, Vector2.zero, new Vector2(110, 104));
            if (right) c.portrait.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
        }
        else if (fighter == -1)
        {
            TextMeshProUGUI q = NewText(c.rect, "?", 90, Ink);
            q.fontStyle = FontStyles.Bold;
            Stretch(q.rectTransform);
        }

        if (!empty)
        {
            Button b = c.box.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => OnCellClicked(c));
            c.box.gameObject.AddComponent<PointerEnterRelay>().onEnter = () => OnCellHovered(c);
        }
        return c;
    }

    // ================================================================== builders: vs, hud, pause, victory

    void BuildVs()
    {
        vsPanel = Stretch(NewRect("VsSplash", root)).gameObject;
        Image dim = vsPanel.AddComponent<Image>();
        dim.color = new Color(0.1f, 0.1f, 0.1f, 0.97f);

        Image band = NewImage(vsPanel.transform, new Color(1f, 1f, 1f, 0.07f), null);
        Place(band.rectTransform, Vector2.zero, new Vector2(2400, 420));
        band.rectTransform.localRotation = Quaternion.Euler(0, 0, 6f);

        vsLeft = NewRect("Left", vsPanel.transform);
        Place(vsLeft, new Vector2(-480, 0), new Vector2(600, 600));
        vsLeftImage = NewImage(vsLeft, Color.white, null);
        vsLeftImage.preserveAspect = true;
        Place(vsLeftImage.rectTransform, new Vector2(0, 40), new Vector2(460, 460));
        vsLeftName = NewText(vsLeft, "", 72, Color.white);
        vsLeftName.fontStyle = FontStyles.Bold;
        Place(vsLeftName.rectTransform, new Vector2(0, -230), new Vector2(700, 90));

        vsRight = NewRect("Right", vsPanel.transform);
        Place(vsRight, new Vector2(480, 0), new Vector2(600, 600));
        vsRightImage = NewImage(vsRight, Color.white, null);
        vsRightImage.preserveAspect = true;
        Place(vsRightImage.rectTransform, new Vector2(0, 40), new Vector2(460, 460));
        vsRightImage.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
        vsRightName = NewText(vsRight, "", 72, Color.white);
        vsRightName.fontStyle = FontStyles.Bold;
        Place(vsRightName.rectTransform, new Vector2(0, -230), new Vector2(700, 90));

        TextMeshProUGUI vs = ShadowText(vsPanel.transform, "VS", 220, UltRed, Vector2.zero, new Vector2(500, 260));
        vs.fontStyle = FontStyles.Bold | FontStyles.Italic;
        vsText = vs.transform.parent as RectTransform;
    }

    void BuildHud()
    {
        hudPanel = Stretch(NewRect("HUD", root)).gameObject;
        Transform p = hudPanel.transform;

        // Frames drawn by the team (Assets/Resources/Cataclysm/UI). Without them the plain black frames are used.
        Sprite portraitFrame = LoadUISprite("frame_portrait", new Vector4(22, 22, 22, 22));
        Sprite timerFrame = LoadUISprite("frame_timer", new Vector4(22, 22, 22, 22));
        Sprite hpFrame = LoadUISprite("bar_hp", new Vector4(20, 16, 20, 16));
        Sprite ultFrame = LoadUISprite("bar_ult", new Vector4(20, 16, 20, 16));

        // portraits + names
        hudPortrait1 = HudPortrait(p, new Vector2(-765, 392), false, portraitFrame);
        hudPortrait2 = HudPortrait(p, new Vector2(775, 392), true, portraitFrame);
        hudName1 = ShadowText(p, "", 34, new Color(0.92f, 0.92f, 0.92f), new Vector2(-775, 308), new Vector2(400, 50));
        hudName2 = ShadowText(p, "", 34, new Color(0.92f, 0.92f, 0.92f), new Vector2(785, 308), new Vector2(400, 50));

        // health bars (handed to PlayerHealth.healthBar in Init)
        Color green = new Color(0f, 0.475f, 0.06f);
        hp1 = HudBar(p, new Vector2(-405, 388), new Vector2(560, 64), true, CatSpriteFactory.White, green, hpFrame);
        hp2 = HudBar(p, new Vector2(415, 388), new Vector2(560, 64), false, CatSpriteFactory.White, green, hpFrame);
        hp1.fillAmount = 1f;
        hp2.fillAmount = 1f;

        // timer box
        Image timerBox = NewImage(p, Color.white, timerFrame != null ? timerFrame : CatSpriteFactory.Frame);
        Place(timerBox.rectTransform, new Vector2(5, 386), new Vector2(205, 140));
        if (timerFrame != null) timerBox.pixelsPerUnitMultiplier = 1.15f;
        timerText = NewText(timerBox.transform, "90", 100, TimerRed);
        Stretch(timerText.rectTransform);

        int rounds = Mathf.Max(1, game.roundsToWin);
        for (int i = 0; i < rounds; i++)
        {
            pips1.Add(Pip(p, new Vector2(-28 - i * 36, 296)));
            pips2.Add(Pip(p, new Vector2(38 + i * 36, 296)));
        }

        // ULT bars
        ultLabel1 = ShadowText(p, "ULT", 40, new Color(0.9f, 0.9f, 0.9f), new Vector2(-640, -330), new Vector2(420, 60));
        ultLabel1.alignment = TextAlignmentOptions.MidlineLeft;
        ultLabel2 = ShadowText(p, "ULT", 40, new Color(0.9f, 0.9f, 0.9f), new Vector2(650, -330), new Vector2(420, 60));
        ultLabel2.alignment = TextAlignmentOptions.MidlineRight;
        ult1 = HudBar(p, new Vector2(-592, -396), new Vector2(520, 70), true, UltSprite, Color.white, ultFrame);
        ult2 = HudBar(p, new Vector2(603, -396), new Vector2(520, 70), false, UltSprite, Color.white, ultFrame);
        ult1.fillAmount = 0f;
        ult2.fillAmount = 0f;

        TextMeshProUGUI hint = NewText(p, "Esc — пауза", 22, new Color(1f, 1f, 1f, 0.35f));
        Place(hint.rectTransform, new Vector2(0, -510), new Vector2(400, 40));

        announceText = ShadowText(p, "", 170, Color.white, new Vector2(0, 70), new Vector2(1800, 220));
        announceText.fontStyle = FontStyles.Bold;
        announceSub = ShadowText(p, "", 54, Color.white, new Vector2(0, -70), new Vector2(1600, 80));
    }

    Image HudPortrait(Transform p, Vector2 pos, bool mirrored, Sprite frame)
    {
        Image box = NewImage(p, Color.white, frame != null ? frame : CatSpriteFactory.Frame);
        Image img;
        if (frame != null)
        {
            Place(box.rectTransform, pos, new Vector2(132, 132));
            box.pixelsPerUnitMultiplier = 156f / 132f;
            img = NewImage(box.transform, Color.white, null);
            Place(img.rectTransform, new Vector2(0, -2), new Vector2(104, 104));
        }
        else
        {
            Place(box.rectTransform, pos, new Vector2(160, 112));
            img = NewImage(box.transform, Color.white, null);
            Place(img.rectTransform, Vector2.zero, new Vector2(140, 100));
        }
        img.preserveAspect = true;
        if (mirrored) img.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
        return img;
    }

    Image HudBar(Transform p, Vector2 pos, Vector2 size, bool leftOrigin, Sprite fillSprite, Color fillColor, Sprite frame)
    {
        Image bg = NewImage(p, frame != null ? Color.white : new Color(0.82f, 0.82f, 0.82f), frame != null ? frame : CatSpriteFactory.Frame);
        Place(bg.rectTransform, pos, size);
        float inset = 5f;
        if (frame != null)
        {
            // scale the drawn border to the bar height; the painted border is ~10 px of the picture
            float k = frame.rect.height / size.y;
            bg.pixelsPerUnitMultiplier = k;
            inset = Mathf.Ceil(10f / k);
        }
        Image fill = NewImage(bg.transform, fillColor, fillSprite);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = leftOrigin ? (int)Image.OriginHorizontal.Left : (int)Image.OriginHorizontal.Right;
        Place(fill.rectTransform, Vector2.zero, size - new Vector2(inset * 2f, inset * 2f));
        return fill;
    }

    /// <summary>Loads a 9-sliced UI picture from Assets/Resources/Cataclysm/UI. Border = left, bottom, right, top in pixels.</summary>
    static Sprite LoadUISprite(string name, Vector4 border)
    {
        Texture2D tex = Resources.Load<Texture2D>("Cataclysm/UI/" + name);
        if (tex == null) return null;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, border);
    }

    Image Pip(Transform p, Vector2 pos)
    {
        Image ring = NewImage(p, Ink, CatSpriteFactory.Circle);
        Place(ring.rectTransform, pos, new Vector2(30, 30));
        Image dot = NewImage(ring.transform, Color.white, CatSpriteFactory.Circle);
        Place(dot.rectTransform, Vector2.zero, new Vector2(22, 22));
        return dot;
    }

    void BuildPause()
    {
        pausePanel = Stretch(NewRect("Pause", root)).gameObject;
        Image dim = pausePanel.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.65f);

        Image box = NewImage(pausePanel.transform, BoxFill, CatSpriteFactory.Frame);
        Place(box.rectTransform, new Vector2(0, -20), new Vector2(620, 560));

        TextMeshProUGUI header = NewText(pausePanel.transform, "PAUSE", 96, Ink);
        header.fontStyle = FontStyles.Bold;
        header.characterSpacing = 20f;
        Place(header.rectTransform, new Vector2(0, 170), new Vector2(600, 120));

        pauseFirstButton = FramedButton(pausePanel.transform, "resume", new Vector2(0, 30), new Vector2(440, 90), () => game.SetPaused(false));
        FramedButton(pausePanel.transform, "restart", new Vector2(0, -85), new Vector2(440, 90), () => { game.SetPaused(false); game.Rematch(); });
        FramedButton(pausePanel.transform, "menu", new Vector2(0, -200), new Vector2(440, 90), () => game.ShowMainMenu());
    }

    void BuildVictory()
    {
        victoryPanel = Stretch(NewRect("Victory", root)).gameObject;

        Image topShade = NewImage(victoryPanel.transform, new Color(0f, 0f, 0f, 0.55f), null);
        topShade.rectTransform.anchorMin = new Vector2(0, 1);
        topShade.rectTransform.anchorMax = new Vector2(1, 1);
        topShade.rectTransform.pivot = new Vector2(0.5f, 1f);
        topShade.rectTransform.sizeDelta = new Vector2(0, 420);
        topShade.rectTransform.anchoredPosition = Vector2.zero;

        Image bottomShade = NewImage(victoryPanel.transform, new Color(0f, 0f, 0f, 0.55f), null);
        bottomShade.rectTransform.anchorMin = new Vector2(0, 0);
        bottomShade.rectTransform.anchorMax = new Vector2(1, 0);
        bottomShade.rectTransform.pivot = new Vector2(0.5f, 0f);
        bottomShade.rectTransform.sizeDelta = new Vector2(0, 190);
        bottomShade.rectTransform.anchoredPosition = Vector2.zero;

        RectTransform confettiLayer = Stretch(NewRect("Confetti", victoryPanel.transform));
        Color[] palette =
        {
            UltRed, Color.white, new Color(0.75f, 0.75f, 0.75f), new Color(0.15f, 0.15f, 0.15f),
            new Color(0.96f, 0.78f, 0.74f), new Color(0.2f, 0.65f, 0.3f)
        };
        for (int i = 0; i < 140; i++)
        {
            Image img = NewImage(confettiLayer, palette[i % palette.Length], CatSpriteFactory.White);
            img.raycastTarget = false;
            bool round = i % 4 == 0;
            if (round) img.sprite = CatSpriteFactory.Circle;
            Place(img.rectTransform, Vector2.zero, round ? new Vector2(16, 16) : new Vector2(Random.Range(10f, 16f), Random.Range(18f, 28f)));
            confetti.Add(new Confetti
            {
                rect = img.rectTransform,
                velocity = new Vector2(Random.Range(-30f, 30f), -Random.Range(220f, 420f)),
                spin = Random.Range(-300f, 300f),
                sway = Random.Range(1.5f, 4f),
                phase = Random.Range(0f, 6.28f)
            });
        }

        victoryTitle = ShadowText(victoryPanel.transform, "WINNER!", 150, Color.white, new Vector2(0, 400), new Vector2(1600, 180));
        victoryTitle.fontStyle = FontStyles.Bold;
        victoryTitle.characterSpacing = 10f;

        victoryName = NewText(victoryPanel.transform, "", 70, Color.white);
        victoryName.fontStyle = FontStyles.Bold;
        Place(victoryName.rectTransform, new Vector2(0, 265), new Vector2(1600, 90));

        victoryQuote = NewText(victoryPanel.transform, "", 38, new Color(1f, 1f, 1f, 0.9f));
        victoryQuote.fontStyle = FontStyles.Italic;
        Place(victoryQuote.rectTransform, new Vector2(0, 195), new Vector2(1600, 60));

        victoryScore = NewText(victoryPanel.transform, "", 32, new Color(1f, 1f, 1f, 0.75f));
        Place(victoryScore.rectTransform, new Vector2(0, 145), new Vector2(800, 50));

        RectTransform buttons = Stretch(NewRect("Buttons", victoryPanel.transform));
        victoryButtons = buttons.gameObject.AddComponent<CanvasGroup>();
        victoryFirstButton = FramedButton(buttons, "rematch", new Vector2(-430, -445), new Vector2(380, 92), () => game.Rematch());
        FramedButton(buttons, "select", new Vector2(0, -445), new Vector2(380, 92), () => game.ShowCharacterSelect());
        FramedButton(buttons, "menu", new Vector2(430, -445), new Vector2(380, 92), () => game.ShowMainMenu());
    }

    static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ================================================================== helpers

    static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x) * (1f - x); }

    /// <summary>Thick white border with a transparent middle, 9-sliced. Tinted per player.</summary>
    static Sprite OutlineSprite
    {
        get
        {
            if (outlineSprite != null) return outlineSprite;
            const int size = 32, b = 8;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool border = x < b || y < b || x >= size - b || y >= size - b;
                    tex.SetPixel(x, y, border ? Color.white : new Color(1f, 1f, 1f, 0f));
                }
            tex.Apply();
            outlineSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            return outlineSprite;
        }
    }

    /// <summary>Red fabric-like folds for the ULT bars.</summary>
    static Sprite UltSprite
    {
        get
        {
            if (ultSprite != null) return ultSprite;
            const int w = 128, h = 16;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fold = 0.5f + 0.5f * Mathf.Sin(x * 0.9f);
                    Color c = Color.Lerp(new Color(0.55f, 0.04f, 0.08f), UltRed, fold);
                    if (y == 0 || y == h - 1) c *= 0.8f;
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            ultSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            return ultSprite;
        }
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    static RectTransform Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return rt;
    }

    static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static Image NewImage(Transform parent, Color color, Sprite sprite)
    {
        RectTransform rt = NewRect("Image", parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
        return img;
    }

    static TextMeshProUGUI NewText(Transform parent, string text, float size, Color color)
    {
        RectTransform rt = NewRect("Text", parent);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null) t.font = TMP_Settings.defaultFontAsset;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    /// <summary>Text with a drop shadow. Returns the front text; its parent is the holder.</summary>
    static TextMeshProUGUI ShadowText(Transform parent, string text, float size, Color color, Vector2 pos, Vector2 box)
    {
        RectTransform holder = NewRect("ShadowText", parent);
        Place(holder, pos, box);
        TextMeshProUGUI shadow = NewText(holder, text, size, new Color(0f, 0f, 0f, 0.7f));
        Stretch(shadow.rectTransform);
        shadow.rectTransform.anchoredPosition = new Vector2(5, -5);
        TextMeshProUGUI front = NewText(holder, text, size, color);
        Stretch(front.rectTransform);
        front.gameObject.AddComponent<ShadowSync>().shadow = shadow;
        return front;
    }

    /// <summary>Light box with a black border and a black label — the button style from the concept.</summary>
    Button FramedButton(Transform parent, string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, float fontSize = 40f)
    {
        Image img = NewImage(parent, BoxFill, CatSpriteFactory.Frame);
        img.gameObject.name = "Button_" + label;
        Place(img.rectTransform, pos, size);
        Button b = img.gameObject.AddComponent<Button>();
        ColorBlock cb = b.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.85f, 0.85f, 0.85f);
        cb.selectedColor = new Color(0.85f, 0.85f, 0.85f);
        cb.pressedColor = new Color(0.7f, 0.7f, 0.7f);
        b.colors = cb;
        b.onClick.AddListener(onClick);
        img.gameObject.AddComponent<UIHoverScale>().hoverScale = 1.05f;

        TextMeshProUGUI t = NewText(img.rectTransform, label, fontSize, Ink);
        Stretch(t.rectTransform);
        return b;
    }
}

/// <summary>Keeps a drop-shadow text in sync with its front text.</summary>
public class ShadowSync : MonoBehaviour
{
    public TextMeshProUGUI shadow;
    TextMeshProUGUI front;

    void Awake() { front = GetComponent<TextMeshProUGUI>(); }

    void LateUpdate()
    {
        if (shadow == null || front == null) return;
        if (shadow.text != front.text) shadow.text = front.text;
        shadow.fontStyle = front.fontStyle;
        shadow.alignment = front.alignment;
        shadow.characterSpacing = front.characterSpacing;
        shadow.alpha = front.alpha * 0.7f;
        shadow.rectTransform.localScale = front.rectTransform.localScale;
        shadow.rectTransform.localRotation = front.rectTransform.localRotation;
    }
}

/// <summary>Calls back when the mouse moves over a UI element.</summary>
public class PointerEnterRelay : MonoBehaviour, IPointerEnterHandler
{
    public System.Action onEnter;
    public void OnPointerEnter(PointerEventData eventData) { onEnter?.Invoke(); }
}
