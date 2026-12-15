using UnityEngine;

/// <summary>Screen shake and the zoom onto the winner.</summary>
public class CameraFX : MonoBehaviour
{
    public bool allowShake = true;

    private Camera cam;
    private Vector3 basePos;
    private float baseSize;
    private Vector3 currentPos;
    private float currentSize;
    private Transform focus;
    private float focusSize;
    private float shakeTime, shakeDuration, shakeMagnitude;

    void Awake()
    {
        cam = GetComponent<Camera>();
        basePos = transform.position;
        baseSize = cam != null && cam.orthographic ? cam.orthographicSize : 5f;
        currentPos = basePos;
        currentSize = baseSize;
    }

    public void Shake(float magnitude, float duration = 0.2f)
    {
        if (!allowShake) return;
        if (magnitude < shakeMagnitude && shakeTime > 0f) return;
        shakeMagnitude = magnitude;
        shakeDuration = duration;
        shakeTime = duration;
    }

    public void Focus(Transform target, float size)
    {
        focus = target;
        focusSize = size;
    }

    public void ResetView(bool instant = false)
    {
        focus = null;
        shakeTime = 0f;
        if (instant)
        {
            currentPos = basePos;
            currentSize = baseSize;
        }
    }

    void LateUpdate()
    {
        if (cam == null) return;
        float dt = Time.unscaledDeltaTime;

        Vector3 desired = basePos;
        float size = baseSize;
        if (focus != null)
        {
            size = focusSize;
            float aspect = cam.aspect > 0f ? cam.aspect : 16f / 9f;
            float maxX = Mathf.Max(0f, baseSize * aspect - size * aspect);
            float maxY = Mathf.Max(0f, baseSize - size);
            desired = new Vector3(
                Mathf.Clamp(focus.position.x, basePos.x - maxX, basePos.x + maxX),
                Mathf.Clamp(focus.position.y + 0.8f, basePos.y - maxY, basePos.y + maxY),
                basePos.z);
        }

        float k = 1f - Mathf.Exp(-4f * dt);
        currentPos = Vector3.Lerp(currentPos, desired, k);
        currentSize = Mathf.Lerp(currentSize, size, k);

        Vector3 shake = Vector3.zero;
        if (shakeTime > 0f)
        {
            shakeTime -= dt;
            float m = shakeMagnitude * Mathf.Clamp01(shakeTime / shakeDuration);
            shake = new Vector3(Random.Range(-m, m), Random.Range(-m, m), 0f);
        }

        transform.position = currentPos + shake;
        cam.orthographicSize = currentSize;
    }
}
