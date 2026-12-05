using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The one place that changes scenes. Loads by name (see <see cref="SceneNames"/>),
/// asynchronously, one load at a time. Always restores Time.timeScale to 1 first, so a
/// load started from the pause menu never arrives in a frozen scene.
///
/// Lives on the persistent Systems object. The loading screen is added in a later step.
/// </summary>
public class SceneLoader : MonoBehaviour
{
    public static SceneLoader Instance { get; private set; }

    /// <summary>True from <see cref="Load"/> until the new scene is active.</summary>
    public bool IsLoading { get; private set; }

    /// <summary>Raised when a load begins, with the target scene name.</summary>
    public event Action<string> LoadStarted;

    /// <summary>Raised once the new scene is loaded and active, with its name.</summary>
    public event Action<string> LoadFinished;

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

    /// <summary>Loads the scene with this name. Ignored while another load is running.</summary>
    public void Load(string sceneName)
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
        StartCoroutine(LoadRoutine(sceneName));
    }

    /// <summary>Loads the active scene again from scratch (Restart level).</summary>
    public void ReloadActive()
    {
        Load(ActiveSceneName);
    }

    private IEnumerator LoadRoutine(string sceneName)
    {
        IsLoading = true;
        Time.timeScale = 1f;
        LoadStarted?.Invoke(sceneName);

        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        while (!operation.isDone)
        {
            yield return null;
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
