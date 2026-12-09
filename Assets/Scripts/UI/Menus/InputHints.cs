using TMPro;
using UnityEngine;

/// <summary>
/// Footer line with the menu controls, switched between keyboard/mouse and gamepad text
/// depending on the device used last (<see cref="GameInput.CurrentScheme"/>).
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class InputHints : MonoBehaviour
{
    [SerializeField, TextArea] private string keyboardMouseText = "W/S  Navigate      Enter  Select      Esc  Back";
    [SerializeField, TextArea] private string gamepadText = "D-Pad  Navigate      A  Select      B  Back";

    private TMP_Text text;

    private void Awake()
    {
        text = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        GameInput.SchemeChanged += Show;
        Show(GameInput.CurrentScheme);
    }

    private void OnDisable()
    {
        GameInput.SchemeChanged -= Show;
    }

    private void Show(InputScheme scheme)
    {
        text.text = scheme == InputScheme.Gamepad ? gamepadText : keyboardMouseText;
    }
}
