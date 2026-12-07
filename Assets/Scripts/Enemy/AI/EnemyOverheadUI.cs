using UnityEngine;

/// <summary>
/// Placeholder overhead display: a "!" when the enemy notices the player, and an optional
/// debug label with the state and stagger meter (Sandbox only, see DebugVisuals).
/// Uses OnGUI, so it needs no Canvas; both are hidden while the loading screen is up.
/// </summary>
[RequireComponent(typeof(EnemyBase))]
public class EnemyOverheadUI : MonoBehaviour
{
    // Size of the screen rectangle each label is centred in (pixels).
    const float LabelWidth = 160f;
    const float LabelHeight = 40f;

    [Tooltip("Show the state and stagger meter above the enemy.")]
    [SerializeField] private bool showDebugInfo = true;

    [Tooltip("Height above the enemy's pivot where the labels sit (m).")]
    [SerializeField] private float heightAbovePivot = 1.5f;

    [SerializeField] private int alertFontSize = 32;
    [SerializeField] private int debugFontSize = 12;
    [SerializeField] private Color alertColor = Color.yellow;
    [SerializeField] private Color debugColor = Color.white;

    private EnemyBase enemy;
    private GUIStyle alertStyle;
    private GUIStyle debugStyle;

    private void Awake()
    {
        enemy = GetComponent<EnemyBase>();
    }

    private void OnGUI()
    {
        // OnGUI draws above every canvas: hide everything while the loading screen is up.
        if (Event.current.type != EventType.Repaint || DebugVisuals.Suppressed)
        {
            return;
        }

        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }

        Vector3 screen = cam.WorldToScreenPoint(transform.position + Vector3.up * heightAbovePivot);
        if (screen.z <= 0f)
        {
            return; // behind the camera
        }

        // Built lazily: GUIStyle can only be created inside a GUI call.
        if (alertStyle == null)
        {
            alertStyle = new GUIStyle(GUI.skin.label) { fontSize = alertFontSize, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerCenter };
            debugStyle = new GUIStyle(GUI.skin.label) { fontSize = debugFontSize, alignment = TextAnchor.UpperCenter };
        }

        float x = screen.x - LabelWidth * 0.5f;
        float y = Screen.height - screen.y; // GUI y runs top-down

        if (enemy.IsAlerting)
        {
            alertStyle.normal.textColor = alertColor;
            GUI.Label(new Rect(x, y - LabelHeight, LabelWidth, LabelHeight), "!", alertStyle);
        }

        // Debug label: Sandbox only, toggled with ToggleDebug (see DebugVisuals).
        if (showDebugInfo && DebugVisuals.Visible)
        {
            debugStyle.normal.textColor = debugColor;
            string text = enemy.State + "\nStagger " + enemy.StaggerMeter.ToString("0") + " / " + enemy.StaggerLimit.ToString("0");
            GUI.Label(new Rect(x, y, LabelWidth, LabelHeight), text, debugStyle);
        }
    }
}
