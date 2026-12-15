using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Reads one player's keys straight from the keyboard, so two people can share one keyboard.
/// </summary>
public class FighterKeyboardInput : MonoBehaviour
{
    public Key left = Key.A;
    public Key right = Key.D;
    public Key jump = Key.W;
    public Key block = Key.S;
    public Key[] attack = { Key.F };
    public Key[] special = { Key.G };

    private PlayerMovement movement;
    private PlayerCombat combat;

    public static readonly string Player1Help = "A / D — рух\nW — стрибок\nS — блок\nF — удар\nG — супер-удар";
    public static readonly string Player2Help = "← / → — рух\n↑ — стрибок\n↓ — блок\nNum1 або / — удар\nNum2 або . — супер-удар";

    public void Setup(int playerIndex)
    {
        if (playerIndex == 1)
        {
            left = Key.A; right = Key.D; jump = Key.W; block = Key.S;
            attack = new[] { Key.F };
            special = new[] { Key.G };
        }
        else
        {
            left = Key.LeftArrow; right = Key.RightArrow; jump = Key.UpArrow; block = Key.DownArrow;
            // no Ctrl / Shift: Ctrl+key are Unity editor shortcuts, and pressing Shift
            // five times opens the Windows "Sticky Keys" window, which freezes the game
            attack = new[] { Key.Numpad1, Key.Slash };
            special = new[] { Key.Numpad2, Key.Period };
        }
    }

    void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        combat = GetComponent<PlayerCombat>();
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || movement == null || combat == null) return;

        float x = 0f;
        if (kb[right].isPressed) x += 1f;
        if (kb[left].isPressed) x -= 1f;
        movement.SetMoveInput(x);

        combat.SetBlocking(kb[block].isPressed);

        if (kb[jump].wasPressedThisFrame) movement.TryJump();
        if (AnyPressed(kb, attack)) combat.TryAttack();
        if (AnyPressed(kb, special)) combat.TrySpecial();
    }

    static bool AnyPressed(Keyboard kb, Key[] keys)
    {
        foreach (Key k in keys)
            if (kb[k].wasPressedThisFrame) return true;
        return false;
    }

    void OnDisable()
    {
        if (movement != null) movement.SetMoveInput(0f);
        if (combat != null) combat.SetBlocking(false);
    }
}
