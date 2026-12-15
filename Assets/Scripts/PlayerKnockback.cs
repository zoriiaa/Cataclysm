using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class PlayerKnockback : MonoBehaviour
{
    public Rigidbody2D body;
    [Header("Knockback")]
    public float strength = 6f;
    public float delay = 0.15f;
    public UnityEvent OnBegin;
    public UnityEvent OnDone;
    public bool isKnockedBack = false;

    void Awake()
    {
        if (body == null) body = GetComponent<Rigidbody2D>();
    }

    public void PlayerFeedback(GameObject sender)
    {
        PlayerFeedback(sender, 1f);
    }

    public void PlayerFeedback(GameObject sender, float multiplier)
    {
        if (body == null || sender == null) return;

        StopAllCoroutines();
        Vector2 direction = ((Vector2)transform.position - (Vector2)sender.transform.position).normalized;
        // always push a little upwards so fighters don't just slide along the floor
        direction = new Vector2(Mathf.Sign(direction.x == 0f ? 1f : direction.x), 0.35f).normalized;
        isKnockedBack = true;

        OnBegin?.Invoke();
        body.linearVelocity = Vector2.zero;
        body.AddForce(direction * strength * multiplier, ForceMode2D.Impulse);

        StartCoroutine(Reset(delay * Mathf.Max(1f, multiplier * 0.8f)));
    }

    public void Cancel()
    {
        StopAllCoroutines();
        isKnockedBack = false;
    }

    private IEnumerator Reset(float wait)
    {
        yield return new WaitForSeconds(wait);
        isKnockedBack = false;
        OnDone?.Invoke();
    }
}
