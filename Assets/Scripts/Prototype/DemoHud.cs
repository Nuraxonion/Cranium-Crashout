using UnityEngine;

/// <summary>
/// Minimal on-screen control hint for demoing. Uses OnGUI so it needs no Canvas,
/// no fonts and no scene wiring.
/// </summary>
public class DemoHud : MonoBehaviour
{
    [Tooltip("Text drawn in the top-left corner.")]
    [SerializeField]
    private string hintText =
        "WASD move  ·  Mouse look  ·  Space jump  ·  F throw head  ·  Walk over head to pick it up  ·  R respawn head  ·  Esc free cursor";

    [SerializeField] private int fontSize = 14;
    [SerializeField] private Vector2 margin = new Vector2(12f, 10f);

    private GUIStyle style;

    private void OnGUI()
    {
        // Built lazily: GUIStyle can only be constructed inside a GUI call.
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                alignment = TextAnchor.UpperLeft,
                wordWrap = false
            };
        }

        var area = new Rect(margin.x, margin.y, Screen.width - margin.x * 2f, fontSize * 2f);

        // Drawn twice: a dark copy one pixel down reads against both light and dark scenery.
        style.normal.textColor = new Color(0f, 0f, 0f, 0.65f);
        GUI.Label(new Rect(area.x + 1f, area.y + 1f, area.width, area.height), hintText, style);

        style.normal.textColor = Color.white;
        GUI.Label(area, hintText, style);
    }
}
