using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    public Rigidbody2D body;
    [Header("Movement")]
    public float moveSpeed = 5f;
    [Header("Jumping")]
    public float jumpPower = 10f;
    [Header("GroundCheck")]
    public Transform groundCheckPosition;
    public Vector2 groundCheckSize = new Vector2(0.5f, 0.05f);
    public LayerMask groundLayer;
    [Header("AttackPointLocation")]
    public Transform attackPoint;
    [Header("Control")]
    public bool controlsEnabled = true;
    [Tooltip("When standing still the fighter turns to face this target")]
    public Transform opponent;

    private float horizontalMovement;
    private Vector2 attackPointStartPosition;
    private PlayerKnockback knockback;
    private PlayerCombat combat;

    public bool FacingRight { get; private set; } = true;
    public float HorizontalInput => horizontalMovement;

    void Awake()
    {
        if (body == null) body = GetComponent<Rigidbody2D>();
        knockback = GetComponent<PlayerKnockback>();
        combat = GetComponent<PlayerCombat>();
        if (attackPoint != null)
        {
            attackPointStartPosition = attackPoint.localPosition;
            FacingRight = attackPointStartPosition.x >= 0f;
        }
    }

    void Update()
    {
        if (knockback != null && knockback.isKnockedBack) return;

        float move = controlsEnabled ? horizontalMovement : 0f;
        if (combat != null && combat.IsBlocking) move = 0f;

        if (move > 0.01f) SetFacing(true);
        else if (move < -0.01f) SetFacing(false);
        else if (opponent != null && controlsEnabled)
        {
            float dx = opponent.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.2f) SetFacing(dx > 0f);
        }

        body.linearVelocity = new Vector2(move * moveSpeed, body.linearVelocity.y);
    }

    public void SetFacing(bool right)
    {
        FacingRight = right;
        if (attackPoint != null)
        {
            float x = Mathf.Abs(attackPointStartPosition.x);
            attackPoint.localPosition = new Vector2(right ? x : -x, attackPointStartPosition.y);
        }
    }

    public void SetMoveInput(float x)
    {
        horizontalMovement = Mathf.Clamp(x, -1f, 1f);
    }

    public bool TryJump()
    {
        if (!controlsEnabled) return false;
        if (combat != null && combat.IsBlocking) return false;
        if (!IsGrounded()) return false;
        body.linearVelocity = new Vector2(body.linearVelocity.x, jumpPower);
        return true;
    }

    public void Stop()
    {
        horizontalMovement = 0f;
        if (body != null) body.linearVelocity = Vector2.zero;
    }

    // Kept for the PlayerInput events that are set up in the scene
    public void Move(InputAction.CallbackContext context)
    {
        SetMoveInput(context.ReadValue<Vector2>().x);
    }

    public void Jump(InputAction.CallbackContext context)
    {
        if (context.performed) TryJump();
    }

    public bool IsGrounded()
    {
        if (groundCheckPosition == null) return true;
        return Physics2D.OverlapBox(groundCheckPosition.position, groundCheckSize, 0, groundLayer) != null;
    }

    private void OnDrawGizmos()
    {
        if (groundCheckPosition == null) return;
        Gizmos.DrawCube(groundCheckPosition.position, groundCheckSize);
    }
}
