using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pause state of the game. Lives on the persistent Systems object.
///
/// Pausing (Pause action: Esc / Start, or the game window losing focus):
/// - only in a level (<see cref="SceneNames.IsLevel"/>), not while loading, not while the
///   player is dead (death/respawn fade);
/// - timeScale 0, gameplay input off (Player map), cursor free and visible,
///   music quieter and effects muffled (<see cref="AudioSettingsApplier.SetPaused"/>).
/// Resuming restores all of it; gameplay input comes back one frame later, so the click or key
/// that resumed doesn't also attack or jump.
///
/// The pause menu UI (<see cref="PauseMenu"/>) only listens to <see cref="Paused"/> and
/// <see cref="Resumed"/>. Loading a scene from the pause menu ends the pause as soon as the
/// loading screen covers the old scene (SceneLoader.ScreenCovered).
/// </summary>
public class PauseController : MonoBehaviour
{
    public static PauseController Instance { get; private set; }

    /// <summary>Raised after the game paused.</summary>
    public static event Action Paused;

    /// <summary>Raised after the game resumed (also when a scene load ends the pause).</summary>
    public static event Action Resumed;

    /// <summary>True while paused. Safe without a PauseController.</summary>
    public static bool IsPausedNow => Instance != null && Instance.IsPaused;

    [Tooltip("Pause when the game window loses focus (alt-tab).")]
    [SerializeField] private bool pauseOnFocusLoss = true;

    private float savedTimeScale = 1f;
    private CursorLockMode savedLockState;
    private bool savedCursorVisible;
    private Coroutine enableInputRoutine;
    private Health playerHealth;
    private bool playerSearched;

    public bool IsPaused { get; private set; }

    /// <summary>Whether pausing is allowed right now.</summary>
    public bool CanPause
    {
        get
        {
            if (IsPaused || !SceneNames.IsLevel(SceneLoader.ActiveSceneName))
            {
                return false;
            }
            if (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading)
            {
                return false;
            }
            return !IsPlayerDead();
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("PauseController: a second instance was found and removed.");
            Destroy(this);
            return;
        }
        Instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        if (SceneLoader.Instance != null)
        {
            SceneLoader.Instance.ScreenCovered += OnScreenCovered;
        }
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (SceneLoader.Instance != null)
        {
            SceneLoader.Instance.ScreenCovered -= OnScreenCovered;
        }
        if (Instance == this)
        {
            if (IsPaused)
            {
                Time.timeScale = 1f;
                GameInput.SetPlayerInputEnabled(true);
            }
            Instance = null;
        }
    }

    private void Update()
    {
        // While paused the Player map is off, so this only fires during gameplay.
        if (IsPaused || !GameInput.Pause.WasPressedThisFrame())
        {
            return;
        }
        if (CanPause)
        {
            Pause();
        }
#if UNITY_EDITOR
        else if (SceneNames.IsLevel(SceneLoader.ActiveSceneName)
                 && (SceneLoader.Instance == null || !SceneLoader.Instance.IsLoading))
        {
            // Editor only: the Game view itself frees the cursor on Esc. In a level where pausing
            // isn't allowed right now (player dead), lock it again so Esc does nothing.
            StartCoroutine(RelockCursorNextFrame());
        }
#endif
    }

#if UNITY_EDITOR
    private IEnumerator RelockCursorNextFrame()
    {
        // Unity may still report Locked after the Editor freed it, so go through None first.
        Cursor.lockState = CursorLockMode.None;
        yield return null;
        if (!IsPaused)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
#endif

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus && pauseOnFocusLoss && CanPause)
        {
            Pause();
        }
    }

    public void Pause()
    {
        if (!CanPause)
        {
            return;
        }
        IsPaused = true;

        savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;

        if (enableInputRoutine != null)
        {
            StopCoroutine(enableInputRoutine);
            enableInputRoutine = null;
        }
        GameInput.SetPlayerInputEnabled(false);

        savedLockState = Cursor.lockState;
        savedCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (AudioSettingsApplier.Instance != null)
        {
            AudioSettingsApplier.Instance.SetPaused(true);
        }

        Paused?.Invoke();
    }

    public void Resume()
    {
        // A scene load from the pause menu ends the pause itself (OnScreenCovered).
        if (!IsPaused || (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading))
        {
            return;
        }
        IsPaused = false;

        Time.timeScale = savedTimeScale;
        Cursor.lockState = savedLockState;
        Cursor.visible = savedCursorVisible;

        if (AudioSettingsApplier.Instance != null)
        {
            AudioSettingsApplier.Instance.SetPaused(false);
        }
        enableInputRoutine = StartCoroutine(EnablePlayerInputNextFrame());

        Resumed?.Invoke();
    }

    private IEnumerator EnablePlayerInputNextFrame()
    {
        yield return null;
        enableInputRoutine = null;
        GameInput.SetPlayerInputEnabled(true);
    }

    // Restart / Main menu from the pause menu: the old scene is covered now. timeScale is
    // already 1 (SceneLoader); the cursor is set up by the next scene.
    private void OnScreenCovered(string sceneName)
    {
        if (!IsPaused)
        {
            return;
        }
        IsPaused = false;
        if (AudioSettingsApplier.Instance != null)
        {
            AudioSettingsApplier.Instance.SetPaused(false);
        }
        GameInput.SetPlayerInputEnabled(true);
        Resumed?.Invoke();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        playerHealth = null;
        playerSearched = false;
    }

    // The player is the object with PlayerMovement; looked up once per scene.
    private bool IsPlayerDead()
    {
        if (!playerSearched)
        {
            playerSearched = true;
            PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
            playerHealth = player != null ? player.GetComponent<Health>() : null;
        }
        return playerHealth != null && playerHealth.IsDead;
    }

    // Domain reload is off: start every Play session unpaused and with no listeners.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        Paused = null;
        Resumed = null;
    }
}
