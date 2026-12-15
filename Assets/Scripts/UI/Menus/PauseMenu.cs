using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The pause menu UI, part of the persistent Systems object (Assets/Prefabs/UI/PauseMenu.prefab,
/// built by Tools > Cranium Crashout > Build Pause Menu). Shows when <see cref="PauseController"/>
/// pauses and hides when it resumes; the pause state itself lives in PauseController.
///
/// - Esc / B: back one level (Settings → pause list); on the pause list it resumes.
/// - Start: closes everything from any depth and resumes (settings still get saved).
/// - Save writes the current slot (only possible in a saved game, not in the test level).
/// - Load game opens the Load Game page (loading a save asks first).
/// - Reload checkpoint, Main menu and Quit ask for confirmation first.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    [Tooltip("Everything visible. Inactive while not paused, so its navigator does nothing in gameplay.")]
    [SerializeField] private GameObject menuRoot;
    [SerializeField] private PanelNavigator navigator;
    [SerializeField] private MenuPanel settingsPanel;
    [SerializeField] private ConfirmDialog confirmDialog;
    [Tooltip("\"Game saved\" message next to the buttons.")]
    [SerializeField] private SaveToast saveToast;
    [Tooltip("The Load Game page (nested LoadGameMenu prefab).")]
    [SerializeField] private LoadGameMenu loadGameMenu;

    [Header("Buttons")]
    [SerializeField] private Button resumeButton;
    [Tooltip("Saves into the current slot. Not selectable when there is no slot or the level can't be saved.")]
    [SerializeField] private Button saveButton;
    [SerializeField] private Button loadGameButton;
    [Tooltip("Loads the current slot's last save again (= the last checkpoint). Without a save: restarts the level.")]
    [SerializeField] private Button reloadCheckpointButton;
    [SerializeField] private Button settingsButton;
    [Tooltip("Opens the controls overview (ControlsLayoutOverlay on Systems).")]
    [SerializeField] private Button controlsButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button quitButton;

    [Header("Texts")]
    [SerializeField] private string reloadQuestion = "Reload the last checkpoint?\nProgress since the last save will be lost.";
    [SerializeField] private string mainMenuQuestion = "Return to the main menu?\nUnsaved progress is lost.";
    [SerializeField] private string quitQuestion = "Quit the game?\nUnsaved progress is lost.";
    [SerializeField] private string savedMessage = "Game saved";
    [SerializeField] private string saveFailedMessage = "Saving failed";

    private int shownFrame = -1;
    private bool leaving;

    private void Awake()
    {
        AddListener(resumeButton, Resume);
        AddListener(saveButton, SaveGame);
        AddListener(loadGameButton, OpenLoadGame);
        AddListener(reloadCheckpointButton, AskReloadCheckpoint);
        AddListener(settingsButton, OpenSettings);
        AddListener(controlsButton, OpenControls);
        AddListener(mainMenuButton, AskMainMenu);
        AddListener(quitButton, AskQuit);

        if (menuRoot != null)
        {
            menuRoot.SetActive(false);
        }
    }

    private void OnEnable()
    {
        PauseController.Paused += Show;
        PauseController.Resumed += Hide;
        // Deleting the current save on the Load Game page makes Save unusable.
        SaveManager.SlotsChanged += RefreshSaveButton;
        if (loadGameMenu != null)
        {
            loadGameMenu.LoadStarted += OnLoadStarted;
        }
        if (navigator != null)
        {
            navigator.RootBackRequested += Resume;
        }
    }

    private void OnDisable()
    {
        PauseController.Paused -= Show;
        PauseController.Resumed -= Hide;
        SaveManager.SlotsChanged -= RefreshSaveButton;
        if (loadGameMenu != null)
        {
            loadGameMenu.LoadStarted -= OnLoadStarted;
        }
        if (navigator != null)
        {
            navigator.RootBackRequested -= Resume;
        }
    }

    private void Update()
    {
        // Not on the frame the menu opened: Start both pauses (Player map) and closes (UI map).
        if (menuRoot == null || !menuRoot.activeSelf || leaving || Time.frameCount == shownFrame)
        {
            return;
        }
        // Not while a key is being changed in Settings: Start must not close the menu then.
        if (MenuInput.ClosePause.WasPressedThisFrame() && !BindingRebinder.BlocksMenuInput)
        {
            Resume();
        }
    }

    private void Show()
    {
        if (menuRoot == null)
        {
            return;
        }
        leaving = false;
        shownFrame = Time.frameCount;
        if (navigator != null && navigator.RootPanel != null)
        {
            navigator.RootPanel.SetInteractable(true);
        }
        RefreshSaveButton();
        // The navigator selects Resume when it gets enabled.
        menuRoot.SetActive(true);
    }

    private void Hide()
    {
        if (menuRoot == null || !menuRoot.activeSelf)
        {
            return;
        }
        if (navigator != null)
        {
            // Closes Settings too, which saves the settings.
            navigator.CloseAll(instant: true);
        }
        menuRoot.SetActive(false);

        // Nothing in the hidden menu stays selected during gameplay.
        GameObject selected = UISelection.Current;
        if (selected != null && selected.transform.IsChildOf(menuRoot.transform) && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    public void Resume()
    {
        if (leaving || PauseController.Instance == null)
        {
            return;
        }
        PauseController.Instance.Resume();
    }

    private void OpenSettings()
    {
        if (!leaving && navigator != null && settingsPanel != null)
        {
            navigator.Open(settingsPanel);
        }
    }

    private void OpenLoadGame()
    {
        if (!leaving && navigator != null && loadGameMenu != null)
        {
            loadGameMenu.Show(navigator);
        }
    }

    // A save from the Load Game page is loading: the menu takes no more input.
    private void OnLoadStarted() => leaving = true;

    private void OpenControls()
    {
        if (!leaving && navigator != null && ControlsLayoutOverlay.Instance != null)
        {
            ControlsLayoutOverlay.Instance.Show(navigator);
        }
    }

    // Save is only selectable when the current game has a slot and the level can be saved.
    private void RefreshSaveButton()
    {
        if (saveButton != null)
        {
            saveButton.interactable = SaveManager.Instance != null && SaveManager.Instance.CanSave;
        }
    }

    private void SaveGame()
    {
        if (leaving || SaveManager.Instance == null)
        {
            return;
        }
        bool saved = SaveManager.Instance.SaveNow("manual");
        if (saveToast != null)
        {
            saveToast.Show(saved ? savedMessage : saveFailedMessage);
        }
    }

    private void AskReloadCheckpoint() => Ask(reloadQuestion, ReloadCheckpoint);

    private void ReloadCheckpoint()
    {
        if (leaving || SaveManager.Instance == null || !SaveManager.Instance.CanLoad)
        {
            return;
        }
        // No more input to the menu while the loading screen fades in over it.
        if (navigator != null && navigator.RootPanel != null)
        {
            navigator.RootPanel.SetInteractable(false);
        }
        leaving = SaveManager.Instance.ReloadCurrent();
        if (!leaving && navigator != null && navigator.RootPanel != null)
        {
            navigator.RootPanel.SetInteractable(true);
        }
    }

    private void AskMainMenu() => Ask(mainMenuQuestion, () => LoadScene(SceneNames.MainMenu));

    private void AskQuit() => Ask(quitQuestion, QuitGame);

    private void Ask(string question, System.Action onYes)
    {
        if (leaving || navigator == null)
        {
            return;
        }
        if (confirmDialog == null)
        {
            onYes();
            return;
        }
        confirmDialog.Show(navigator, question, onYes);
    }

    private void LoadScene(string sceneName)
    {
        if (leaving || SceneLoader.Instance == null || SceneLoader.Instance.IsLoading)
        {
            return;
        }
        leaving = true;
        // No more input to the menu while the loading screen fades in over it.
        if (navigator != null && navigator.RootPanel != null)
        {
            navigator.RootPanel.SetInteractable(false);
        }
        SceneLoader.Instance.Load(sceneName);
    }

    private void QuitGame()
    {
        leaving = true;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private static void AddListener(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button != null)
        {
            button.onClick.AddListener(action);
        }
    }
}
