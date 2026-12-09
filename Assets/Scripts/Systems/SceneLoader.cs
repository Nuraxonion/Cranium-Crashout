using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The one place that changes scenes. Loads by name (see <see cref="SceneNames"/>),
/// asynchronously, one load at a time.
///
/// With the loading screen: fade to the loading screen, restore Time.timeScale to 1 (so a
/// load started from the pause menu never arrives in a frozen scene), load in the background,
/// keep the screen up for at least <see cref="minDisplayTime"/> so it never flickers, then
/// fade into the new scene. Everything runs on unscaled time.
///
/// Lives on the persistent Systems object.
/// </summary>
public class SceneLoader : MonoBehaviour
{
    public static SceneLoader Instance { get; private set; }

    [Tooltip("The loading screen on the Systems object. Empty = scenes switch without one.")]
    [SerializeField] private LoadingScreen loadingScreen;
    [Tooltip("Seconds the loading screen stays fully visible at least (real time).")]
    [SerializeField, Min(0f)] private float minDisplayTime = 1f;

    /// <summary>True from <see cref="Load"/> until the new scene is fully visible.</summary>
    public bool IsLoading { get; private set; }

    /// <summary>Raised when a load begins, with the target scene name.</summary>
    public event Action<string> LoadStarted;

    /// <summary>Raised once the new scene is active and the loading screen has faded out.</summary>
    public event Action<string> LoadFinished;

    /// <summary>
    /// The old scene is hidden (loading screen fully shown, or immediately without one) and
    /// timeScale is back to 1; the new scene starts loading next. The pause menu closes here.
    /// </summary>
    public event Action<string> ScreenCovered;

    /// <summary>
    /// The new scene is active and its Start methods have run, but the loading screen still
    /// covers it. The save system places the player here (at the saved checkpoint).
    /// </summary>
    public event Action<string> SceneReady;

    /// <summary>Name of the currently active scene.</summary>
    public static string ActiveSceneName => SceneManager.GetActiveScene().name;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("SceneLoader: a second instance was found and removed.");
            Destroy(this);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// Loads the scene with this name. Ignored while another load is running.
    /// <paramref name="useLoadingScreen"/> = false switches directly (splash to main menu).
    /// </summary>
    public void Load(string sceneName, bool useLoadingScreen = true)
    {
        if (IsLoading)
        {
            Debug.LogWarning($"SceneLoader: already loading, ignored the request for '{sceneName}'.");
            return;
        }
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"SceneLoader: scene '{sceneName}' is not in Build Settings (or not enabled).");
            return;
        }
        StartCoroutine(LoadRoutine(sceneName, useLoadingScreen && loadingScreen != null));
    }

    /// <summary>Loads the active scene again from scratch (Restart level).</summary>
    public void ReloadActive()
    {
        Load(ActiveSceneName);
    }

    private IEnumerator LoadRoutine(string sceneName, bool withScreen)
    {
        IsLoading = true;
        LoadStarted?.Invoke(sceneName);

        if (withScreen)
        {
            yield return loadingScreen.Show();
        }

        // Only now, with the old scene covered, so a paused scene doesn't visibly unfreeze.
        Time.timeScale = 1f;
        ScreenCovered?.Invoke(sceneName);

        float shownSince = Time.unscaledTime;
        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);

        if (withScreen)
        {
            // Hold activation until the minimum time has passed. Async progress stops at 0.9
            // while activation is held. The bar follows whichever is slower: the real load or
            // the minimum time, so it always fills smoothly.
            operation.allowSceneActivation = false;
            while (true)
            {
                float loaded = Mathf.Clamp01(operation.progress / 0.9f);
                float timed = minDisplayTime > 0f ? Mathf.Clamp01((Time.unscaledTime - shownSince) / minDisplayTime) : 1f;
                loadingScreen.SetProgress(Mathf.Min(loaded, timed));

                if (loaded >= 1f && timed >= 1f && loadingScreen.ProgressShown)
                {
                    break;
                }
                yield return null;
            }
            operation.allowSceneActivation = true;
        }

        while (!operation.isDone)
        {
            yield return null;
        }

        // One frame for the new scene's Start methods, then the scene is ready (still covered).
        yield return null;
        SceneReady?.Invoke(sceneName);

        if (withScreen)
        {
            yield return loadingScreen.Hide();
        }

        IsLoading = false;
        LoadFinished?.Invoke(sceneName);
    }

    // Test helpers: right-click the component header in Play Mode.
    [ContextMenu("Test: Load MainMenu")]
    private void TestLoadMainMenu() => Load(SceneNames.MainMenu);

    [ContextMenu("Test: Load Level 1")]
    private void TestLoadLevel1() => Load(SceneNames.Level1);

    [ContextMenu("Test: Load Test_Level")]
    private void TestLoadTestLevel() => Load(SceneNames.TestLevel);

    [ContextMenu("Test: Reload active scene")]
    private void TestReload() => ReloadActive();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }
}
