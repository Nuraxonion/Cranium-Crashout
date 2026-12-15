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
    const string SkullIconPath = "Assets/Textures/UI/SkullIcon.png";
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

    // The Accessibility tab (subtitle options) is hidden until a dialogue/subtitle system reads its values.
    // Its code and saved keys stay; set this to true and rebuild the menus to bring it back.
    static readonly bool ShowAccessibilityTab = false; // readonly, not const: avoids an "unreachable code" warning
    const float PagesHeight = 570f;
    const float LabelSize = 34f;
    const float ValueSize = 30f;

    const string KeyboardHints = "W/S  Select      A/D  Change      Q/E  Tab      Esc  Back";
    const string GamepadHints = "D-Pad  Select / Change      LB/RB  Tab      B  Back";

    static Sprite knobSprite;
    static Sprite skullSprite;
    static TMP_FontAsset titleFont;

    [MenuItem("Tools/Cranium Crashout/Build Settings Panel")]
    static void Build()
    {
        GameObject menuButtonPrefab = LoadShared();
        if (menuButtonPrefab == null)
        {
            return;
        }
        BuildPrefab(PrefabPath, "SettingsPanel", root => BuildInto(root, menuButtonPrefab));
    }

    [MenuItem("Tools/Cranium Crashout/Build Pause Menu")]
    static void BuildPauseMenu()
    {
        GameObject menuButtonPrefab = LoadShared();
        if (menuButtonPrefab == null)
        {
            return;
        }
        GameObject settingsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (settingsPrefab == null)
        {
            Debug.LogError(LogPrefix + "Run Build Settings Panel first (" + PrefabPath + " is missing).");
            return;
        }
        GameObject loadGamePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LoadGameMenuPath);
        if (loadGamePrefab == null)
        {
            Debug.LogError(LogPrefix + "Run Build Load Game Menu first (" + LoadGameMenuPath + " is missing).");
            return;
        }
        BuildPrefab(PauseMenuPath, "PauseMenu", root => BuildPauseMenuInto(root, menuButtonPrefab, settingsPrefab, loadGamePrefab));
    }

    /// <summary>Loads what every builder needs. Returns the MenuButton prefab, or null on error.</summary>
    static GameObject LoadShared()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError(LogPrefix + "Exit Play mode first.");
            return null;
        }

        GameObject menuButtonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MenuButtonPath);
        if (menuButtonPrefab == null)
        {
            Debug.LogError(LogPrefix + "MenuButton prefab not found at " + MenuButtonPath);
            return null;
        }
        titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TitleFontPath);
        if (titleFont == null)
        {
            Debug.LogWarning(LogPrefix + "Title font not found at " + TitleFontPath + "; using the TMP default.");
        }
        knobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        skullSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SkullIconPath);
        if (skullSprite == null)
        {
            Debug.LogWarning(LogPrefix + "Skull icon not found at " + SkullIconPath + " (import it as Sprite); using the knob placeholder.");
            skullSprite = knobSprite;
        }
        return menuButtonPrefab;
    }

    /// <summary>
    /// Creates the prefab, or opens the existing one and rebuilds it (root and its components
    /// kept), then saves. Never touches an open scene.
    /// </summary>
    internal static void BuildPrefab(string path, string rootName, System.Action<GameObject> build, bool ui = true)
    {
        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
        Scene previewScene = default;
        GameObject root;
        if (exists)
        {
            root = PrefabUtility.LoadPrefabContents(path);
        }
        else
        {
            // Built in a preview scene so no open scene is touched.
            previewScene = EditorSceneManager.NewPreviewScene();
            root = ui ? new GameObject(rootName, typeof(RectTransform)) : new GameObject(rootName);
            SceneManager.MoveGameObjectToScene(root, previewScene);
        }

        try
        {
            build(root);
            PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
            if (saved)
            {
                Debug.Log(LogPrefix + (exists ? "Rebuilt " : "Created ") + path);
            }
            else
            {
                Debug.LogError(LogPrefix + "Saving " + path + " failed.");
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

    internal static void ClearChildren(GameObject root)
    {
        for (int i = root.transform.childCount - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
        }
    }

    // ------------------------------------------------------------------ Pause menu

    const string PauseMenuPath = PrefabFolder + "/PauseMenu.prefab";
    const int PauseCanvasSortOrder = 50; // above the HUD, below the loading screen (100)
    // Linear color space blends UI in linear light: alpha 0.93 looks like ~70% darker on screen
    // (0.7 only looked ~40% darker).
    static readonly Color DimColor = new Color(0f, 0f, 0f, 0.93f);
    static readonly Color DialogColor = new Color(0.08f, 0.07f, 0.06f, 0.97f);

    // PauseMenu (Canvas + PauseMenu, always active)
    // └ Menu (PanelNavigator; inactive until paused)
    //    ├ Dim, PauseRoot (MenuPanel: title, buttons, hints)
    //    ├ SettingsPanel (nested prefab, inactive)
    //    ├ LoadGameMenu (nested prefab; its panels inactive)
    //    └ ConfirmDialog (MenuPanel + ConfirmDialog, inactive)
    static void BuildPauseMenuInto(GameObject root, GameObject menuButtonPrefab, GameObject settingsPrefab, GameObject loadGamePrefab)
    {
        root.name = "PauseMenu";
        root.layer = LayerMask.NameToLayer("UI");
        ClearChildren(root);

        Canvas canvas = GetOrAdd<Canvas>(root);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = PauseCanvasSortOrder;
        CanvasScaler scaler = GetOrAdd<CanvasScaler>(root);
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        GetOrAdd<GraphicRaycaster>(root);
        PauseMenu pauseMenu = GetOrAdd<PauseMenu>(root);

        RectTransform menu = CreateUI("Menu", root.transform);
        Stretch(menu);
        PanelNavigator navigator = menu.gameObject.AddComponent<PanelNavigator>();

        Image dim = CreateUI("Dim", menu).gameObject.AddComponent<Image>();
        Stretch(dim.rectTransform);
        dim.color = DimColor;

        // Pause list, laid out like the main menu (title and buttons on the left).
        RectTransform pauseRoot = CreateUI("PauseRoot", menu);
        Stretch(pauseRoot);
        MenuPanel rootPanel = pauseRoot.gameObject.AddComponent<MenuPanel>();

        TextMeshProUGUI title = CreateText("Title", pauseRoot, "Paused", 110f, TextColor, TextAlignmentOptions.Left);
        if (titleFont != null) title.font = titleFont;
        Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(140f, 300f), new Vector2(900f, 140f));

        RectTransform list = CreateUI("ButtonList", pauseRoot);
        Place(list, new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(140f, 200f), new Vector2(600f, 500f));
        var listLayout = list.gameObject.AddComponent<VerticalLayoutGroup>();
        listLayout.spacing = 6f;
        listLayout.childAlignment = TextAnchor.UpperLeft;
        listLayout.childControlWidth = false;
        listLayout.childControlHeight = false;
        listLayout.childForceExpandWidth = false;
        listLayout.childForceExpandHeight = false;

        Button resume = CreateListButton(menuButtonPrefab, list, "BtnResume", "Resume");
        Button save = CreateListButton(menuButtonPrefab, list, "BtnSave", "Save");
        Button loadGame = CreateListButton(menuButtonPrefab, list, "BtnLoadGame", "Load game");
        Button reloadCheckpoint = CreateListButton(menuButtonPrefab, list, "BtnReloadCheckpoint", "Reload checkpoint");
        Button settings = CreateListButton(menuButtonPrefab, list, "BtnSettings", "Settings");
        Button controls = CreateListButton(menuButtonPrefab, list, "BtnControls", "Controls");
        Button mainMenu = CreateListButton(menuButtonPrefab, list, "BtnMainMenu", "Main menu");
        Button quit = CreateListButton(menuButtonPrefab, list, "BtnQuit", "Quit game");

        TextMeshProUGUI hints = CreateText("Hints", pauseRoot, "", 24f, MutedColor, TextAlignmentOptions.Center);
        Place(hints.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1600f, 40f));
        InputHints inputHints = hints.gameObject.AddComponent<InputHints>();
        SetString(inputHints, "keyboardMouseText", "W/S  Select      Enter  Confirm      Esc  Resume");
        SetString(inputHints, "gamepadText", "D-Pad  Select      A  Confirm      B / Start  Resume");
        hints.text = "W/S  Select      Enter  Confirm      Esc  Resume";

        SetRef(rootPanel, "firstSelected", resume);

        // "Game saved", right of the Save button (second row of the list).
        SaveToast toast = CreateSaveToast(pauseRoot, new Vector2(700f, 200f - 64f - 6f - 32f));

        // Settings: the same prefab as in the main menu.
        var settingsInstance = (GameObject)PrefabUtility.InstantiatePrefab(settingsPrefab, menu);
        var settingsRect = (RectTransform)settingsInstance.transform;
        Stretch(settingsRect);
        settingsRect.localPosition = Vector3.zero;
        settingsInstance.SetActive(false);

        // Load Game: the same prefab as in the main menu; asks before leaving the running game.
        var loadGameInstance = (GameObject)PrefabUtility.InstantiatePrefab(loadGamePrefab, menu);
        var loadGameRect = (RectTransform)loadGameInstance.transform;
        Stretch(loadGameRect);
        loadGameRect.localPosition = Vector3.zero;

        ConfirmDialog dialog = CreateConfirmDialog(menu, menuButtonPrefab);

        // Wiring
        SetRef(navigator, "rootPanel", rootPanel);
        SetRef(pauseMenu, "menuRoot", menu.gameObject);
        SetRef(pauseMenu, "navigator", navigator);
        SetRef(pauseMenu, "settingsPanel", settingsInstance.GetComponent<MenuPanel>());
        SetRef(pauseMenu, "confirmDialog", dialog);
        SetRef(pauseMenu, "saveToast", toast);
        SetRef(pauseMenu, "loadGameMenu", loadGameInstance.GetComponent<LoadGameMenu>());
        SetRef(pauseMenu, "resumeButton", resume);
        SetRef(pauseMenu, "saveButton", save);
        SetRef(pauseMenu, "loadGameButton", loadGame);
        SetRef(pauseMenu, "reloadCheckpointButton", reloadCheckpoint);
        SetRef(pauseMenu, "settingsButton", settings);
        SetRef(pauseMenu, "controlsButton", controls);
        SetRef(pauseMenu, "mainMenuButton", mainMenu);
        SetRef(pauseMenu, "quitButton", quit);

        // Hidden until paused (PauseMenu also does this in Awake).
        menu.gameObject.SetActive(false);

        // Outside "Menu", so it shows during gameplay (autosaves).
        CreateSaveIndicator(root.transform);
    }

    static SaveToast CreateSaveToast(Transform parent, Vector2 position)
    {
        RectTransform rect = CreateUI("SaveToast", parent);
        Place(rect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), position, new Vector2(400f, 50f));
        rect.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
        TextMeshProUGUI text = CreateText("Text", rect, "Game saved", LabelSize, AmberColor, TextAlignmentOptions.Left);
        Stretch(text.rectTransform);
        SaveToast toast = rect.gameObject.AddComponent<SaveToast>();
        SetRef(toast, "text", text);
        return toast;
    }

    // Bottom-right "Saving…" with a rolling skull icon.
    static void CreateSaveIndicator(Transform parent)
    {
        RectTransform rect = CreateUI("SaveIndicator", parent);
        Place(rect, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-50f, 40f), new Vector2(300f, 60f));
        CanvasGroup group = rect.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        TextMeshProUGUI text = CreateText("Text", rect, "Saving...", 28f, TextColor, TextAlignmentOptions.Right);
        text.rectTransform.anchorMin = new Vector2(0f, 0f);
        text.rectTransform.anchorMax = new Vector2(1f, 1f);
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = new Vector2(-64f, 0f);

        Image skull = CreateUI("Skull", rect).gameObject.AddComponent<Image>();
        skull.sprite = skullSprite;
        skull.color = AmberColor;
        skull.raycastTarget = false;
        Place(skull.rectTransform, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-24f, 0f), new Vector2(40f, 40f));

        SaveIndicator indicator = rect.gameObject.AddComponent<SaveIndicator>();
        SetRef(indicator, "skull", skull.rectTransform);
    }

    static Button CreateListButton(GameObject prefab, Transform list, string name, string text)
    {
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, list);
        instance.name = name;
        var rect = (RectTransform)instance.transform;
        rect.localPosition = new Vector3(rect.localPosition.x, rect.localPosition.y, 0f);
        MenuButton look = instance.GetComponent<MenuButton>();
        if (look != null && look.Label != null)
        {
            look.Label.text = text;
        }
        return instance.GetComponent<Button>();
    }

    static ConfirmDialog CreateConfirmDialog(Transform parent, GameObject menuButtonPrefab)
    {
        RectTransform dialogRoot = CreateUI("ConfirmDialog", parent);
        Stretch(dialogRoot);
        MenuPanel panel = dialogRoot.gameObject.AddComponent<MenuPanel>();
        ConfirmDialog dialog = dialogRoot.gameObject.AddComponent<ConfirmDialog>();

        // Darkens the menu behind and blocks clicks on it.
        Image shade = CreateUI("Shade", dialogRoot).gameObject.AddComponent<Image>();
        Stretch(shade.rectTransform);
        shade.color = new Color(0f, 0f, 0f, 0.6f);

        RectTransform box = CreateUI("Box", dialogRoot);
        Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 360f));
        box.gameObject.AddComponent<Image>().color = DialogColor;

        TextMeshProUGUI message = CreateText("Message", box, "Are you sure?", 34f, TextColor, TextAlignmentOptions.Center);
        message.textWrappingMode = TextWrappingModes.Normal;
        Place(message.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(800f, 170f));

        Button yes = CreateDialogButton(menuButtonPrefab, box, "BtnYes", "Yes", new Vector2(-150f, 50f));
        Button no = CreateDialogButton(menuButtonPrefab, box, "BtnNo", "No", new Vector2(150f, 50f));

        SetRef(panel, "firstSelected", no);
        SetRef(dialog, "messageText", message);
        SetRef(dialog, "yesButton", yes);
        SetRef(dialog, "noButton", no);
        dialogRoot.gameObject.SetActive(false);
        return dialog;
    }

    static Button CreateDialogButton(GameObject prefab, Transform parent, string name, string text, Vector2 position)
    {
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.name = name;
        var rect = (RectTransform)instance.transform;
        Place(rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), position, new Vector2(260f, 64f));
        rect.localPosition = new Vector3(rect.localPosition.x, rect.localPosition.y, 0f);
        MenuButton look = instance.GetComponent<MenuButton>();
        if (look != null && look.Label != null)
        {
            look.Label.text = text;
        }
        // Automatic: left/right between Yes and No (the menu behind is not interactable).
        Button button = instance.GetComponent<Button>();
        button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
        return button;
    }

    // ------------------------------------------------------------------ Load Game page

    const string LoadGameMenuPath = PrefabFolder + "/LoadGameMenu.prefab";
    const float SlotRowHeight = 112f;

    [MenuItem("Tools/Cranium Crashout/Build Load Game Menu")]
    static void BuildLoadGameMenu()
    {
        GameObject menuButtonPrefab = LoadShared();
        if (menuButtonPrefab == null)
        {
            return;
        }
        BuildPrefab(LoadGameMenuPath, "LoadGameMenu", root => BuildLoadGameMenuInto(root, menuButtonPrefab));
    }

    // LoadGameMenu (LoadGameMenu, always active; no Canvas: lives inside a menu canvas)
    // ├ List (MenuPanel, inactive): title, scroll list with RowTemplate, Back, hints
    // ├ SlotActions (MenuPanel + SaveSlotActions, inactive)
    // ├ NameDialog (MenuPanel + NameDialog, inactive)
    // └ ConfirmDialog (MenuPanel + ConfirmDialog, inactive)
    static void BuildLoadGameMenuInto(GameObject root, GameObject menuButtonPrefab)
    {
        root.name = "LoadGameMenu";
        root.layer = LayerMask.NameToLayer("UI");
        ClearChildren(root);
        Stretch((RectTransform)root.transform);
        LoadGameMenu menu = GetOrAdd<LoadGameMenu>(root);

        // List page
        RectTransform list = CreateUI("List", root.transform);
        Stretch(list);
        MenuPanel listPanel = list.gameObject.AddComponent<MenuPanel>();

        TextMeshProUGUI title = CreateText("Title", list, "Load Game", 90f, TextColor, TextAlignmentOptions.Center);
        if (titleFont != null) title.font = titleFont;
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1200f, 130f));

        ScrollRect scroll = CreateSlotList(list, out SaveSlotRow rowTemplate);

        Button back = CreateMenuButton(menuButtonPrefab, list, "BtnBack", "Back", new Vector2(0f, 110f));

        TextMeshProUGUI hints = CreateText("Hints", list, "", 24f, MutedColor, TextAlignmentOptions.Center);
        Place(hints.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1600f, 40f));
        InputHints inputHints = hints.gameObject.AddComponent<InputHints>();
        SetString(inputHints, "keyboardMouseText", "W/S  Select      Enter  Choose      Esc  Back");
        SetString(inputHints, "gamepadText", "D-Pad  Select      A  Choose      B  Back");
        hints.text = "W/S  Select      Enter  Choose      Esc  Back";

        SetRef(listPanel, "firstSelected", back);
        list.gameObject.SetActive(false);

        SaveSlotActions actions = CreateSlotActions(root.transform, menuButtonPrefab);
        NameDialog nameDialog = CreateNameDialog(root.transform, menuButtonPrefab);
        ConfirmDialog confirm = CreateConfirmDialog(root.transform, menuButtonPrefab);

        SetRef(menu, "listPanel", listPanel);
        SetRef(menu, "titleText", title);
        SetRef(menu, "scroll", scroll);
        SetRef(menu, "rowTemplate", rowTemplate);
        SetRef(menu, "backButton", back);
        SetRef(menu, "actions", actions);
        SetRef(menu, "nameDialog", nameDialog);
        SetRef(menu, "confirmDialog", confirm);
    }

    static ScrollRect CreateSlotList(RectTransform parent, out SaveSlotRow rowTemplate)
    {
        RectTransform scrollRoot = CreateUI("SlotList", parent);
        Place(scrollRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1220f, 700f));
        var scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = false;
        scroll.scrollSensitivity = 40f;

        RectTransform viewport = CreateUI("Viewport", scrollRoot);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.pivot = new Vector2(0.5f, 0.5f);
        viewport.offsetMin = Vector2.zero;
        viewport.offsetMax = new Vector2(-28f, 0f); // room for the scrollbar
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
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Thin scrollbar on the right (mouse); keyboard / gamepad scroll by selecting rows.
        RectTransform bar = CreateUI("Scrollbar", scrollRoot);
        bar.anchorMin = new Vector2(1f, 0f);
        bar.anchorMax = new Vector2(1f, 1f);
        bar.pivot = new Vector2(1f, 0.5f);
        bar.anchoredPosition = Vector2.zero;
        bar.sizeDelta = new Vector2(12f, 0f);
        bar.gameObject.AddComponent<Image>().color = TrackColor;
        Scrollbar scrollbar = bar.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
        RectTransform slidingArea = CreateUI("SlidingArea", bar);
        Stretch(slidingArea);
        Image handle = CreateUI("Handle", slidingArea).gameObject.AddComponent<Image>();
        Stretch(handle.rectTransform);
        handle.color = MutedColor;
        scrollbar.handleRect = handle.rectTransform;
        scrollbar.targetGraphic = handle;

        scroll.viewport = viewport;
        scroll.content = content;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

        rowTemplate = CreateSlotRow(content);
        rowTemplate.gameObject.SetActive(false);
        return scroll;
    }

    // RowTemplate: background (tinted by the Button), picture, name, details, slot number.
    static SaveSlotRow CreateSlotRow(Transform parent)
    {
        RectTransform row = CreateUI("RowTemplate", parent);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = SlotRowHeight;
        Image background = row.gameObject.AddComponent<Image>();
        background.color = Color.white;

        Button button = row.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.ColorTint;
        button.colors = new ColorBlock
        {
            normalColor = new Color(0.11f, 0.10f, 0.09f, 0.85f),
            highlightedColor = new Color(0.30f, 0.22f, 0.12f, 0.95f),
            pressedColor = new Color(0.42f, 0.30f, 0.15f, 1f),
            selectedColor = new Color(0.30f, 0.22f, 0.12f, 0.95f),
            disabledColor = new Color(0.08f, 0.075f, 0.07f, 0.55f),
            colorMultiplier = 1f,
            fadeDuration = 0.08f,
        };

        RawImage picture = CreateUI("Picture", row).gameObject.AddComponent<RawImage>();
        picture.raycastTarget = false;
        Place(picture.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(170f, 96f));

        TextMeshProUGUI name = CreateText("Name", row, "Empty slot", LabelSize, TextColor, TextAlignmentOptions.Left);
        name.overflowMode = TextOverflowModes.Ellipsis;
        Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(204f, 20f), new Vector2(820f, 46f));

        TextMeshProUGUI details = CreateText("Details", row, "", 26f, MutedColor, TextAlignmentOptions.Left);
        details.overflowMode = TextOverflowModes.Ellipsis;
        Place(details.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(204f, -24f), new Vector2(820f, 36f));

        TextMeshProUGUI slot = CreateText("SlotNumber", row, "00", 30f, MutedColor, TextAlignmentOptions.Right);
        Place(slot.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(90f, 50f));

        SaveSlotRow slotRow = row.gameObject.AddComponent<SaveSlotRow>();
        SetRef(slotRow, "picture", picture);
        SetRef(slotRow, "titleText", name);
        SetRef(slotRow, "detailsText", details);
        SetRef(slotRow, "slotText", slot);
        return slotRow;
    }

    static SaveSlotActions CreateSlotActions(Transform parent, GameObject menuButtonPrefab)
    {
        RectTransform dialogRoot = CreateUI("SlotActions", parent);
        Stretch(dialogRoot);
        MenuPanel panel = dialogRoot.gameObject.AddComponent<MenuPanel>();
        SaveSlotActions actions = dialogRoot.gameObject.AddComponent<SaveSlotActions>();

        Image shade = CreateUI("Shade", dialogRoot).gameObject.AddComponent<Image>();
        Stretch(shade.rectTransform);
        shade.color = new Color(0f, 0f, 0f, 0.6f);

        RectTransform box = CreateUI("Box", dialogRoot);
        Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 560f));
        box.gameObject.AddComponent<Image>().color = DialogColor;

        TextMeshProUGUI title = CreateText("Title", box, "Save", 40f, TextColor, TextAlignmentOptions.Center);
        title.overflowMode = TextOverflowModes.Ellipsis;
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(680f, 56f));
        TextMeshProUGUI details = CreateText("Details", box, "", 26f, MutedColor, TextAlignmentOptions.Center);
        Place(details.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(680f, 40f));

        Button load = CreateDialogButton(menuButtonPrefab, box, "BtnLoad", "Load", new Vector2(0f, 300f));
        Button rename = CreateDialogButton(menuButtonPrefab, box, "BtnRename", "Rename", new Vector2(0f, 220f));
        Button delete = CreateDialogButton(menuButtonPrefab, box, "BtnDelete", "Delete", new Vector2(0f, 140f));
        Button cancel = CreateDialogButton(menuButtonPrefab, box, "BtnCancel", "Cancel", new Vector2(0f, 40f));

        SetRef(panel, "firstSelected", load);
        SetRef(actions, "titleText", title);
        SetRef(actions, "detailsText", details);
        SetRef(actions, "loadButton", load);
        SetRef(actions, "renameButton", rename);
        SetRef(actions, "deleteButton", delete);
        SetRef(actions, "cancelButton", cancel);
        dialogRoot.gameObject.SetActive(false);
        return actions;
    }

    static NameDialog CreateNameDialog(Transform parent, GameObject menuButtonPrefab)
    {
        RectTransform dialogRoot = CreateUI("NameDialog", parent);
        Stretch(dialogRoot);
        MenuPanel panel = dialogRoot.gameObject.AddComponent<MenuPanel>();
        NameDialog dialog = dialogRoot.gameObject.AddComponent<NameDialog>();

        Image shade = CreateUI("Shade", dialogRoot).gameObject.AddComponent<Image>();
        Stretch(shade.rectTransform);
        shade.color = new Color(0f, 0f, 0f, 0.6f);

        RectTransform box = CreateUI("Box", dialogRoot);
        Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 380f));
        box.gameObject.AddComponent<Image>().color = DialogColor;

        TextMeshProUGUI title = CreateText("Title", box, "Name", 38f, TextColor, TextAlignmentOptions.Center);
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(800f, 56f));

        TMP_InputField input = CreateNameInput(box);

        Button ok = CreateDialogButton(menuButtonPrefab, box, "BtnOk", "OK", new Vector2(-150f, 40f));
        Button cancel = CreateDialogButton(menuButtonPrefab, box, "BtnCancel", "Cancel", new Vector2(150f, 40f));

        // Down from the field goes to OK; OK/Cancel up goes back to the field.
        input.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = ok };
        ok.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = input, selectOnRight = cancel };
        cancel.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = input, selectOnLeft = ok };

        SetRef(panel, "firstSelected", ok);
        SetRef(dialog, "titleText", title);
        SetRef(dialog, "input", input);
        SetRef(dialog, "okButton", ok);
        SetRef(dialog, "cancelButton", cancel);
        dialogRoot.gameObject.SetActive(false);
        return dialog;
    }

    static TMP_InputField CreateNameInput(Transform box)
    {
        GameObject field = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
        field.name = "NameInput";
        SetLayerRecursive(field.transform, LayerMask.NameToLayer("UI"));
        field.transform.SetParent(box, false);
        var rect = (RectTransform)field.transform;
        Place(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(720f, 72f));

        Image background = field.GetComponent<Image>();
        background.sprite = null;
        background.color = Color.white;

        TMP_InputField input = field.GetComponent<TMP_InputField>();
        input.transition = Selectable.Transition.ColorTint;
        input.colors = new ColorBlock
        {
            normalColor = new Color(0.16f, 0.15f, 0.13f, 1f),
            highlightedColor = new Color(0.24f, 0.19f, 0.12f, 1f),
            pressedColor = new Color(0.24f, 0.19f, 0.12f, 1f),
            selectedColor = new Color(0.30f, 0.22f, 0.12f, 1f),
            disabledColor = new Color(0.1f, 0.1f, 0.1f, 0.5f),
            colorMultiplier = 1f,
            fadeDuration = 0.08f,
        };
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.characterLimit = SaveManager.MaxNameLength;
        input.shouldActivateOnSelect = false; // gamepad: moving over it doesn't start typing
        input.restoreOriginalTextOnEscape = true;
        input.onFocusSelectAll = true;
        input.caretColor = TextColor;
        input.customCaretColor = true;
        input.selectionColor = new Color(1f, 0.69f, 0.28f, 0.45f);

        RectTransform textArea = input.textViewport;
        if (textArea != null)
        {
            textArea.offsetMin = new Vector2(20f, 8f);
            textArea.offsetMax = new Vector2(-20f, -8f);
        }
        if (input.textComponent != null)
        {
            input.textComponent.fontSize = 32f;
            input.textComponent.color = TextColor;
            input.textComponent.alignment = TextAlignmentOptions.Left;
        }
        if (input.placeholder is TMP_Text placeholder)
        {
            placeholder.text = "Name (optional)";
            placeholder.fontSize = 32f;
            placeholder.color = MutedColor;
            placeholder.fontStyle = FontStyles.Italic;
            placeholder.alignment = TextAlignmentOptions.Left;
        }
        input.pointSize = 32f;
        return input;
    }

    static void SetLayerRecursive(Transform target, int layer)
    {
        target.gameObject.layer = layer;
        foreach (Transform child in target)
        {
            SetLayerRecursive(child, layer);
        }
    }

    // ------------------------------------------------------------------ Main menu canvas

    const string MainMenuCanvasPath = PrefabFolder + "/MainMenuCanvas.prefab";
    const string CreditsRowPath = PrefabFolder + "/CreditsRow.prefab";
    const string CreditsHeadingPath = PrefabFolder + "/CreditsSectionHeading.prefab";
    const string CreditsDataPath = "Assets/ScriptableObject/UI/CreditsData.asset";
    const float MainButtonWidth = 400f;

    [MenuItem("Tools/Cranium Crashout/Build Main Menu Canvas")]
    static void BuildMainMenuCanvas()
    {
        GameObject menuButtonPrefab = LoadShared();
        if (menuButtonPrefab == null)
        {
            return;
        }
        GameObject settingsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        GameObject loadGamePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LoadGameMenuPath);
        if (settingsPrefab == null || loadGamePrefab == null)
        {
            Debug.LogError(LogPrefix + "Run Build Settings Panel and Build Load Game Menu first.");
            return;
        }
        var creditsRow = AssetDatabase.LoadAssetAtPath<CreditsRow>(CreditsRowPath);
        var creditsHeading = AssetDatabase.LoadAssetAtPath<TextMeshProUGUI>(CreditsHeadingPath);
        var creditsData = AssetDatabase.LoadAssetAtPath<CreditsData>(CreditsDataPath);
        if (creditsRow == null || creditsData == null)
        {
            Debug.LogError(LogPrefix + "Credits assets missing (" + CreditsRowPath + ", " + CreditsDataPath + ").");
            return;
        }
        BuildPrefab(MainMenuCanvasPath, "MainMenuCanvas", root =>
            BuildMainMenuInto(root, menuButtonPrefab, settingsPrefab, loadGamePrefab, creditsRow, creditsHeading, creditsData));
    }

    // MainMenuCanvas (Canvas + MainMenu + PanelNavigator)
    // ├ MenuRoot (MenuPanel): "Cranium" / "Crash-Out", divider, centered buttons, footer
    // ├ SettingsPanel (nested prefab, inactive)
    // ├ CreditsPanel (MenuPanel + CreditsPanel, inactive)
    // └ LoadGameMenu (nested prefab; loads without asking)
    static void BuildMainMenuInto(GameObject root, GameObject menuButtonPrefab, GameObject settingsPrefab,
        GameObject loadGamePrefab, CreditsRow creditsRow, TextMeshProUGUI creditsHeading, CreditsData creditsData)
    {
        root.name = "MainMenuCanvas";
        root.layer = LayerMask.NameToLayer("UI");
        ClearChildren(root);

        Canvas canvas = GetOrAdd<Canvas>(root);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 0;
        CanvasScaler scaler = GetOrAdd<CanvasScaler>(root);
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        // TextMeshPro needs these; set here so Unity doesn't add them as a scene override.
        canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
        GetOrAdd<GraphicRaycaster>(root);
        MainMenu mainMenu = GetOrAdd<MainMenu>(root);
        PanelNavigator navigator = GetOrAdd<PanelNavigator>(root);

        // Button page
        RectTransform menuRoot = CreateUI("MenuRoot", root.transform);
        Stretch(menuRoot);
        MenuPanel rootPanel = menuRoot.gameObject.AddComponent<MenuPanel>();

        TextMeshProUGUI title = CreateText("Title", menuRoot, "Cranium", 170f, TextColor, TextAlignmentOptions.Center);
        if (titleFont != null) title.font = titleFont;
        Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 340f), new Vector2(1200f, 190f));

        TextMeshProUGUI subtitle = CreateText("Subtitle", menuRoot, "Crash-Out", 84f, TextColor, TextAlignmentOptions.Center);
        if (titleFont != null) subtitle.font = titleFont;
        Place(subtitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 232f), new Vector2(1200f, 110f));

        Image divider = CreateUI("Divider", menuRoot).gameObject.AddComponent<Image>();
        divider.color = new Color(1f, 0.69f, 0.28f, 0.8f);
        divider.raycastTarget = false;
        Place(divider.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 168f), new Vector2(260f, 3f));

        RectTransform list = CreateUI("ButtonList", menuRoot);
        // x = -26.44: nudged left by eye so the button column looks centred (was a scene override from Sandbox).
        Place(list, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(-26.438992f, 130f), new Vector2(MainButtonWidth, 500f));
        var listLayout = list.gameObject.AddComponent<VerticalLayoutGroup>();
        listLayout.spacing = 6f;
        listLayout.childAlignment = TextAnchor.UpperCenter;
        listLayout.childControlWidth = false;
        listLayout.childControlHeight = false;
        listLayout.childForceExpandWidth = false;
        listLayout.childForceExpandHeight = false;
        list.gameObject.AddComponent<CanvasGroup>(); // MainMenu fades the list when switching between the main level and Start

        // Two levels in one list (MainMenu shows one at a time; hidden buttons take no space):
        // main = Start, Settings, Credits, Quit, Sandbox; Start = Continue, New Game, Load Game, Back.
        Button start = CreateMainButton(menuButtonPrefab, list, "BtnStart", "Start");
        Button continueButton = CreateMainButton(menuButtonPrefab, list, "BtnContinue", "Continue");
        Button newGame = CreateMainButton(menuButtonPrefab, list, "BtnNewGame", "New Game");
        Button loadGame = CreateMainButton(menuButtonPrefab, list, "BtnLoadGame", "Load Game");
        Button back = CreateMainButton(menuButtonPrefab, list, "BtnBack", "Back");
        Button settings = CreateMainButton(menuButtonPrefab, list, "BtnSettings", "Settings");
        Button credits = CreateMainButton(menuButtonPrefab, list, "BtnCredits", "Credits");
        Button quit = CreateMainButton(menuButtonPrefab, list, "BtnQuit", "Quit");
        Button sandbox = CreateMainButton(menuButtonPrefab, list, "BtnSandbox", "Sandbox (dev)");

        // Footer: version left, input hints centre, studio right.
        RectTransform footer = CreateUI("Footer", menuRoot);
        footer.anchorMin = new Vector2(0f, 0f);
        footer.anchorMax = new Vector2(1f, 0f);
        footer.pivot = new Vector2(0.5f, 0f);
        footer.anchoredPosition = new Vector2(0f, 24f);
        footer.sizeDelta = new Vector2(-80f, 40f);
        TextMeshProUGUI version = CreateText("Version", footer, "v0.0.0", 22f, MutedColor, TextAlignmentOptions.Left);
        Stretch(version.rectTransform);
        TextMeshProUGUI hints = CreateText("Hints", footer, "", 22f, MutedColor, TextAlignmentOptions.Center);
        Stretch(hints.rectTransform);
        InputHints inputHints = hints.gameObject.AddComponent<InputHints>();
        SetString(inputHints, "keyboardMouseText", "W/S  Navigate      Enter  Select      Esc  Back");
        SetString(inputHints, "gamepadText", "D-Pad  Navigate      A  Select      B  Back");
        hints.text = "W/S  Navigate      Enter  Select      Esc  Back";
        TextMeshProUGUI studio = CreateText("Studio", footer, creditsData.studioName, 22f, MutedColor, TextAlignmentOptions.Right);
        Stretch(studio.rectTransform);

        SetRef(rootPanel, "firstSelected", start);

        // Settings: the same prefab as in the pause menu.
        var settingsInstance = (GameObject)PrefabUtility.InstantiatePrefab(settingsPrefab, root.transform);
        var settingsRect = (RectTransform)settingsInstance.transform;
        Stretch(settingsRect);
        settingsRect.localPosition = Vector3.zero;
        settingsInstance.SetActive(false);

        MenuPanel creditsPanel = CreateCreditsPanel(root.transform, menuButtonPrefab, navigator, creditsRow, creditsHeading, creditsData);

        // Load Game: the same prefab as in the pause menu, but nothing to lose here: no question.
        var loadGameInstance = (GameObject)PrefabUtility.InstantiatePrefab(loadGamePrefab, root.transform);
        var loadGameRect = (RectTransform)loadGameInstance.transform;
        Stretch(loadGameRect);
        loadGameRect.localPosition = Vector3.zero;
        LoadGameMenu loadGameMenu = loadGameInstance.GetComponent<LoadGameMenu>();
        SetBool(loadGameMenu, "askBeforeLoading", false);

        // Wiring
        SetRef(navigator, "rootPanel", rootPanel);
        SetRef(mainMenu, "navigator", navigator);
        SetRef(mainMenu, "settingsPanel", settingsInstance.GetComponent<MenuPanel>());
        SetRef(mainMenu, "creditsPanel", creditsPanel);
        SetRef(mainMenu, "loadGameMenu", loadGameMenu);
        SetRef(mainMenu, "continueButton", continueButton);
        SetRef(mainMenu, "newGameButton", newGame);
        SetRef(mainMenu, "loadGameButton", loadGame);
        SetRef(mainMenu, "settingsButton", settings);
        SetRef(mainMenu, "creditsButton", credits);
        SetRef(mainMenu, "quitButton", quit);
        SetRef(mainMenu, "startButton", start);
        SetRef(mainMenu, "backButton", back);
        SetRef(mainMenu, "sandboxButton", sandbox);
        SetRef(mainMenu, "versionText", version);

        SyncTextSerialization(root);
    }

    // TextMeshPro fills its colour cache and style hash only when a text is first shown, so a scene
    // using the prefab would store them as overrides. Set them here for this prefab's own texts
    // (not the ones inside nested prefabs such as the buttons).
    static void SyncTextSerialization(GameObject root)
    {
        foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
        {
            if (PrefabUtility.IsPartOfPrefabInstance(text))
            {
                continue;
            }
            text.textStyle = TMP_Style.NormalStyle;
            var so = new SerializedObject(text);
            SerializedProperty color32 = so.FindProperty("m_fontColor32");
            if (color32 != null && color32.propertyType == SerializedPropertyType.Color)
            {
                color32.colorValue = text.color;
            }
            else if (color32 != null && color32.FindPropertyRelative("rgba") != null)
            {
                // stored as one packed number: alpha, blue, green, red (as in the scene file)
                Color32 c = text.color;
                color32.FindPropertyRelative("rgba").longValue = (long)((uint)c.a << 24 | (uint)c.b << 16 | (uint)c.g << 8 | c.r);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // List button with a centred label (the skull marker stays on the left).
    static Button CreateMainButton(GameObject prefab, Transform list, string name, string text)
    {
        Button button = CreateListButton(prefab, list, name, text);
        var rect = (RectTransform)button.transform;
        rect.sizeDelta = new Vector2(MainButtonWidth, rect.sizeDelta.y);
        MenuButton look = button.GetComponent<MenuButton>();
        if (look != null && look.Label != null)
        {
            look.Label.alignment = TextAlignmentOptions.Center;
        }
        return button;
    }

    // Same look as the old scene version: backdrop, "Credits", studio, generated rows, footer, Back.
    static MenuPanel CreateCreditsPanel(Transform parent, GameObject menuButtonPrefab, PanelNavigator navigator,
        CreditsRow creditsRow, TextMeshProUGUI creditsHeading, CreditsData creditsData)
    {
        RectTransform panelRect = CreateUI("CreditsPanel", parent);
        Stretch(panelRect);
        MenuPanel panel = panelRect.gameObject.AddComponent<MenuPanel>();
        CreditsPanel credits = panelRect.gameObject.AddComponent<CreditsPanel>();

        Image backdrop = CreateUI("Backdrop", panelRect).gameObject.AddComponent<Image>();
        Stretch(backdrop.rectTransform);
        backdrop.color = BackdropColor;

        RectTransform content = CreateUI("Content", panelRect);
        Place(content, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, 470f), new Vector2(1000f, 282f));
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 14f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TextMeshProUGUI heading = CreateText("Heading", content, "Credits", 96f, TextColor, TextAlignmentOptions.Center);
        if (titleFont != null) heading.font = titleFont;
        heading.gameObject.AddComponent<LayoutElement>().preferredHeight = 100f;

        TextMeshProUGUI subheading = CreateText("Subheading", content, creditsData.studioName, 36f, AmberColor, TextAlignmentOptions.Center);
        subheading.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;

        RectTransform rows = CreateUI("Rows", content);
        var rowsLayout = rows.gameObject.AddComponent<VerticalLayoutGroup>();
        rowsLayout.spacing = 6f;
        rowsLayout.childAlignment = TextAnchor.UpperCenter;
        rowsLayout.childControlWidth = true;
        rowsLayout.childControlHeight = true;
        rowsLayout.childForceExpandWidth = false;
        rowsLayout.childForceExpandHeight = false;

        TextMeshProUGUI footer = CreateText("Footer", content, "", 24f, MutedColor, TextAlignmentOptions.Center);
        footer.fontStyle = FontStyles.Italic;
        footer.gameObject.AddComponent<LayoutElement>().preferredHeight = 70f;

        Button back = CreateMenuButton(menuButtonPrefab, panelRect, "BtnBack", "Back", new Vector2(0f, 90f));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(back.onClick, navigator.Back);

        SetRef(panel, "firstSelected", back);
        SetRef(credits, "data", creditsData);
        SetRef(credits, "subheading", subheading);
        SetRef(credits, "footer", footer);
        SetRef(credits, "rowContainer", rows);
        SetRef(credits, "rowPrefab", creditsRow);
        SetRef(credits, "sectionHeadingPrefab", creditsHeading);
        panelRect.gameObject.SetActive(false);
        return panel;
    }

    static void SetBool(Object target, string field, bool value)
    {
        var so = new SerializedObject(target);
        SerializedProperty property = so.FindProperty(field);
        if (property == null)
        {
            Debug.LogError(LogPrefix + target.GetType().Name + " has no field '" + field + "'.");
            return;
        }
        property.boolValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------ Controls layout overlay

    const string ControlsLayoutPath = PrefabFolder + "/ControlsLayoutOverlay.prefab";
    const string PromptFolder = "Assets/Textures/UI/InputPrompts";
    const string PromptIconsPath = "Assets/ScriptableObject/UI/InputPromptIcons.asset";
    const int ControlsLayoutSortOrder = 60; // above the pause menu (50), below the loading screen (100)
    const float PromptIconSize = 64f;

    // Control path -> Kenney Input Prompts file name (Assets/Textures/UI/InputPrompts/<name>.png).
    static readonly string[,] PromptMap =
    {
        { "<Keyboard>/escape", "keyboard_escape" },
        { "<Keyboard>/tab", "keyboard_tab" },
        { "<Keyboard>/q", "keyboard_q" },
        { "<Keyboard>/w", "keyboard_w" },
        { "<Keyboard>/e", "keyboard_e" },
        { "<Keyboard>/r", "keyboard_r" },
        { "<Keyboard>/a", "keyboard_a" },
        { "<Keyboard>/s", "keyboard_s" },
        { "<Keyboard>/d", "keyboard_d" },
        { "<Keyboard>/f", "keyboard_f" },
        { "<Keyboard>/h", "keyboard_h" },
        { "<Keyboard>/f3", "keyboard_f3" },
        { "<Keyboard>/shift", "keyboard_shift" },
        { "<Keyboard>/leftShift", "keyboard_shift" },
        { "<Keyboard>/rightShift", "keyboard_shift" },
        { "<Keyboard>/ctrl", "keyboard_ctrl" },
        { "<Keyboard>/leftCtrl", "keyboard_ctrl" },
        { "<Keyboard>/rightCtrl", "keyboard_ctrl" },
        { "<Keyboard>/space", "keyboard_space" },
        { "<Mouse>/leftButton", "mouse_left" },
        { "<Mouse>/rightButton", "mouse_right" },
        { "<Mouse>/delta", "mouse_move" },
        { "<Mouse>/scroll", "mouse_scroll" },
        { "<Gamepad>/buttonSouth", "xbox_button_color_a" },
        { "<Gamepad>/buttonEast", "xbox_button_color_b" },
        { "<Gamepad>/buttonWest", "xbox_button_color_x" },
        { "<Gamepad>/buttonNorth", "xbox_button_color_y" },
        { "<Gamepad>/leftShoulder", "xbox_lb" },
        { "<Gamepad>/rightShoulder", "xbox_rb" },
        { "<Gamepad>/leftTrigger", "xbox_lt" },
        { "<Gamepad>/rightTrigger", "xbox_rt" },
        { "<Gamepad>/leftStick", "xbox_stick_l" },
        { "<Gamepad>/rightStick", "xbox_stick_r" },
        { "<Gamepad>/leftStickPress", "xbox_stick_l_press" },
        { "<Gamepad>/rightStickPress", "xbox_stick_r_press" },
        { "<Gamepad>/dpad", "xbox_dpad" },
        { "<Gamepad>/select", "xbox_button_view" },
        { "<Gamepad>/start", "xbox_button_menu" },
    };

    [MenuItem("Tools/Cranium Crashout/Build Controls Layout")]
    static void BuildControlsLayout()
    {
        GameObject menuButtonPrefab = LoadShared();
        if (menuButtonPrefab == null)
        {
            return;
        }
        if (!AssetDatabase.IsValidFolder(PromptFolder))
        {
            Debug.LogError(LogPrefix + "Kenney Input Prompts not found in " + PromptFolder);
            return;
        }
        ImportPromptsAsSprites();
        InputPromptIcons icons = BuildPromptIcons();
        if (icons == null)
        {
            return;
        }
        BuildPrefab(ControlsLayoutPath, "ControlsLayoutOverlay", root => BuildControlsLayoutInto(root, menuButtonPrefab, icons));
    }

    // UI sprites: no mipmaps, transparent edges clean, no compression blur on small icons.
    static void ImportPromptsAsSprites()
    {
        int changed = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { PromptFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                continue;
            }
            if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single
                && !importer.mipmapEnabled && importer.alphaIsTransparency
                && importer.textureCompression == TextureImporterCompression.Uncompressed)
            {
                continue;
            }
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            changed++;
        }
        if (changed > 0)
        {
            Debug.Log(LogPrefix + "Set " + changed + " input prompt textures to Sprite.");
        }
    }

    // Creates the icon set, or refills the existing one (its GUID stays, so references stay).
    static InputPromptIcons BuildPromptIcons()
    {
        var icons = AssetDatabase.LoadAssetAtPath<InputPromptIcons>(PromptIconsPath);
        if (icons == null)
        {
            icons = ScriptableObject.CreateInstance<InputPromptIcons>();
            AssetDatabase.CreateAsset(icons, PromptIconsPath);
        }

        icons.keyboardMouseIcon = LoadPrompt("keyboard");
        icons.gamepadIcon = LoadPrompt("controller_xboxseries");
        icons.entries.Clear();
        for (int i = 0; i < PromptMap.GetLength(0); i++)
        {
            Sprite sprite = LoadPrompt(PromptMap[i, 1]);
            if (sprite == null)
            {
                Debug.LogWarning(LogPrefix + "Missing prompt picture " + PromptMap[i, 1] + ".png; " + PromptMap[i, 0] + " will show as text.");
                continue;
            }
            icons.entries.Add(new InputPromptIcons.Entry { controlPath = PromptMap[i, 0], sprite = sprite });
        }
        EditorUtility.SetDirty(icons);
        AssetDatabase.SaveAssets();
        return icons;
    }

    static Sprite LoadPrompt(string fileName)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(PromptFolder + "/" + fileName + ".png");
    }

    // ControlsLayoutOverlay (Canvas + ControlsLayoutOverlay, always active)
    // └ Panel (MenuPanel; inactive until opened)
    //    ├ Backdrop, Title, TabBar {Keyboard & Mouse, Controller}
    //    ├ KeyboardMouseGrid, GamepadGrid (entries created at runtime)
    //    ├ EntryTemplate (inactive), Back button, Hints
    static void BuildControlsLayoutInto(GameObject root, GameObject menuButtonPrefab, InputPromptIcons icons)
    {
        root.name = "ControlsLayoutOverlay";
        root.layer = LayerMask.NameToLayer("UI");
        ClearChildren(root);

        Canvas canvas = GetOrAdd<Canvas>(root);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = ControlsLayoutSortOrder;
        CanvasScaler scaler = GetOrAdd<CanvasScaler>(root);
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        GetOrAdd<GraphicRaycaster>(root);
        ControlsLayoutOverlay overlay = GetOrAdd<ControlsLayoutOverlay>(root);

        RectTransform panelRect = CreateUI("Panel", root.transform);
        Stretch(panelRect);
        MenuPanel panel = panelRect.gameObject.AddComponent<MenuPanel>(); // adds the CanvasGroup

        // Covers whatever menu is behind and blocks clicks on it.
        Image backdrop = CreateUI("Backdrop", panelRect).gameObject.AddComponent<Image>();
        Stretch(backdrop.rectTransform);
        backdrop.color = DimColor;

        TextMeshProUGUI title = CreateText("Title", panelRect, "Controls", 96f, TextColor, TextAlignmentOptions.Center);
        if (titleFont != null) title.font = titleFont;
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(1000f, 120f));

        RectTransform tabBar = CreateUI("TabBar", panelRect);
        Place(tabBar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(1000f, 70f));
        var tabLayout = tabBar.gameObject.AddComponent<HorizontalLayoutGroup>();
        tabLayout.spacing = 40f;
        tabLayout.childAlignment = TextAnchor.MiddleCenter;
        tabLayout.childControlWidth = true;
        tabLayout.childControlHeight = true;
        tabLayout.childForceExpandWidth = false;
        tabLayout.childForceExpandHeight = false;
        TabButton keyboardTab = CreateIconTabButton(tabBar, "Keyboard & Mouse", icons.keyboardMouseIcon);
        TabButton gamepadTab = CreateIconTabButton(tabBar, "Controller", icons.gamepadIcon);
        keyboardTab.SetActive(true);
        gamepadTab.SetActive(false);

        RectTransform keyboardGrid = CreateEntryGrid(panelRect, "KeyboardMouseGrid");
        RectTransform gamepadGrid = CreateEntryGrid(panelRect, "GamepadGrid");
        gamepadGrid.gameObject.SetActive(false);

        ControlsLayoutEntry template = CreateLayoutEntry(panelRect);

        Button back = CreateMenuButton(menuButtonPrefab, panelRect, "BtnBack", "Back", new Vector2(0f, 110f));

        TextMeshProUGUI hints = CreateText("Hints", panelRect, "", 24f, MutedColor, TextAlignmentOptions.Center);
        Place(hints.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1600f, 40f));
        InputHints inputHints = hints.gameObject.AddComponent<InputHints>();
        SetString(inputHints, "keyboardMouseText", "Q/E  Switch view      Esc  Back");
        SetString(inputHints, "gamepadText", "LB/RB  Switch view      B  Back");
        hints.text = "Q/E  Switch view      Esc  Back";

        // Wiring
        SetRef(panel, "firstSelected", back);
        SetRef(overlay, "panel", panel);
        SetRef(overlay, "icons", icons);
        SetRef(overlay, "backButton", back);
        SetRef(overlay, "keyboardMouseTab", keyboardTab);
        SetRef(overlay, "gamepadTab", gamepadTab);
        SetRef(overlay, "keyboardMouseGrid", keyboardGrid);
        SetRef(overlay, "gamepadGrid", gamepadGrid);
        SetRef(overlay, "entryTemplate", template);

        panelRect.gameObject.SetActive(false);
    }

    static TabButton CreateIconTabButton(Transform tabBar, string title, Sprite icon)
    {
        TabButton tab = CreateTabButton(tabBar, title);
        var rect = (RectTransform)tab.transform;
        LayoutElement element = rect.GetComponent<LayoutElement>();
        element.preferredWidth = 420f;
        element.preferredHeight = 70f;

        Image image = CreateUI("Icon", rect).gameObject.AddComponent<Image>();
        image.sprite = icon;
        image.preserveAspect = true;
        image.raycastTarget = false;
        Place(image.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 4f), new Vector2(56f, 56f));

        RectTransform label = (RectTransform)rect.Find("Label");
        label.offsetMin = new Vector2(70f, label.offsetMin.y);
        return tab;
    }

    // Two columns, filled top to bottom, then left to right.
    static RectTransform CreateEntryGrid(Transform parent, string name)
    {
        RectTransform grid = CreateUI(name, parent);
        Place(grid, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(1720f, 580f));
        var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(840f, 80f);
        layout.spacing = new Vector2(40f, 12f);
        layout.startCorner = GridLayoutGroup.Corner.UpperLeft;
        layout.startAxis = GridLayoutGroup.Axis.Vertical;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 2;
        return grid;
    }

    // Entry: pictures right-aligned in a fixed column, the action name after them.
    static ControlsLayoutEntry CreateLayoutEntry(Transform parent)
    {
        RectTransform entryRect = CreateUI("EntryTemplate", parent);
        Place(entryRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840f, 80f));

        RectTransform iconRow = CreateUI("Icons", entryRect);
        iconRow.anchorMin = new Vector2(0f, 0f);
        iconRow.anchorMax = new Vector2(0f, 1f);
        iconRow.pivot = new Vector2(0f, 0.5f);
        iconRow.anchoredPosition = Vector2.zero;
        iconRow.sizeDelta = new Vector2(360f, 0f);
        var rowLayout = iconRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 6f;
        rowLayout.childAlignment = TextAnchor.MiddleRight;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = false;

        Image iconTemplate = CreateUI("IconTemplate", iconRow).gameObject.AddComponent<Image>();
        iconTemplate.preserveAspect = true;
        iconTemplate.raycastTarget = false;
        var iconElement = iconTemplate.gameObject.AddComponent<LayoutElement>();
        iconElement.preferredWidth = PromptIconSize;
        iconElement.preferredHeight = PromptIconSize;
        iconTemplate.gameObject.SetActive(false);

        TextMeshProUGUI textTemplate = CreateText("TextTemplate", iconRow, "/", ValueSize, AmberColor, TextAlignmentOptions.Center);
        textTemplate.richText = false;
        textTemplate.gameObject.SetActive(false);

        TextMeshProUGUI label = CreateText("Label", entryRect, "Action", LabelSize, TextColor, TextAlignmentOptions.Left);
        label.enableAutoSizing = true;
        label.fontSizeMax = LabelSize;
        label.fontSizeMin = 20f;
        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = new Vector2(0f, 0f);
        labelRect.anchorMax = new Vector2(1f, 1f);
        labelRect.pivot = new Vector2(0f, 0.5f);
        labelRect.offsetMin = new Vector2(390f, 0f);
        labelRect.offsetMax = Vector2.zero;

        ControlsLayoutEntry entry = entryRect.gameObject.AddComponent<ControlsLayoutEntry>();
        SetRef(entry, "label", label);
        SetRef(entry, "icons", iconRow);
        SetRef(entry, "iconTemplate", iconTemplate);
        SetRef(entry, "textTemplate", textTemplate);
        entryRect.gameObject.SetActive(false);
        return entry;
    }

    // ------------------------------------------------------------------ Settings panel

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
        if (ShowAccessibilityTab)
        {
            tabs.Add(BuildAccessibilityTab(pages));
        }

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
        OptionRow headLook = CreateOptionRow(page, "HeadCameraLooksAtBody", "Head camera looks at body");
        Button showLayout = CreateActionRow(page, "ShowLayout", "Controls layout", "Show");
        BindingListView list = CreateBindingList(page, 5); // 5 rows above it: 2 sliders, 2 options, Controls layout

        var tab = page.gameObject.AddComponent<ControlsSettingsTab>();
        SetupTab(tab, SettingsCategory.Controls, "Controls", mouse.GetComponent<Selectable>(), showLayout);
        SetRef(tab, "mouseSensitivity", mouse);
        SetRef(tab, "stickSensitivity", stick);
        SetRef(tab, "invertY", invert);
        SetRef(tab, "headCameraLooksAtBody", headLook);
        SetRef(tab, "showLayoutButton", showLayout);
        SetRef(tab, "bindingList", list);
        return tab;
    }

    // Row that does something on Submit/click: label on the left, action word on the right.
    static Button CreateActionRow(Transform page, string name, string label, string actionText)
    {
        GameObject row = CreateRowBase(page, name, label, out TextMeshProUGUI labelText, out Image skull);
        var button = row.AddComponent<Button>();

        TextMeshProUGUI value = CreateText("Value", row.transform, actionText + "  >", ValueSize, AmberColor, TextAlignmentOptions.Center);
        value.richText = false;
        Place(value.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(320f, RowHeight));

        AddRowLook(row, button, labelText, skull);
        return button;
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
        skull.sprite = skullSprite;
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
        skull.sprite = skullSprite;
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
