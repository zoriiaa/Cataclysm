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
    GameObject menuPanel, dossierPanel, selectPanel, vsPanel, hudPanel, pausePanel, victoryPanel, ultPanel;
    Image ultImage, ultFlash;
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
    // left 2 x 2 of the drawn grid is P1's, right 2 x 2 is P2's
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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        outlineSprite = ultSprite = null;
        uiArt.Clear();
    }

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
        // parts that move every frame get their own canvas: only they are rebuilt, not the whole UI
        hudPanel.AddComponent<Canvas>();
        popupLayer.gameObject.AddComponent<Canvas>();
        BuildVictory();
        BuildMenu();
        BuildDossier();
        BuildSelect();
        BuildVs();
        BuildPause();
        BuildUltCutIn();

        // The old health bar canvases from the scene are replaced by the new HUD bars
        foreach (PlayerHealth h in new[] { game.player1, game.player2 })
        {
            if (h == null || h.healthBar == null) continue;
            Canvas c = h.healthBar.canvas;
            if (c != null) c.rootCanvas.enabled = false;
        }
        if (game.player1 != null) game.player1.healthBar = hp1;
        if (game.player2 != null) game.player2.healthBar = hp2;

        // the pixel font is already chunky: no fake bold
        if (GameFont.IsPixel)
            foreach (TextMeshProUGUI t in root.GetComponentsInChildren<TextMeshProUGUI>(true))
                t.fontStyle &= ~FontStyles.Bold;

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
        if (ultPanel != null) ultPanel.SetActive(false);
        ClearPopups();
        Select(null);
    }

    // Nothing is pre-selected (a pre-selected button stays "hovered" and doesn't animate for the mouse).
    // The first arrow / Tab press selects this button, so the keyboard still works.
    Button keyboardFirst;

    void Select(Button b)
    {
        keyboardFirst = b;
        EventSystem es = EventSystem.current;
        if (es == null) return;
        es.SetSelectedGameObject(null);
    }

    void SelectOnKeyboard()
    {
        if (keyboardFirst == null || !keyboardFirst.isActiveAndEnabled) return;
        EventSystem es = EventSystem.current;
        Keyboard kb = Keyboard.current;
        if (es == null || kb == null || es.currentSelectedGameObject != null) return;
        if (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)
            es.SetSelectedGameObject(keyboardFirst.gameObject);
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
        cursor1 = FirstFilled(leftCells, 0);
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
        hudPortrait1.sprite = CatSpriteFactory.Portrait(game.Fighter1);
        hudPortrait2.sprite = CatSpriteFactory.Portrait(game.Fighter2);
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
        if (!GameFont.IsPixel) t.fontStyle = FontStyles.Bold;
        t.rectTransform.sizeDelta = new Vector2(500, 100);
        t.rectTransform.position = cam.WorldToScreenPoint(worldPos);
        TextMeshProUGUI shadow = NewText(t.rectTransform, text, size, new Color(0, 0, 0, 0.7f));
        shadow.fontStyle = t.fontStyle;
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
        SelectOnKeyboard();

        if (menuPanel.activeSelf && titleRect != null)
            titleRect.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(ut * 1.1f) * 1.2f);

        if (hudPanel.activeSelf) UpdateHud(ut);
        if (selectPanel.activeSelf) UpdateSelect(ut);
        if (victoryPanel.activeSelf) UpdateVictory(ut);
    }

    int shownSeconds = -1;

    void UpdateHud(float ut)
    {
        int seconds = Mathf.CeilToInt(game.TimeLeft);
        if (seconds != shownSeconds)
        {
            shownSeconds = seconds;
            timerText.text = NumberText(seconds);
        }
        bool hurry = seconds <= 10 && game.CurrentState == GameController.State.Fighting;
        SetColor(timerText, hurry ? Color.Lerp(TimerRed, Color.red, Mathf.PingPong(ut * 3f, 1f)) : TimerRed);

        UpdateUlt(ult1, ultLabel1, game.P1.combat, "ULT [G]!", ut);
        UpdateUlt(ult2, ultLabel2, game.P2.combat, game.VsComputer ? "ULT!" : "ULT [Num2]!", ut);
    }

    void UpdateUlt(Image fill, TextMeshProUGUI label, PlayerCombat combat, string readyText, float ut)
    {
        float target = combat.SpecialFill;
        if (!Mathf.Approximately(fill.fillAmount, target))
            fill.fillAmount = Mathf.MoveTowards(fill.fillAmount, target, Time.unscaledDeltaTime * 2f);
        if (combat.SpecialReady)
        {
            fill.color = Color.Lerp(Color.white, new Color(1f, 0.7f, 0.7f), Mathf.PingPong(ut * 4f, 1f));
            if (!ReferenceEquals(label.text, readyText)) label.text = readyText;
        }
        else
        {
            if (fill.color != Color.white) fill.color = Color.white;
            if (!ReferenceEquals(label.text, "ULT")) label.text = "ULT";
        }
    }

    static readonly string[] numbers = BuildNumbers();
    static string[] BuildNumbers()
    {
        string[] n = new string[100];
        for (int i = 0; i < n.Length; i++) n[i] = i.ToString();
        return n;
    }
    static string NumberText(int n) { return n >= 0 && n < numbers.Length ? numbers[n] : n.ToString(); }

    static void SetColor(TMP_Text t, Color c)
    {
        if (t.color != c) t.color = c;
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
        string timerString = NumberText(Mathf.CeilToInt(selectTimer));
        if (!ReferenceEquals(selectTimerText.text, timerString)) selectTimerText.text = timerString;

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
        Vector3 labelScale = new Vector3(pulse, pulse, 1f);
        if (startText.rectTransform.localScale != labelScale) startText.rectTransform.localScale = labelScale;
        bool artButton = startBox.sprite != null && startBox.sprite != CatSpriteFactory.Frame;
        Color on = artButton ? ButtonText : Ink;
        startText.color = ready ? on : new Color(on.r, on.g, on.b, 0.35f);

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

    // Left cells belong to P1, right cells to P2 (not clickable when P2 is the computer)
    void OnCellClicked(Cell c)
    {
        if (matchStarting) return;
        if (!c.rightSide)
        {
            int idx = leftCells.IndexOf(c);
            if (locked1 && idx == cursor1) { Unlock(1); return; } // click again to un-pick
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

    /// <summary>Full-screen pixel-art background from Assets/Resources/Cataclysm/Backgrounds (480 x 270, drawn at 4x).</summary>
    static Image FullScreenArt(Transform parent, string name)
    {
        Texture2D tex = Resources.Load<Texture2D>("Cataclysm/Backgrounds/" + name);
        if (tex == null) return null;
        tex.filterMode = FilterMode.Point;
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        Image img = NewImage(parent, Color.white, sprite);
        img.raycastTarget = false;
        Place(img.rectTransform, Vector2.zero, new Vector2(1920, 1080));
        return img;
    }

    void BuildMenu()
    {
        menuPanel = Stretch(NewRect("MainMenu", root)).gameObject;
        Image bg = menuPanel.AddComponent<Image>();
        bg.color = new Color(0.36f, 0.36f, 0.4f); // fills the sides on screens wider than 16:9
        FullScreenArt(menuPanel.transform, "mainmenubg");

        // "cataclysm" with the jumping letters, top left over the sky
        TextMeshProUGUI title = NewText(menuPanel.transform, "cat<voffset=-0.12em>a</voffset>cl<voffset=0.06em><rotate=-6>y</rotate></voffset>" +
                                             "<voffset=0.42em><rotate=-10>s</rotate></voffset><voffset=0.26em><rotate=-26>m</rotate></voffset>",
                                        106, Ink);
        title.characterSpacing = -4f;
        title.alignment = TextAlignmentOptions.MidlineLeft;
        titleRect = title.rectTransform;
        titleRect.anchorMin = titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.pivot = new Vector2(0f, 0.5f);
        titleRect.anchoredPosition = new Vector2(-900, 430);
        titleRect.sizeDelta = new Vector2(700, 160);

        TextMeshProUGUI tagline = NewText(menuPanel.transform, "whiskers, tracksuits, and heavy artillery", 24, Ink);
        tagline.alignment = TextAlignmentOptions.TopLeft;
        RectTransform tr = tagline.rectTransform;
        tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
        tr.pivot = new Vector2(0f, 1f);
        tr.anchoredPosition = new Vector2(-896, 352);
        tr.sizeDelta = new Vector2(800, 40);

        // bigger buttons, away from the edge; they overlap the tank cat's helmet a little on purpose
        menuFirstButton = MenuButtonAt(menuPanel.transform, "start", new Vector2(-620, 225), () => game.ShowCharacterSelect(game.VsComputer));
        MenuButtonAt(menuPanel.transform, "dossier", new Vector2(-620, 130), OpenDossier);
        MenuButtonAt(menuPanel.transform, "exit", new Vector2(-620, 35), QuitGame);
    }

    Button MenuButtonAt(Transform parent, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
    {
        Button art = ArtButton(parent, label, pos, new Vector2(432, 72), onClick, 42f);
        if (art != null) return art;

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
        Image portrait = NewImage(portraitBox.transform, Color.white, CatSpriteFactory.Portrait(d));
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
        Image sideFill = selectPanel.AddComponent<Image>();
        sideFill.color = new Color(0.22f, 0.18f, 0.17f); // fills the sides on screens wider than 16:9
        bool drawnBackground = FullScreenArt(selectPanel.transform, "pickmenu") != null;
        if (!drawnBackground) sideFill.color = new Color(0.72f, 0.72f, 0.72f);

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
        // back to the main menu
        FramedButton(selectPanel.transform, "back", new Vector2(-790, 460), new Vector2(240, 72), () => { if (!matchStarting) game.ShowMainMenu(); }, 40);

        // "P 1" plate in the same drawn style as the P 2 button, but it does nothing
        Plate(selectPanel.transform, "P 1", new Vector2(-680, -410), new Vector2(270, 100), 60);

        Button p2Button = FramedButton(selectPanel.transform, "P 2", new Vector2(700, -410), new Vector2(270, 100), ToggleCpu, 60);
        p2BoxText = p2Button.GetComponentInChildren<TextMeshProUGUI>();
        // "SELECT" on a brown plate like the buttons, the timer under it in big pixel digits
        TextMeshProUGUI selectTitle = Plate(selectPanel.transform, "SELECT", new Vector2(0, 450), new Vector2(480, 96), 60);
        selectTitle.characterSpacing = 8f;
        selectTimerText = ShadowText(selectPanel.transform, "30", 130, TimerRed, new Vector2(0, 335), new Vector2(300, 120));

        // The 4 x 2 grid drawn on pickmenu.png (cells 40 x 40 px of the picture = 160 x 160 on screen).
        // Left 2 x 2 = P1's cats, right 2 x 2 = P2's cats. Fighter: roster index (-2 = no fighter).
        float[] colX = { -274f, -104f, 64f, 234f };
        float[] rowY = { -46f, -218f };
        int[,] half =
        {
            { 0, 1 }, // Тарас,  Танкіст
            { 2, 3 }, // Щелбан, Абібас
        };
        for (int side = 0; side < 2; side++)
            for (int row = 0; row < 2; row++)
                for (int col = 0; col < 2; col++)
                {
                    bool right = side == 1;
                    int fighter = half[row, col];
                    if (fighter >= FighterRoster.All.Length) fighter = -2;
                    Cell c = BuildCell(new Vector2(colX[side * 2 + col], rowY[row]), fighter, !drawnBackground, right);
                    if (right) rightCells.Add(c);
                    else leftCells.Add(c);
                }

        highlight1 = NewImage(selectPanel.transform, P1Color, OutlineSprite);
        highlight1.raycastTarget = false;
        Place(highlight1.rectTransform, Vector2.zero, new Vector2(176, 176));
        highlight2 = NewImage(selectPanel.transform, P2Color, OutlineSprite);
        highlight2.raycastTarget = false;
        Place(highlight2.rectTransform, Vector2.zero, new Vector2(176, 176));

        // START
        Button start = FramedButton(selectPanel.transform, "START", new Vector2(0, -410), new Vector2(450, 104), StartPressed, 62);
        startBox = start.GetComponent<Image>();
        startText = start.GetComponentInChildren<TextMeshProUGUI>();
        startText.characterSpacing = 6f;

    }

    Cell BuildCell(Vector2 pos, int fighter, bool drawBox, bool right)
    {
        Cell c = new Cell { fighter = fighter, rightSide = right };
        bool empty = fighter == -2;
        // the cells are drawn on the background; without it, plain boxes are drawn instead
        c.box = drawBox
            ? NewImage(selectPanel.transform, empty ? new Color(0.8f, 0.8f, 0.8f) : BoxFill, CatSpriteFactory.Frame)
            : NewImage(selectPanel.transform, new Color(1f, 1f, 1f, 0f), null); // invisible, only catches clicks
        c.rect = c.box.rectTransform;
        Place(c.rect, pos, new Vector2(160, 160));

        if (fighter >= 0)
        {
            c.portrait = NewImage(c.rect, Color.white, CatSpriteFactory.Portrait(FighterRoster.All[fighter]));
            c.portrait.preserveAspect = true;
            c.portrait.raycastTarget = false;
            Place(c.portrait.rectTransform, new Vector2(0, 4), new Vector2(150, 150));
            if (right) c.portrait.rectTransform.localScale = new Vector3(-1f, 1f, 1f); // P2's cats face left
        }
        else if (fighter == -1)
        {
            TextMeshProUGUI q = NewText(c.rect, "?", 110, new Color(0.95f, 0.88f, 0.78f));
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
        else c.box.raycastTarget = false;
        return c;
    }

    // ================================================================== ULT cut-in

    void BuildUltCutIn()
    {
        ultPanel = Stretch(NewRect("UltCutIn", root)).gameObject;
        ultPanel.AddComponent<Canvas>();
        Image dim = ultPanel.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.6f);
        ultImage = NewImage(ultPanel.transform, Color.white, null);
        ultImage.raycastTarget = false;
        Place(ultImage.rectTransform, Vector2.zero, new Vector2(1920, 1080));
        ultFlash = NewImage(ultPanel.transform, Color.white, null);
        ultFlash.raycastTarget = false;
        Stretch(ultFlash.rectTransform);
        ultPanel.SetActive(false);
    }

    /// <summary>Shows the full-screen ULT picture. Returns how long it takes (real seconds).</summary>
    public float PlayUltCutIn(Sprite picture)
    {
        const float duration = 1.4f;
        ultImage.sprite = picture;
        ultPanel.SetActive(true);
        StartCoroutine(UltCutInRoutine(duration));
        return duration;
    }

    IEnumerator UltCutInRoutine(float duration)
    {
        RectTransform rt = ultImage.rectTransform;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            // slam in from the left, slow zoom while it holds, fly out to the right
            float x;
            if (t < 0.15f) x = Mathf.Lerp(-1920f, 0f, EaseOut(t / 0.15f));
            else if (t > duration - 0.2f) x = Mathf.Lerp(0f, 1920f, (t - (duration - 0.2f)) / 0.2f);
            else x = 0f;
            Vector2 shake = (t > 0.15f && t < duration - 0.2f) ? new Vector2(Random.Range(-6f, 6f), Random.Range(-6f, 6f)) : Vector2.zero;
            rt.anchoredPosition = new Vector2(x, 0f) + shake;
            float zoom = 1f + Mathf.Clamp01((t - 0.15f) / (duration - 0.35f)) * 0.06f;
            rt.localScale = new Vector3(zoom, zoom, 1f);
            // white flash at the start
            ultFlash.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - t / 0.25f) * 0.9f);
            yield return null;
        }
        ultPanel.SetActive(false);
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

        // Pixel-art frames drawn by the team (Assets/Resources/Cataclysm/UI); plain frames if they are missing
        Sprite portraitFrame = UIArt("border");
        Sprite barFrame = UIArt("healthbar");

        // portraits + names
        hudPortrait1 = HudPortrait(p, new Vector2(-790, 398), false, portraitFrame);
        hudPortrait2 = HudPortrait(p, new Vector2(800, 398), true, portraitFrame);
        // names in the player colours, the same as the shadows under the cats
        hudName1 = ShadowText(p, "", 34, new Color(0.55f, 0.75f, 1f), new Vector2(-790, 310), new Vector2(400, 50));
        hudName2 = ShadowText(p, "", 34, new Color(1f, 0.55f, 0.58f), new Vector2(800, 310), new Vector2(400, 50));

        // health bars (handed to PlayerHealth.healthBar in Init); the drawn bar is 160 x 20, so keep 8 : 1
        Color green = new Color(0f, 0.475f, 0.06f);
        hp1 = HudBar(p, new Vector2(-415, 398), new Vector2(600, 75), true, CatSpriteFactory.White, green, barFrame);
        hp2 = HudBar(p, new Vector2(425, 398), new Vector2(600, 75), false, CatSpriteFactory.White, green, barFrame);
        hp1.fillAmount = 1f;
        hp2.fillAmount = 1f;

        // timer: just the number, no frame
        timerText = ShadowText(p, "90", 150, TimerRed, new Vector2(5, 398), new Vector2(240, 140));

        int rounds = Mathf.Max(1, game.roundsToWin);
        for (int i = 0; i < rounds; i++)
        {
            pips1.Add(Pip(p, new Vector2(-28 - i * 36, 316)));
            pips2.Add(Pip(p, new Vector2(38 + i * 36, 316)));
        }

        // ULT bars (same drawn frame, red fill)
        ultLabel1 = ShadowText(p, "ULT", 40, new Color(0.95f, 0.9f, 0.82f), new Vector2(-630, -352), new Vector2(480, 50));
        ultLabel1.alignment = TextAlignmentOptions.MidlineLeft;
        ultLabel2 = ShadowText(p, "ULT", 40, new Color(0.95f, 0.9f, 0.82f), new Vector2(640, -352), new Vector2(480, 50));
        ultLabel2.alignment = TextAlignmentOptions.MidlineRight;
        ult1 = HudBar(p, new Vector2(-630, -410), new Vector2(480, 60), true, UltSprite, Color.white, barFrame);
        ult2 = HudBar(p, new Vector2(640, -410), new Vector2(480, 60), false, UltSprite, Color.white, barFrame);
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
        RectTransform holder = NewRect("Portrait", p);
        Image img;
        if (frame != null)
        {
            // border.png: 40 x 40 with a 3 px frame -> drawn at 120 x 120 (3x), picture inside the 34 x 34 middle
            Place(holder, pos, new Vector2(120, 120));
            Image box = NewImage(holder, Color.white, frame);
            Stretch(box.rectTransform);
            img = NewImage(holder, Color.white, null);
            Place(img.rectTransform, Vector2.zero, new Vector2(96, 96));
        }
        else
        {
            Place(holder, pos, new Vector2(160, 112));
            Image box = NewImage(holder, Color.white, CatSpriteFactory.Frame);
            Stretch(box.rectTransform);
            img = NewImage(holder, Color.white, null);
            Place(img.rectTransform, Vector2.zero, new Vector2(140, 100));
        }
        img.preserveAspect = true;
        if (mirrored) img.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
        return img;
    }

    /// <summary>Bar with a dark backing, the fill, and the drawn frame on top (its middle is see-through).</summary>
    Image HudBar(Transform p, Vector2 pos, Vector2 size, bool leftOrigin, Sprite fillSprite, Color fillColor, Sprite frame)
    {
        RectTransform holder = NewRect("Bar", p);
        Place(holder, pos, size);

        float inset = 5f;
        if (frame != null)
        {
            float pixel = size.y / frame.rect.height;   // screen pixels per art pixel
            inset = 3f * pixel;                          // the drawn frame is 3 px thick
        }
        else
        {
            Image plain = NewImage(holder, new Color(0.82f, 0.82f, 0.82f), CatSpriteFactory.Frame);
            Stretch(plain.rectTransform);
        }

        Image back = NewImage(holder, new Color(0.17f, 0.13f, 0.12f), CatSpriteFactory.White);
        Place(back.rectTransform, Vector2.zero, size - new Vector2(inset * 2f, inset * 2f));

        Image fill = NewImage(holder, fillColor, fillSprite);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = leftOrigin ? (int)Image.OriginHorizontal.Left : (int)Image.OriginHorizontal.Right;
        Place(fill.rectTransform, Vector2.zero, size - new Vector2(inset * 2f, inset * 2f));

        if (frame != null)
        {
            Image fr = NewImage(holder, Color.white, frame);
            fr.raycastTarget = false;
            Stretch(fr.rectTransform);
        }
        return fill;
    }

    static readonly Dictionary<string, Sprite> uiArt = new Dictionary<string, Sprite>();

    /// <summary>Loads a pixel-art UI picture from Assets/Resources/Cataclysm/UI (null if it is missing).
    /// A non-zero border makes it 9-sliced.</summary>
    static Sprite UIArt(string name, Vector4 border = default)
    {
        string key = name + border;
        if (uiArt.TryGetValue(key, out Sprite cached)) return cached;
        Texture2D tex = Resources.Load<Texture2D>("Cataclysm/UI/" + name);
        Sprite sprite = null;
        if (tex != null)
        {
            tex.filterMode = FilterMode.Point;
            sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, border);
        }
        uiArt[key] = sprite;
        return sprite;
    }

    Image Pip(Transform p, Vector2 pos)
    {
        // pixel-art dot with a black outline (11 x 11 px drawn at 3x); the colour tints only the middle
        Image dot = NewImage(p, Color.white, CatSpriteFactory.PixelPip);
        Place(dot.rectTransform, pos, new Vector2(33, 33));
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
        header.characterSpacing = 8f;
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
        confettiLayer.gameObject.AddComponent<Canvas>();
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
            if (round) img.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f); // diamonds instead of circles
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
        victoryTitle.characterSpacing = 4f;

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
        TMP_FontAsset font = GameFont.Get();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = GameFont.IsPixel ? Mathf.Round(size * GameFont.SizeScale) : size;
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

    static readonly Color ButtonText = new Color(1f, 0.93f, 0.82f);

    /// <summary>A label on the drawn button sprite that cannot be pressed (SELECT, P 1). Returns its text.</summary>
    TextMeshProUGUI Plate(Transform parent, string label, Vector2 pos, Vector2 size, float fontSize)
    {
        Button b = FramedButton(parent, label, pos, size, () => { }, fontSize);
        b.transition = Selectable.Transition.None;
        b.interactable = false;
        b.GetComponent<Image>().raycastTarget = false;
        UIHoverScale hover = b.GetComponent<UIHoverScale>();
        if (hover != null) Destroy(hover);
        PressShift shift = b.GetComponent<PressShift>();
        if (shift != null) Destroy(shift);
        return b.GetComponentInChildren<TextMeshProUGUI>();
    }

    /// <summary>
    /// Button from the drawn sprites button_main.png / button_main_pressed.png (120 x 20, 3 px "depth" at the bottom).
    /// Returns null when the pictures are missing.
    /// </summary>
    Button ArtButton(Transform parent, string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, float fontSize)
    {
        Vector4 border = new Vector4(4, 5, 4, 4);
        Sprite normal = UIArt("button_main", border);
        if (normal == null) return null;
        Sprite pressed = UIArt("button_main_pressed", border);

        float pixel = size.y / normal.rect.height; // screen pixels per art pixel
        Image img = NewImage(parent, Color.white, normal);
        img.gameObject.name = "Button_" + label;
        img.pixelsPerUnitMultiplier = 1f / pixel;
        Place(img.rectTransform, pos, size);

        Button b = img.gameObject.AddComponent<Button>();
        if (pressed != null)
        {
            b.transition = Selectable.Transition.SpriteSwap;
            SpriteState st = b.spriteState;
            st.pressedSprite = pressed;
            b.spriteState = st;
        }
        b.onClick.AddListener(onClick);
        img.gameObject.AddComponent<UIHoverScale>().hoverScale = 1.05f;

        TextMeshProUGUI t = NewText(img.rectTransform, label, fontSize, ButtonText);
        Stretch(t.rectTransform);
        // sit the label on the top face of the button (the bottom 3 px are its side)
        t.rectTransform.offsetMin = new Vector2(0f, 3f * pixel);
        PressShift ps = img.gameObject.AddComponent<PressShift>();
        ps.label = t.rectTransform;
        ps.shift = 3f * pixel;
        return b;
    }

    /// <summary>Light box with a black border and a black label — the button style from the concept.</summary>
    Button FramedButton(Transform parent, string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, float fontSize = 40f)
    {
        Button art = ArtButton(parent, label, pos, size, onClick, fontSize);
        if (art != null) return art;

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

/// <summary>Moves a button's label down while it is held, so it sinks with the pressed sprite.</summary>
public class PressShift : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public RectTransform label;
    public float shift = 6f;
    Vector2 basePos;
    bool down;

    void Start() { if (label != null) basePos = label.anchoredPosition; }

    public void OnPointerDown(PointerEventData e) { Set(true); }
    public void OnPointerUp(PointerEventData e) { Set(false); }
    public void OnPointerExit(PointerEventData e) { Set(false); }
    void OnDisable() { Set(false); }

    void Set(bool value)
    {
        if (label == null || down == value) return;
        down = value;
        label.anchoredPosition = basePos + (value ? new Vector2(0f, -shift) : Vector2.zero);
    }
}

/// <summary>Keeps a drop-shadow text in sync with its front text.</summary>
public class ShadowSync : MonoBehaviour
{
    public TextMeshProUGUI shadow;
    TextMeshProUGUI front;

    void Awake() { front = GetComponent<TextMeshProUGUI>(); }

    // Only copy what changed: writing UI values every frame makes the whole canvas rebuild every frame.
    void LateUpdate()
    {
        if (shadow == null || front == null) return;
        if (!ReferenceEquals(shadow.text, front.text) && shadow.text != front.text) shadow.text = front.text;
        if (shadow.fontStyle != front.fontStyle) shadow.fontStyle = front.fontStyle;
        if (shadow.alignment != front.alignment) shadow.alignment = front.alignment;
        if (shadow.characterSpacing != front.characterSpacing) shadow.characterSpacing = front.characterSpacing;
        float a = front.alpha * 0.7f;
        if (Mathf.Abs(shadow.alpha - a) > 0.004f) shadow.alpha = a;
        RectTransform s = shadow.rectTransform, f = front.rectTransform;
        if (s.localScale != f.localScale) s.localScale = f.localScale;
        if (s.localRotation != f.localRotation) s.localRotation = f.localRotation;
    }
}

/// <summary>Calls back when the mouse moves over a UI element.</summary>
public class PointerEnterRelay : MonoBehaviour, IPointerEnterHandler
{
    public System.Action onEnter;
    public void OnPointerEnter(PointerEventData eventData) { onEnter?.Invoke(); }
}
