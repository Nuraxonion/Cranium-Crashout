using UnityEngine;

/// <summary>
/// Slow, endless drift of the main menu camera around the pose it starts in, so the background
/// feels alive. Position and rotation sway on different, non-repeating periods. Real time, so it
/// doesn't depend on timeScale.
/// </summary>
public class MenuCameraDrift : MonoBehaviour
{
    [Tooltip("Largest position offset in metres (x = sideways, y = up/down, z = forward/back).")]
    [SerializeField] private Vector3 positionAmplitude = new Vector3(0.12f, 0.05f, 0.08f);
    [Tooltip("Largest rotation offset in degrees (x = pitch, y = yaw).")]
    [SerializeField] private Vector2 rotationAmplitude = new Vector2(0.6f, 1.2f);
    [Tooltip("Seconds for one slow sway. The axes use slightly different periods.")]
    [SerializeField, Min(1f)] private float period = 16f;

    private Vector3 startPosition;
    private Quaternion startRotation;
    private float startTime;

    private void OnEnable()
    {
        startPosition = transform.localPosition;
        startRotation = transform.localRotation;
        startTime = Time.unscaledTime;
    }

    private void OnDisable()
    {
        transform.localPosition = startPosition;
        transform.localRotation = startRotation;
    }

    private void LateUpdate()
    {
        float t = (Time.unscaledTime - startTime) * Mathf.PI * 2f / period;

        // Ratios like 1 : 0.77 : 0.61 never line up, so the motion doesn't look like a loop.
        Vector3 offset = new Vector3(
            Mathf.Sin(t) * positionAmplitude.x,
            Mathf.Sin(t * 0.77f + 1.3f) * positionAmplitude.y,
            Mathf.Sin(t * 0.61f + 2.1f) * positionAmplitude.z);
        float pitch = Mathf.Sin(t * 0.83f + 0.7f) * rotationAmplitude.x;
        float yaw = Mathf.Sin(t * 0.69f + 2.6f) * rotationAmplitude.y;

        transform.localPosition = startPosition + startRotation * offset;
        transform.localRotation = startRotation * Quaternion.Euler(pitch, yaw, 0f);
    }
}
