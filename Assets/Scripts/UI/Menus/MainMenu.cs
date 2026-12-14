using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The main menu (Assets/Prefabs/UI/MainMenuCanvas.prefab, built by
/// Tools > Cranium Crashout > Build Main Menu Canvas). The button list is the
/// <see cref="PanelNavigator"/>'s root panel; the other pages open in its place.
///
/// Two levels in the same button list (Start and Back are copies of the Settings button, made at
/// runtime, so the generated prefab and the scene stay untouched):
/// - Main: Start, Settings, Credits, Quit (+ Sandbox). Esc does nothing here.
/// - Start: Continue, New Game, Load Game, Back. Back, Esc and B return to the main level.
/// Switching fades the list out and in.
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

    [Header("Start submenu")]
    [SerializeField] private string startLabel = "Start";
    [SerializeField] private string backLabel = "Back";
    [Tooltip("Time for switching between the main level and the Start level (s, fade out + fade in).")]
    [SerializeField, Min(0f)] private float switchFadeTime = 0.15f;

    [Header("Texts")]
    [SerializeField] private string newGameTitle = "New game";
    [SerializeField] private string slotsFullTitle = "All slots are full: choose a save to overwrite";

    [Header("Footer")]
    [Tooltip("Filled with the version from Player Settings (e.g. \"v0.1.0\").")]
    [SerializeField] private TMP_Text versionText;

    private bool leaving;
    private Button startButton;
    private Button backButton;
    private CanvasGroup listGroup;  // fades the button list when switching levels
    private bool inStartLevel;
    private Coroutine switching;

    private void Awake()
    {
        CreateStartButtons();

        Listen(continueButton, Continue);
        Listen(newGameButton, NewGame);
        Listen(loadGameButton, OpenLoadGame);
        Listen(settingsButton, OpenSettings);
        Listen(creditsButton, OpenCredits);
        Listen(quitButton, Quit);
        Listen(sandboxButton, StartSandbox);
        Listen(startButton, OpenStartLevel);
        Listen(backButton, BackToMainLevel);

        if (sandboxButton != null)
        {
            sandboxButton.gameObject.SetActive(Application.isEditor || Debug.isDebugBuild);
        }
        ApplyLevel();
    }

    private void OnEnable()
    {
        SaveManager.SlotsChanged += RefreshContinue;
        if (navigator != null)
        {
            navigator.RootBackRequested += OnRootBack;
        }
        if (loadGameMenu != null)
        {
            loadGameMenu.LoadStarted += OnLoadStarted;
        }
    }

    private void OnDisable()
    {
        SaveManager.SlotsChanged -= RefreshContinue;
        if (navigator != null)
        {
            navigator.RootBackRequested -= OnRootBack;
        }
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

    // Saves changed (e.g. one deleted on the Load Game page): Continue may appear or disappear.
    private void RefreshContinue()
    {
        bool wasSelected = continueButton != null && UISelection.Current == continueButton.gameObject;
        ApplyLevel();
        if (wasSelected && !continueButton.gameObject.activeSelf && newGameButton != null)
        {
            UISelection.Select(newGameButton.gameObject);
        }
    }

    // ------------------------------------------------------------------ Start submenu

    private static bool HasSave => SaveManager.Instance != null && SaveManager.Instance.FindNewest() != null;

    // Start and Back: copies of the Settings button (same look, skull marker and sounds), only relabelled.
    // Made before any listener is added, so the copies don't inherit Settings' click.
    private void CreateStartButtons()
    {
        if (settingsButton == null)
        {
            Debug.LogWarning("MainMenu: no Settings button to copy, so there is no Start submenu.", this);
            return;
        }
        Transform list = settingsButton.transform.parent;

        startButton = CopyButton(settingsButton, "BtnStart", startLabel);
        startButton.transform.SetSiblingIndex(0);

        backButton = CopyButton(settingsButton, "BtnBack", backLabel);
        int afterLoadGame = loadGameButton != null ? loadGameButton.transform.GetSiblingIndex() + 1 : list.childCount - 1;
        backButton.transform.SetSiblingIndex(afterLoadGame);

        listGroup = list.GetComponent<CanvasGroup>();
        if (listGroup == null)
        {
            listGroup = list.gameObject.AddComponent<CanvasGroup>();
        }
    }

    private static Button CopyButton(Button original, string objectName, string label)
    {
        Button copy = Instantiate(original, original.transform.parent);
        copy.name = objectName;
        copy.onClick.RemoveAllListeners();
        MenuButton look = copy.GetComponent<MenuButton>();
        if (look != null && look.Label != null)
        {
            look.Label.text = label;
        }
        return copy;
    }

    // Shows the buttons of the current level and sets which one is selected first.
    private void ApplyLevel()
    {
        if (startButton == null)
        {
            // no submenu (no Settings button to copy): the old single list
            SetVisible(continueButton, HasSave);
            SetFirstSelected(HasSave && continueButton != null ? continueButton : newGameButton);
            return;
        }

        bool start = inStartLevel;
        SetVisible(startButton, !start);
        SetVisible(settingsButton, !start);
        SetVisible(creditsButton, !start);
        SetVisible(quitButton, !start);
        if (sandboxButton != null)
        {
            sandboxButton.gameObject.SetActive(!start && (Application.isEditor || Debug.isDebugBuild));
        }

        SetVisible(continueButton, start && HasSave);
        SetVisible(newGameButton, start);
        SetVisible(loadGameButton, start);
        SetVisible(backButton, start);

        SetFirstSelected(!start ? startButton : HasSave && continueButton != null ? continueButton : newGameButton);
    }

    private void SetFirstSelected(Selectable first)
    {
        if (navigator != null && navigator.RootPanel != null)
        {
            navigator.RootPanel.FirstSelected = first;
        }
    }

    private static void SetVisible(Button button, bool visible)
    {
        if (button != null)
        {
            button.gameObject.SetActive(visible);
        }
    }

    public void OpenStartLevel() => SwitchLevel(true, null);

    public void BackToMainLevel() => SwitchLevel(false, startButton);

    // Esc / B with no page open on top: from the Start level back to the main level; nothing on the main level.
    private void OnRootBack()
    {
        if (inStartLevel && !leaving && switching == null)
        {
            UISounds.PlayBack();
            BackToMainLevel();
        }
    }

    private void SwitchLevel(bool toStart, Selectable select)
    {
        if (leaving || switching != null || inStartLevel == toStart || startButton == null)
        {
            return;
        }
        switching = StartCoroutine(SwitchRoutine(toStart, select));
    }

    // Fade the list out, swap the buttons, select, fade back in. No input during the fade.
    private IEnumerator SwitchRoutine(bool toStart, Selectable select)
    {
        float half = switchFadeTime * 0.5f;
        listGroup.interactable = false;
        listGroup.blocksRaycasts = false;
        yield return UITween.Fade(listGroup, 0f, half);

        inStartLevel = toStart;
        ApplyLevel();
        listGroup.interactable = true;
        listGroup.blocksRaycasts = true;
        Selectable target = select != null && select.gameObject.activeInHierarchy ? select : navigator != null && navigator.RootPanel != null ? navigator.RootPanel.FirstSelected : null;
        if (target != null)
        {
            UISelection.Select(target.gameObject);
        }

        yield return UITween.Fade(listGroup, 1f, half);
        switching = null;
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
