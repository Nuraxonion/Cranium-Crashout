using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities; // Call() on InputSystem.onAnyButtonPress
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Runs a memory cutscene scene (<see cref="SceneNames.IsMemory"/>): waits until the cutscene is over,
/// or until the player holds Skip Cutscene (Space / A) long enough, then continues the game through
/// <see cref="SaveManager.FinishMemory"/> (next level, or the main menu after the last one).
///
/// Shows a small "Hold ... to skip" hint with a fill bar in the bottom-right corner. It is shown for the first
/// seconds, hides after a while without input, and comes back on any key or button press (and while holding).
///
/// Added automatically when a memory scene loads, so the scene itself needs no setup. To change the
/// values for one scene, place this component in it by hand; then no second one is added.
/// The cutscene's length is the longest non-looping animation clip in the scene, unless Duration is set.
/// </summary>
public class MemoryCutscene : MonoBehaviour
{
    [Tooltip("Length of the cutscene (s). 0 = the longest non-looping animation clip of the scene's Animators.")]
    [SerializeField, Min(0f)] private float duration = 0f;

    [Tooltip("Used when Duration is 0 and the scene has no non-looping clips (s).")]
    [SerializeField, Min(0.1f)] private float fallbackDuration = 10f;

    [Tooltip("How long Skip Cutscene must be held to skip (s, real time).")]
    [SerializeField, Min(0.05f)] private float holdToSkipTime = 1f;

    [Tooltip("The hint hides after this long without any key or button press (s, real time). It is also shown for this long at the start.")]
    [SerializeField, Min(0.5f)] private float hintHideDelay = 4f;

    [Tooltip("Fade-in time of the hint (s).")]
    [SerializeField, Min(0f)] private float hintFadeInTime = 0.15f;

    [Tooltip("Fade-out time of the hint (s).")]
    [SerializeField, Min(0f)] private float hintFadeOutTime = 0.6f;

    [Tooltip("Sorting order of the skip hint's canvas (the loading screen should stay above it).")]
    [SerializeField] private int sortingOrder = 30;

    private float length;
    private float startTime;
    private float held;
    private bool finished;
    private float lastInputTime;   // unscaled; the hint shows until hintHideDelay after this
    private IDisposable anyButtonListener;

    private GameObject hintRoot;
    private CanvasGroup hintGroup;
    private Text hintText;
    private RectTransform fill;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!SceneNames.IsMemory(scene.name) || FindAnyObjectByType<MemoryCutscene>() != null)
        {
            return;
        }
        var cutscene = new GameObject("MemoryCutscene");
        SceneManager.MoveGameObjectToScene(cutscene, scene);
        cutscene.AddComponent<MemoryCutscene>();
    }

    private void Start()
    {
        length = duration > 0f ? duration : LongestClip();
        startTime = Time.time;
        lastInputTime = Time.unscaledTime;
        BuildHint();
        UpdateHintLabel();
        Debug.Log($"MemoryCutscene: '{gameObject.scene.name}' plays for {length:F2} s (hold to skip).", this);
    }

    private void OnEnable()
    {
        GameInput.SchemeChanged += HandleSchemeChanged;
        GameInput.BindingsChanged += UpdateHintLabel;
        // Any key, mouse button or gamepad button brings the hint back.
        anyButtonListener = InputSystem.onAnyButtonPress.Call(_ => lastInputTime = Time.unscaledTime);
    }

    private void OnDisable()
    {
        GameInput.SchemeChanged -= HandleSchemeChanged;
        GameInput.BindingsChanged -= UpdateHintLabel;
        anyButtonListener?.Dispose();
        anyButtonListener = null;
    }

    private void HandleSchemeChanged(InputScheme scheme)
    {
        UpdateHintLabel();
    }

    private void Update()
    {
        if (finished)
        {
            return;
        }

        // Nothing counts while the loading screen still covers the scene.
        bool loading = SceneLoader.Instance != null && SceneLoader.Instance.IsLoading;
        bool holding = !loading && GameInput.SkipCutscene != null && GameInput.SkipCutscene.IsPressed();
        held = holding ? held + Time.unscaledDeltaTime : Mathf.Max(0f, held - 3f * Time.unscaledDeltaTime);
        UpdateHint(loading, holding);

        if (held >= holdToSkipTime)
        {
            Finish("skipped");
        }
        else if (Time.time - startTime >= length)
        {
            Finish("over");
        }
    }

    private void Finish(string reason)
    {
        finished = true;
        if (hintRoot != null)
        {
            hintRoot.SetActive(false);
        }
        Debug.Log($"MemoryCutscene: '{gameObject.scene.name}' {reason}.", this);

        if (SaveManager.Instance != null)
        {
            // Refused only while another load runs: try again next frame.
            finished = SaveManager.Instance.FinishMemory();
        }
        else if (SceneLoader.Instance != null)
        {
            SceneLoader.Instance.Load(SceneNames.MainMenu);
        }
        else
        {
            SceneManager.LoadScene(SceneNames.MainMenu);
        }
    }

    // The longest non-looping clip of all Animators in the scene: the cutscene's end.
    private float LongestClip()
    {
        float longest = 0f;
        foreach (Animator animator in FindObjectsByType<Animator>())
        {
            RuntimeAnimatorController controller = animator.runtimeAnimatorController;
            if (controller == null || animator.gameObject.scene != gameObject.scene)
            {
                continue;
            }
            foreach (AnimationClip clip in controller.animationClips)
            {
                if (clip != null && !clip.isLooping)
                {
                    longest = Mathf.Max(longest, clip.length);
                }
            }
        }
        if (longest <= 0f)
        {
            Debug.LogWarning($"MemoryCutscene: no non-looping animation clip in '{gameObject.scene.name}'; it ends after {fallbackDuration} s.", this);
            return fallbackDuration;
        }
        return longest;
    }

    // ------------------------------------------------------------------ skip hint

    private void UpdateHint(bool loading, bool holding)
    {
        if (hintRoot == null)
        {
            return;
        }
        // The hide timer only starts once the loading screen is gone; holding keeps it shown.
        if (loading || holding || held > 0f)
        {
            lastInputTime = Time.unscaledTime;
        }
        bool shown = !loading && Time.unscaledTime - lastInputTime < hintHideDelay;
        float target = !shown ? 0f : holding || held > 0f ? 1f : 0.6f;
        float fadeTime = target > hintGroup.alpha ? hintFadeInTime : hintFadeOutTime;
        hintGroup.alpha = fadeTime > 0f
            ? Mathf.MoveTowards(hintGroup.alpha, target, Time.unscaledDeltaTime / fadeTime)
            : target;
        fill.anchorMax = new Vector2(Mathf.Clamp01(held / holdToSkipTime), 1f);
    }

    private void UpdateHintLabel()
    {
        if (hintText == null)
        {
            return;
        }
        InputAction action = GameInput.SkipCutscene;
        string key = action != null ? action.GetBindingDisplayString(InputBinding.MaskByGroup(GameInput.CurrentGroup)) : "";
        if (string.IsNullOrEmpty(key) && action != null)
        {
            key = action.GetBindingDisplayString();
        }
        hintText.text = string.IsNullOrEmpty(key) ? "Hold to skip" : $"Hold <b>{key}</b> to skip";
    }

    private void BuildHint()
    {
        hintRoot = new GameObject("Skip Hint", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        hintRoot.transform.SetParent(transform, false);
        var canvas = hintRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = hintRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        hintGroup = hintRoot.GetComponent<CanvasGroup>();
        hintGroup.alpha = 0f;
        hintGroup.interactable = false;
        hintGroup.blocksRaycasts = false;

        // Bottom-right corner: the text, and a thin bar under it that fills while the button is held.
        var panel = new GameObject("Panel", typeof(RectTransform)).GetComponent<RectTransform>();
        panel.SetParent(hintRoot.transform, false);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1f, 0f);
        panel.anchoredPosition = new Vector2(-48f, 40f);
        panel.sizeDelta = new Vector2(300f, 44f);

        var textRect = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
        textRect.SetParent(panel, false);
        textRect.anchorMin = new Vector2(0f, 0f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.offsetMin = new Vector2(0f, 12f);
        textRect.offsetMax = Vector2.zero;
        hintText = textRect.gameObject.AddComponent<Text>();
        hintText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        hintText.fontSize = 24;
        hintText.color = Color.white;
        hintText.alignment = TextAnchor.MiddleRight;
        hintText.horizontalOverflow = HorizontalWrapMode.Overflow;
        hintText.supportRichText = true;
        hintText.raycastTarget = false;

        var barRect = new GameObject("Bar", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        barRect.SetParent(panel, false);
        barRect.anchorMin = new Vector2(0f, 0f);
        barRect.anchorMax = new Vector2(1f, 0f);
        barRect.pivot = new Vector2(0.5f, 0f);
        barRect.sizeDelta = new Vector2(0f, 5f);
        var bar = barRect.GetComponent<Image>();
        bar.color = new Color(1f, 1f, 1f, 0.25f);
        bar.raycastTarget = false;

        fill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        fill.SetParent(barRect, false);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0f, 1f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        var fillImage = fill.GetComponent<Image>();
        fillImage.color = Color.white;
        fillImage.raycastTarget = false;
    }
}
