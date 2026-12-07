using TMPro;
using UnityEngine;

/// <summary>
/// The main menu's button actions. Hook the buttons' On Click to the public methods.
/// The button list is the <see cref="PanelNavigator"/>'s root panel; Settings and Credits
/// open in its place and Back returns to the button that opened them.
/// </summary>
public class MainMenu : MonoBehaviour
{
    [SerializeField] private PanelNavigator navigator;

    [Header("Panels (optional until they exist)")]
    [SerializeField] private MenuPanel settingsPanel;
    [SerializeField] private MenuPanel creditsPanel;

    [Header("Footer")]
    [Tooltip("Filled with the version from Player Settings (e.g. \"v0.1.0\").")]
    [SerializeField] private TMP_Text versionText;

    private bool leaving;

    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (versionText != null)
        {
            versionText.text = "v" + Application.version;
        }
    }

    /// <summary>Start button: load the first level.</summary>
    public void StartGame() => LoadScene(SceneNames.Level1);

    /// <summary>Sandbox button: load the test level.</summary>
    public void StartSandbox() => LoadScene(SceneNames.TestLevel);

    public void OpenSettings() => OpenPanel(settingsPanel, "Settings");

    public void OpenCredits() => OpenPanel(creditsPanel, "Credits");

    /// <summary>Quit button: closes the game, or stops Play Mode in the Editor.</summary>
    public void Quit()
    {
        if (leaving)
        {
            return;
        }
        leaving = true;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void LoadScene(string sceneName)
    {
        if (leaving || SceneLoader.Instance == null || SceneLoader.Instance.IsLoading)
        {
            return;
        }
        leaving = true;

        // No more clicks or navigation while the scene changes.
        if (navigator != null && navigator.RootPanel != null)
        {
            navigator.RootPanel.SetInteractable(false);
        }
        SceneLoader.Instance.Load(sceneName);
    }

    private void OpenPanel(MenuPanel panel, string panelName)
    {
        if (leaving || navigator == null)
        {
            return;
        }
        if (panel == null)
        {
            Debug.Log($"MainMenu: the {panelName} panel isn't assigned yet.");
            return;
        }
        navigator.Open(panel);
    }
}
