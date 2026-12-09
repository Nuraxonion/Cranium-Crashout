using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The main menu (Assets/Prefabs/UI/MainMenuCanvas.prefab, built by
/// Tools > Cranium Crashout > Build Main Menu Canvas). The button list is the
/// <see cref="PanelNavigator"/>'s root panel; the other pages open in its place.
///
/// - Continue: loads the newest save. Hidden while there are no saves.
/// - New Game: asks for an optional name and starts in the first free slot. With all 20 slots
///   full, the player first picks a save to overwrite.
/// - Load Game, Settings, Credits, Quit.
/// - Sandbox (dev): the test level, only in the Editor and development builds.
/// </summary>
public class MainMenu : MonoBehaviour
{
    [SerializeField] private PanelNavigator navigator;

    [Header("Pages")]
    [SerializeField] private MenuPanel settingsPanel;
    [SerializeField] private MenuPanel creditsPanel;
    [Tooltip("Load Game page; its name dialog is also used for New Game.")]
    [SerializeField] private LoadGameMenu loadGameMenu;

    [Header("Buttons")]
    [SerializeField] private Button continueButton;
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button loadGameButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button creditsButton;
    [SerializeField] private Button quitButton;
    [Tooltip("Developer shortcut to the test level. Hidden in release builds.")]
    [SerializeField] private Button sandboxButton;

    [Header("Texts")]
    [SerializeField] private string newGameTitle = "New game";
    [SerializeField] private string slotsFullTitle = "All slots are full: choose a save to overwrite";

    [Header("Footer")]
    [Tooltip("Filled with the version from Player Settings (e.g. \"v0.1.0\").")]
    [SerializeField] private TMP_Text versionText;

    private bool leaving;

    private void Awake()
    {
        Listen(continueButton, Continue);
        Listen(newGameButton, NewGame);
        Listen(loadGameButton, OpenLoadGame);
        Listen(settingsButton, OpenSettings);
        Listen(creditsButton, OpenCredits);
        Listen(quitButton, Quit);
        Listen(sandboxButton, StartSandbox);

        if (sandboxButton != null)
        {
            sandboxButton.gameObject.SetActive(Application.isEditor || Debug.isDebugBuild);
        }
        RefreshContinue();
    }

    private void OnEnable()
    {
        SaveManager.SlotsChanged += RefreshContinue;
        if (loadGameMenu != null)
        {
            loadGameMenu.LoadStarted += OnLoadStarted;
        }
    }

    private void OnDisable()
    {
        SaveManager.SlotsChanged -= RefreshContinue;
        if (loadGameMenu != null)
        {
            loadGameMenu.LoadStarted -= OnLoadStarted;
        }
    }

    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (versionText != null)
        {
            versionText.text = "v" + Application.version;
        }
        RefreshContinue();
        if (navigator != null)
        {
            navigator.SelectTop();
        }
    }

    // Continue only with a save; the first button is the one selected when the menu opens.
    private void RefreshContinue()
    {
        bool hasSave = SaveManager.Instance != null && SaveManager.Instance.FindNewest() != null;
        if (continueButton != null)
        {
            bool wasSelected = UISelection.Current == continueButton.gameObject;
            continueButton.gameObject.SetActive(hasSave);
            if (wasSelected && !hasSave && newGameButton != null)
            {
                UISelection.Select(newGameButton.gameObject);
            }
        }
        if (navigator != null && navigator.RootPanel != null)
        {
            navigator.RootPanel.FirstSelected = hasSave && continueButton != null ? continueButton : newGameButton;
        }
    }

    // ------------------------------------------------------------------ Buttons

    public void Continue()
    {
        if (leaving || SaveManager.Instance == null)
        {
            return;
        }
        StartLeaving(SaveManager.Instance.ContinueNewest());
    }

    public void NewGame()
    {
        if (leaving || navigator == null || SaveManager.Instance == null)
        {
            return;
        }
        int freeSlot = SaveManager.Instance.FindFreeSlot();
        if (freeSlot != 0)
        {
            AskName(freeSlot);
        }
        else if (loadGameMenu != null)
        {
            loadGameMenu.ShowPicker(navigator, slotsFullTitle, AskName);
        }
    }

    public void OpenLoadGame()
    {
        if (!leaving && navigator != null && loadGameMenu != null)
        {
            loadGameMenu.Show(navigator);
        }
    }

    public void OpenSettings() => OpenPanel(settingsPanel, "Settings");

    public void OpenCredits() => OpenPanel(creditsPanel, "Credits");

    /// <summary>Sandbox button (dev): loads the test level without a save slot.</summary>
    public void StartSandbox()
    {
        if (leaving || SceneLoader.Instance == null || SceneLoader.Instance.IsLoading)
        {
            return;
        }
        SetTopInteractable(false);
        leaving = true;
        SceneLoader.Instance.Load(SceneNames.DevSandbox);
    }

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

    // ------------------------------------------------------------------ Helpers

    private void AskName(int slot)
    {
        NameDialog dialog = loadGameMenu != null ? loadGameMenu.NameDialog : null;
        if (dialog == null)
        {
            StartNewGame("", slot);
            return;
        }
        dialog.Show(navigator, newGameTitle, "", name => StartNewGame(name, slot));
    }

    private void StartNewGame(string name, int slot)
    {
        if (leaving || SaveManager.Instance == null)
        {
            return;
        }
        StartLeaving(SaveManager.Instance.NewGame(name, slot));
    }

    // A load has started (or not): no more input to the menu while the loading screen fades in.
    private void StartLeaving(bool started)
    {
        if (started)
        {
            leaving = true;
            SetTopInteractable(false);
        }
    }

    private void OnLoadStarted() => leaving = true;

    private void SetTopInteractable(bool interactable)
    {
        if (navigator != null && navigator.Top != null)
        {
            navigator.Top.SetInteractable(interactable);
        }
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

    private static void Listen(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button != null)
        {
            button.onClick.AddListener(action);
        }
    }
}
