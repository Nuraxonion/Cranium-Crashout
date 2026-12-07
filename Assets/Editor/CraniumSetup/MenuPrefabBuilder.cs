using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Generates Assets/Prefabs/UI/SettingsPanel.prefab: backdrop, title, tab bar, one page per tab
// with its rows, "Reset tab" and "Back" buttons and the input hints, all wired up.
//
// Safe to run again: if the prefab exists, its root object and components are kept (so scene
// instances and references to it stay connected) and everything below the root is rebuilt.
// Don't hand-edit children of the prefab; change this script and run it again.
// Never touches an open scene.
public static class MenuPrefabBuilder
{
    const string PrefabFolder = "Assets/Prefabs/UI";
    const string PrefabPath = PrefabFolder + "/SettingsPanel.prefab";
    const string MenuButtonPath = PrefabFolder + "/MenuButton.prefab";
    const string TitleFontPath = "Assets/Fonts/GermaniaOne SDF.asset";
    const string LogPrefix = "[MenuPrefabBuilder] ";

    static readonly Color TextColor = new Color(0.9f, 0.86f, 0.78f, 1f);
    static readonly Color MutedColor = new Color(0.6f, 0.57f, 0.52f, 1f);
    static readonly Color AmberColor = new Color(1f, 0.69f, 0.28f, 1f);
    static readonly Color TrackColor = new Color(0.22f, 0.2f, 0.18f, 1f);
    static readonly Color BackdropColor = new Color(0f, 0f, 0f, 0.85f);
    static readonly Color Invisible = new Color(1f, 1f, 1f, 0f);

    const float RowHeight = 64f;
    const float RowSpacing = 10f;
    const float ContentWidth = 1100f;
    const float PagesHeight = 570f;
    const float LabelSize = 34f;
    const float ValueSize = 30f;

    const string KeyboardHints = "W/S  Select      A/D  Change      Q/E  Tab      Esc  Back";
    const string GamepadHints = "D-Pad  Select / Change      LB/RB  Tab      B  Back";

    static Sprite knobSprite;
    static TMP_FontAsset titleFont;

    [MenuItem("Tools/Cranium Crashout/Build Settings Panel")]
    static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError(LogPrefix + "Exit Play mode first.");
            return;
        }

        GameObject menuButtonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MenuButtonPath);
        if (menuButtonPrefab == null)
        {
            Debug.LogError(LogPrefix + "MenuButton prefab not found at " + MenuButtonPath);
            return;
        }
        titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TitleFontPath);
        if (titleFont == null)
        {
            Debug.LogWarning(LogPrefix + "Title font not found at " + TitleFontPath + "; using the TMP default.");
        }
        knobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
        Scene previewScene = default;
        GameObject root;
        if (exists)
        {
            root = PrefabUtility.LoadPrefabContents(PrefabPath);
        }
        else
        {
            // Built in a preview scene so no open scene is touched.
            previewScene = EditorSceneManager.NewPreviewScene();
            root = new GameObject("SettingsPanel", typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(root, previewScene);
        }

        try
        {
            BuildInto(root, menuButtonPrefab);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
            if (saved)
            {
                Debug.Log(LogPrefix + (exists ? "Rebuilt " : "Created ") + PrefabPath);
            }
            else
            {
                Debug.LogError(LogPrefix + "Saving " + PrefabPath + " failed.");
            }
        }
        finally
        {
            if (exists)
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            else
            {
                Object.DestroyImmediate(root);
                EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }
    }

    static void BuildInto(GameObject root, GameObject menuButtonPrefab)
    {
        root.name = "SettingsPanel";
        root.layer = LayerMask.NameToLayer("UI");

        // Fresh children every time; the root and its components stay.
        for (int i = root.transform.childCount - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
        }

        var rootRect = (RectTransform)root.transform;
        Stretch(rootRect);
        SettingsPanel settingsPanel = GetOrAdd<SettingsPanel>(root); // adds MenuPanel + CanvasGroup
        MenuPanel menuPanel = GetOrAdd<MenuPanel>(root);

        // Backdrop: covers the menu behind and blocks clicks on it.
        Image backdrop = CreateUI("Backdrop", root.transform).gameObject.AddComponent<Image>();
        Stretch(backdrop.rectTransform);
        backdrop.color = BackdropColor;

        TextMeshProUGUI title = CreateText("Title", root.transform, "Settings", 96f, TextColor, TextAlignmentOptions.Center);
        if (titleFont != null) title.font = titleFont;
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(1000f, 120f));

        // Tab bar
        RectTransform tabBar = CreateUI("TabBar", root.transform);
        Place(tabBar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -210f), new Vector2(ContentWidth, 60f));
        var tabLayout = tabBar.gameObject.AddComponent<HorizontalLayoutGroup>();
        tabLayout.spacing = 24f;
        tabLayout.childAlignment = TextAnchor.MiddleCenter;
        tabLayout.childControlWidth = true;
        tabLayout.childControlHeight = true;
        tabLayout.childForceExpandWidth = false;
        tabLayout.childForceExpandHeight = false;

        // Pages
        RectTransform pages = CreateUI("Pages", root.transform);
        Place(pages, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -310f), new Vector2(ContentWidth, PagesHeight));

        var tabs = new List<SettingsTab>();
        tabs.Add(BuildControlsTab(pages));
        tabs.Add(BuildVideoTab(pages));
        tabs.Add(BuildAudioTab(pages));
        tabs.Add(BuildAccessibilityTab(pages));

        var tabButtons = new List<TabButton>();
        foreach (SettingsTab tab in tabs)
        {
            tabButtons.Add(CreateTabButton(tabBar, tab.Title));
        }
        for (int i = 0; i < tabs.Count; i++)
        {
            tabs[i].gameObject.SetActive(i == 0);
            tabButtons[i].SetActive(i == 0);
        }

        // Bottom buttons
        Button reset = CreateMenuButton(menuButtonPrefab, root.transform, "BtnResetTab", "Reset tab", new Vector2(-170f, 110f));
        Button back = CreateMenuButton(menuButtonPrefab, root.transform, "BtnBack", "Back", new Vector2(170f, 110f));

        // Input hints
        TextMeshProUGUI hints = CreateText("Hints", root.transform, KeyboardHints, 24f, MutedColor, TextAlignmentOptions.Center);
        Place(hints.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1600f, 40f));
        InputHints inputHints = hints.gameObject.AddComponent<InputHints>();
        SetString(inputHints, "keyboardMouseText", KeyboardHints);
        SetString(inputHints, "gamepadText", GamepadHints);

        // Wiring
        SetRef(menuPanel, "firstSelected", tabs[0].FirstSelected);
        SetList(settingsPanel, "tabs", tabs.ConvertAll(t => (Object)t));
        SetList(settingsPanel, "tabButtons", tabButtons.ConvertAll(t => (Object)t));
        SetRef(settingsPanel, "resetButton", reset);
        SetRef(settingsPanel, "backButton", back);
    }

    // ------------------------------------------------------------------ Tabs

    static SettingsTab BuildControlsTab(Transform pages)
    {
        RectTransform page = CreatePage(pages, "ControlsTab");
        SliderRow mouse = CreateSliderRow(page, "MouseSensitivity", "Mouse sensitivity");
        SliderRow stick = CreateSliderRow(page, "StickSensitivity", "Controller sensitivity");
        OptionRow invert = CreateOptionRow(page, "InvertY", "Invert camera Y");
        BindingListView list = CreateBindingList(page, 3);

        var tab = page.gameObject.AddComponent<ControlsSettingsTab>();
        SetupTab(tab, SettingsCategory.Controls, "Controls", mouse.GetComponent<Selectable>(), invert.GetComponent<Selectable>());
        SetRef(tab, "mouseSensitivity", mouse);
        SetRef(tab, "stickSensitivity", stick);
        SetRef(tab, "invertY", invert);
        SetRef(tab, "bindingList", list);
        return tab;
    }

    const float BindingRowHeight = 44f;
    const float BindingTextSize = 26f;
    const float KeyboardColumnX = 500f;
    const float GamepadColumnX = 840f;

    // Column header + scroll view filling the rest of the page. Rows are generated at runtime
    // from a hidden template row.
    static BindingListView CreateBindingList(RectTransform page, int rowsAbove)
    {
        const float HeaderHeight = 36f;
        float used = rowsAbove * RowHeight + rowsAbove * RowSpacing + HeaderHeight + RowSpacing;

        RectTransform header = CreateUI("ListHeader", page);
        header.gameObject.AddComponent<LayoutElement>().preferredHeight = HeaderHeight;
        CreateColumnText(header, "Action", "Action", 56f, 420f, 22f, MutedColor);
        CreateColumnText(header, "Keyboard", "Keyboard & Mouse", KeyboardColumnX, 320f, 22f, MutedColor);
        CreateColumnText(header, "Gamepad", "Controller", GamepadColumnX, 260f, 22f, MutedColor);

        // Scroll view
        RectTransform scroll = CreateUI("BindingList", page);
        var element = scroll.gameObject.AddComponent<LayoutElement>();
        element.preferredHeight = PagesHeight - used;
        var scrollRect = scroll.gameObject.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.inertia = false;
        scrollRect.scrollSensitivity = 30f;

        RectTransform viewport = CreateUI("Viewport", scroll);
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        // Invisible hit area so the mouse wheel scrolls anywhere over the list.
        viewport.gameObject.AddComponent<Image>().color = Invisible;

        RectTransform content = CreateUI("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 4f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scrollRect.viewport = viewport;
        scrollRect.content = content;

        // Hidden template row: Selectable (future rebind button) with the menu look.
        RectTransform row = CreateUI("RowTemplate", content);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = BindingRowHeight;
        row.gameObject.AddComponent<Image>().color = Invisible;

        Image skull = CreateUI("Skull", row).gameObject.AddComponent<Image>();
        skull.sprite = knobSprite;
        skull.color = AmberColor;
        skull.raycastTarget = false;
        Place(skull.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(26f, 26f));

        TextMeshProUGUI action = CreateColumnText(row, "Action", "Action", 56f, 420f, BindingTextSize, TextColor);
        TextMeshProUGUI keyboard = CreateColumnText(row, "Keyboard", "-", KeyboardColumnX, 320f, BindingTextSize, AmberColor);
        TextMeshProUGUI gamepad = CreateColumnText(row, "Gamepad", "-", GamepadColumnX, 260f, BindingTextSize, AmberColor);

        var selectable = row.gameObject.AddComponent<Selectable>();
        selectable.transition = Selectable.Transition.None;
        selectable.navigation = new Navigation { mode = Navigation.Mode.Vertical };
        MenuButton look = row.gameObject.AddComponent<MenuButton>();
        SetRef(look, "label", action);
        SetRef(look, "skull", skull);

        BindingRow bindingRow = row.gameObject.AddComponent<BindingRow>();
        SetRef(bindingRow, "actionText", action);
        SetRef(bindingRow, "keyboardText", keyboard);
        SetRef(bindingRow, "gamepadText", gamepad);
        row.gameObject.SetActive(false);

        BindingListView list = scroll.gameObject.AddComponent<BindingListView>();
        SetRef(list, "scrollRect", scrollRect);
        SetRef(list, "rowTemplate", bindingRow);
        return list;
    }

    // Left-aligned text in a fixed column; shrinks long key lists instead of overlapping.
    static TextMeshProUGUI CreateColumnText(Transform parent, string name, string text, float x, float width, float size, Color color)
    {
        TextMeshProUGUI tmp = CreateText(name, parent, text, size, color, TextAlignmentOptions.Left);
        tmp.enableAutoSizing = true;
        tmp.fontSizeMax = size;
        tmp.fontSizeMin = 16f;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        RectTransform rect = tmp.rectTransform;
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(x, 0f);
        rect.sizeDelta = new Vector2(width, 0f);
        return tmp;
    }

    static SettingsTab BuildVideoTab(Transform pages)
    {
        RectTransform page = CreatePage(pages, "VideoTab");
        OptionRow displayMode = CreateOptionRow(page, "DisplayMode", "Display mode");
        OptionRow resolution = CreateOptionRow(page, "Resolution", "Resolution");
        OptionRow vSync = CreateOptionRow(page, "VSync", "VSync");
        SliderRow gamma = CreateSliderRow(page, "Gamma", "Gamma");
        CreateGammaPreview(page, 4);

        var tab = page.gameObject.AddComponent<VideoSettingsTab>();
        SetupTab(tab, SettingsCategory.Video, "Video", displayMode.GetComponent<Selectable>(), gamma.GetComponent<Selectable>());
        SetRef(tab, "displayMode", displayMode);
        SetRef(tab, "resolution", resolution);
        SetRef(tab, "vSync", vSync);
        SetRef(tab, "gamma", gamma);
        return tab;
    }

    // Black box under the rows: very dark symbol + instruction. Outside the row layout.
    static void CreateGammaPreview(RectTransform page, int rowsAbove)
    {
        RectTransform box = CreateUI("GammaPreview", page);
        box.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        float top = rowsAbove * RowHeight + (rowsAbove - 1) * RowSpacing + 30f;
        Place(box, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -top), new Vector2(760f, 150f));
        Image background = box.gameObject.AddComponent<Image>();
        background.color = Color.black;
        background.raycastTarget = false;

        Image symbol = CreateUI("Symbol", box).gameObject.AddComponent<Image>();
        symbol.sprite = knobSprite;
        symbol.raycastTarget = false;
        Place(symbol.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(96f, 96f));

        TextMeshProUGUI hint = CreateText("Hint", box, "Adjust until the symbol is barely visible", 26f, MutedColor, TextAlignmentOptions.Left);
        Place(hint.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(170f, 0f), new Vector2(560f, 150f));

        GammaPreview preview = box.gameObject.AddComponent<GammaPreview>();
        SetRef(preview, "symbol", symbol);
    }

    static SettingsTab BuildAudioTab(Transform pages)
    {
        RectTransform page = CreatePage(pages, "AudioTab");
        SliderRow master = CreateSliderRow(page, "MasterVolume", "Master volume");
        SliderRow music = CreateSliderRow(page, "MusicVolume", "Music");
        SliderRow effects = CreateSliderRow(page, "EffectsVolume", "Effects");

        var tab = page.gameObject.AddComponent<AudioSettingsTab>();
        SetupTab(tab, SettingsCategory.Audio, "Audio", master.GetComponent<Selectable>(), effects.GetComponent<Selectable>());
        SetRef(tab, "master", master);
        SetRef(tab, "music", music);
        SetRef(tab, "effects", effects);
        return tab;
    }

    static SettingsTab BuildAccessibilityTab(Transform pages)
    {
        RectTransform page = CreatePage(pages, "AccessibilityTab");
        OptionRow subtitles = CreateOptionRow(page, "Subtitles", "Subtitles");
        OptionRow size = CreateOptionRow(page, "SubtitleSize", "Subtitle size");
        SliderRow background = CreateSliderRow(page, "SubtitleBackground", "Subtitle background");
        OptionRow speaker = CreateOptionRow(page, "SpeakerName", "Speaker names");

        var tab = page.gameObject.AddComponent<AccessibilitySettingsTab>();
        SetupTab(tab, SettingsCategory.Accessibility, "Accessibility", subtitles.GetComponent<Selectable>(), speaker.GetComponent<Selectable>());
        SetRef(tab, "subtitles", subtitles);
        SetRef(tab, "subtitleSize", size);
        SetRef(tab, "subtitleBackground", background);
        SetRef(tab, "speakerName", speaker);
        return tab;
    }

    static RectTransform CreatePage(Transform pages, string name)
    {
        RectTransform page = CreateUI(name, pages);
        Stretch(page);
        var layout = page.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = RowSpacing;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        return page;
    }

    static void SetupTab(SettingsTab tab, SettingsCategory category, string title, Selectable first, Selectable last)
    {
        var so = new SerializedObject(tab);
        so.FindProperty("category").enumValueIndex = (int)category;
        so.FindProperty("title").stringValue = title;
        so.FindProperty("firstSelected").objectReferenceValue = first;
        so.FindProperty("lastSelected").objectReferenceValue = last;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------ Rows

    // Row = full-width line: skull + label on the left, the control on the right.
    // The row object itself is the Selectable, so up/down moves row by row.
    static GameObject CreateRowBase(Transform page, string name, string label, out TextMeshProUGUI labelText, out Image skull)
    {
        RectTransform row = CreateUI(name, page);
        var element = row.gameObject.AddComponent<LayoutElement>();
        element.preferredHeight = RowHeight;

        // Invisible but hit by the mouse: hovering anywhere on the row selects it.
        Image hitArea = row.gameObject.AddComponent<Image>();
        hitArea.color = Invisible;

        skull = CreateUI("Skull", row).gameObject.AddComponent<Image>();
        skull.sprite = knobSprite;
        skull.color = AmberColor;
        skull.raycastTarget = false;
        Place(skull.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(32f, 32f));

        labelText = CreateText("Label", row, label, LabelSize, TextColor, TextAlignmentOptions.Left);
        Place(labelText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(56f, 0f), new Vector2(520f, RowHeight));
        return row.gameObject;
    }

    static void AddRowLook(GameObject row, Selectable selectable, TextMeshProUGUI label, Image skull)
    {
        selectable.transition = Selectable.Transition.None;
        selectable.navigation = new Navigation { mode = Navigation.Mode.Vertical };
        // Added after the Selectable, so MenuButton's [RequireComponent(Selectable)] finds it.
        MenuButton look = row.AddComponent<MenuButton>();
        SetRef(look, "label", label);
        SetRef(look, "skull", skull);
    }

    static SliderRow CreateSliderRow(Transform page, string name, string label)
    {
        GameObject row = CreateRowBase(page, name, label, out TextMeshProUGUI labelText, out Image skull);
        var slider = row.AddComponent<SettingsSlider>();

        RectTransform track = CreateUI("Track", row.transform);
        Place(track, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-140f, 0f), new Vector2(400f, 12f));
        track.gameObject.AddComponent<Image>().color = TrackColor;

        RectTransform fillArea = CreateUI("Fill Area", track);
        Stretch(fillArea);
        RectTransform fill = CreateUI("Fill", fillArea);
        Stretch(fill);
        Image fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.color = AmberColor;
        fillImage.raycastTarget = false;

        RectTransform handleArea = CreateUI("Handle Slide Area", track);
        Stretch(handleArea);
        RectTransform handle = CreateUI("Handle", handleArea);
        handle.sizeDelta = new Vector2(24f, 16f);
        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.sprite = knobSprite;
        handleImage.color = TextColor;

        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.value = 1f;

        TextMeshProUGUI value = CreateText("Value", row.transform, "100%", ValueSize, TextColor, TextAlignmentOptions.Right);
        Place(value.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(120f, RowHeight));

        AddRowLook(row, slider, labelText, skull);
        SliderRow sliderRow = row.AddComponent<SliderRow>();
        SetRef(sliderRow, "valueText", value);
        return sliderRow;
    }

    static OptionRow CreateOptionRow(Transform page, string name, string label)
    {
        GameObject row = CreateRowBase(page, name, label, out TextMeshProUGUI labelText, out Image skull);
        var selector = row.AddComponent<OptionSelector>();

        // Same horizontal span as the slider track (-540 .. -140 from the right edge).
        TextMeshProUGUI previous = CreateText("Previous", row.transform, "<", ValueSize, AmberColor, TextAlignmentOptions.Center);
        previous.richText = false;
        previous.raycastTarget = true;
        Place(previous.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-500f, 0f), new Vector2(40f, RowHeight));

        TextMeshProUGUI value = CreateText("Value", row.transform, "Medium", ValueSize, TextColor, TextAlignmentOptions.Center);
        Place(value.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(320f, RowHeight));

        TextMeshProUGUI next = CreateText("Next", row.transform, ">", ValueSize, AmberColor, TextAlignmentOptions.Center);
        next.richText = false;
        next.raycastTarget = true;
        Place(next.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-140f, 0f), new Vector2(40f, RowHeight));

        SetRef(selector, "valueText", value);
        SetRef(selector, "previousArrow", previous);
        SetRef(selector, "nextArrow", next);

        AddRowLook(row, selector, labelText, skull);
        return row.AddComponent<OptionRow>();
    }

    // ------------------------------------------------------------------ Tab bar / buttons

    static TabButton CreateTabButton(Transform tabBar, string title)
    {
        RectTransform rect = CreateUI("Tab" + title.Replace(" ", ""), tabBar);
        var element = rect.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = 250f;
        element.preferredHeight = 60f;

        Image hitArea = rect.gameObject.AddComponent<Image>();
        hitArea.color = Invisible;
        var button = rect.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        TextMeshProUGUI label = CreateText("Label", rect, title, LabelSize, MutedColor, TextAlignmentOptions.Center);
        Stretch(label.rectTransform);

        RectTransform underline = CreateUI("Underline", rect);
        underline.anchorMin = new Vector2(0.15f, 0f);
        underline.anchorMax = new Vector2(0.85f, 0f);
        underline.pivot = new Vector2(0.5f, 0f);
        underline.anchoredPosition = Vector2.zero;
        underline.sizeDelta = new Vector2(0f, 4f);
        Image underlineImage = underline.gameObject.AddComponent<Image>();
        underlineImage.color = AmberColor;
        underlineImage.raycastTarget = false;

        TabButton tab = rect.gameObject.AddComponent<TabButton>();
        SetRef(tab, "label", label);
        SetRef(tab, "underline", underlineImage);
        return tab;
    }

    static Button CreateMenuButton(GameObject prefab, Transform parent, string name, string text, Vector2 position)
    {
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.name = name;
        var rect = (RectTransform)instance.transform;
        Place(rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), position, new Vector2(300f, 64f));
        rect.localPosition = new Vector3(rect.localPosition.x, rect.localPosition.y, 0f);

        MenuButton look = instance.GetComponent<MenuButton>();
        if (look != null && look.Label != null)
        {
            look.Label.text = text;
        }

        // Automatic: left/right moves between Reset and Back, up goes to the rows.
        Button button = instance.GetComponent<Button>();
        button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
        return button;
    }

    // ------------------------------------------------------------------ Helpers

    static RectTransform CreateUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions alignment)
    {
        TextMeshProUGUI tmp = CreateUI(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        return tmp;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T component = go.GetComponent<T>();
        return component != null ? component : go.AddComponent<T>();
    }

    static void SetRef(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        SerializedProperty property = so.FindProperty(field);
        if (property == null)
        {
            Debug.LogError(LogPrefix + target.GetType().Name + " has no field '" + field + "'.");
            return;
        }
        property.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetString(Object target, string field, string value)
    {
        var so = new SerializedObject(target);
        SerializedProperty property = so.FindProperty(field);
        if (property == null)
        {
            Debug.LogError(LogPrefix + target.GetType().Name + " has no field '" + field + "'.");
            return;
        }
        property.stringValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetList(Object target, string field, List<Object> values)
    {
        var so = new SerializedObject(target);
        SerializedProperty property = so.FindProperty(field);
        if (property == null)
        {
            Debug.LogError(LogPrefix + target.GetType().Name + " has no field '" + field + "'.");
            return;
        }
        property.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
