using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Pause menu for Zaphire First Surge — Pause A style navigation/options
/// (Resume / Options / Return to Main Menu / Quit) while keeping this game's
/// existing pause popup assets (dim, controls text, Main Menu button look).
/// How to Play pages use Kaboodle-style multi-part tutorial text.
/// </summary>
public class PausePopupUI : MonoBehaviour
{
    public static PausePopupUI Instance { get; private set; }
    public static bool IsPaused { get; private set; }

    enum Page
    {
        Main = 0,
        OptionsHub = 1,
        Audio = 2,
        Display = 3,
        Controls = 4,
        HowToPlay = 5
    }

    enum OptionKind
    {
        OpenPage,
        Back,
        Resume,
        ReturnMainMenu,
        ReturnTestRoom,
        ReturnHeadquarters,
        Quit,
        MusicVolume,
        MuteMusic,
        SfxVolume,
        MuteSfx,
        Fullscreen,
        Resolution,
        HowToNext,
        HowToPrev
    }

    sealed class MenuEntry
    {
        public Button button;
        public OptionKind kind;
        public Page targetPage;
        public Func<string> label;
    }

    [Header("UI References")]
    [Tooltip("Panel to show/hide while paused (e.g., the child with the controls text and buttons).")]
    public GameObject rootPanel;

    [Tooltip("TextMeshPro text that will display the controls table / How to Play pages.")]
    public TMP_Text controlsText;

    [Tooltip("Optional full-screen Image behind the popup to darken the game while paused.")]
    public Image dimBackgroundImage;

    [Range(0f, 1f)]
    [Tooltip("Alpha to use for the dim background when the pause popup is visible.")]
    public float dimAlpha = 0.6f;

    [Header("Navigation")]
    [Tooltip("Scene loaded when the player chooses Main Menu from pause (must match Build Settings).")]
    public string mainMenuSceneName = "Start Menu screen";

    [Tooltip("Scene loaded by Return to Test Room (must match Build Settings).")]
    public string testRoomSceneName = "Test room";

    [Tooltip("Scene loaded by Return to Headquarters (must match Build Settings).")]
    public string headquartersSceneName = "HQ lobby";

    [Tooltip("Existing Main Menu / Return button from the pause prefab (used as the button template).")]
    public Button mainMenuButton;

    [Header("Pause A style look")]
    [SerializeField] Color normalButtonColor = new Color(0.91f, 0.94f, 0.52f, 1f);
    [SerializeField] Color selectedButtonColor = new Color(0.89f, 0.70f, 0.04f, 1f);
    [SerializeField] float selectedScaleBonus = 0.12f;
    [SerializeField] Color outlineColor = new Color(1f, 0.95f, 0.35f, 1f);
    [SerializeField] Vector2 outlineDistance = new Vector2(2.5f, 2.5f);
    [SerializeField] float buttonSpacing = 48f;
    [SerializeField] [Range(0.1f, 1f)] float stickThreshold = 0.5f;
    [SerializeField] float menuInputCooldown = 0.18f;
    [SerializeField] [Range(0.01f, 0.25f)] float volumeStep = 0.05f;

    [System.Serializable]
    public class ControlEntry
    {
        public string action;
        public string keyboard;
        public string gamepad;
    }

    [Header("Controls (editable)")]
    [Tooltip("Rows for the controls table. Shown on the Controls options page.")]
    public ControlEntry[] controls;

    CanvasGroup _canvasGroupForHide;
    bool _useCanvasGroupToHide;
    PlayerControls _menuControls;
    bool _pagesBuilt;
    bool _layoutNormalized;
    bool _loadingScene;
    Page _currentPage = Page.Main;
    int _selectedIndex;
    float _nextMenuInputTime;
    float _lastToggleUnscaledTime = -999f;
    float _savedTimeScale = 1f;
    bool _moveUpHeld;
    bool _moveDownHeld;
    bool _moveLeftHeld;
    bool _moveRightHeld;
    int _resolutionIndex;
    Resolution[] _resolutionList = Array.Empty<Resolution>();
    readonly List<string> _howToParts = new List<string>(8);
    int _howToPartIndex;

    Button _resumeButton;
    Button _optionsButton;
    Button _testRoomButton;
    Button _headquartersButton;
    Button _quitButton;
    readonly List<MenuEntry> _activeEntries = new List<MenuEntry>(16);
    readonly List<MenuEntry> _mainEntries = new List<MenuEntry>(8);
    readonly List<MenuEntry> _optionsHubEntries = new List<MenuEntry>(8);
    readonly List<MenuEntry> _audioEntries = new List<MenuEntry>(8);
    readonly List<MenuEntry> _displayEntries = new List<MenuEntry>(8);
    readonly List<MenuEntry> _controlsPageEntries = new List<MenuEntry>(4);
    readonly List<MenuEntry> _howToPlayEntries = new List<MenuEntry>(4);
    readonly Dictionary<Button, Vector3> _buttonBaseScales = new Dictionary<Button, Vector3>();
    readonly List<GameObject> _generatedRoots = new List<GameObject>(16);

    void Awake()
    {
        if (Instance == null)
            Instance = this;
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        if (controls == null || controls.Length == 0)
        {
            controls = new[]
            {
                new ControlEntry { action = "Move", keyboard = "W A S D / Arrow keys", gamepad = "Left stick" },
                new ControlEntry { action = "Jump", keyboard = "Space / U", gamepad = "A (South)" },
                new ControlEntry { action = "Light Attack", keyboard = "M / I", gamepad = "X (West)" },
                new ControlEntry { action = "Heavy Attack", keyboard = "B / O", gamepad = "Y (North)" },
                new ControlEntry { action = "Dash", keyboard = "N / P", gamepad = "B (East)" },
                new ControlEntry { action = "Healing Core", keyboard = "Q / V (hold)", gamepad = "LB" },
                new ControlEntry { action = "Power Core", keyboard = "E / C (hold)", gamepad = "RB" },
                new ControlEntry { action = "Pause", keyboard = "Tab / Esc", gamepad = "Start" },
                new ControlEntry { action = "Menu Confirm", keyboard = "Dash / N / P", gamepad = "B (East)" },
                new ControlEntry { action = "Menu Back", keyboard = "Jump / Space", gamepad = "A (South)" },
            };
        }

        FixPauseCanvasSetup();
    }

    void OnEnable()
    {
        BuildControlsText();
    }

    void Start()
    {
        FixPauseCanvasSetup();

        if (rootPanel != null && rootPanel != gameObject)
        {
            rootPanel.SetActive(false);
        }
        else
        {
            _canvasGroupForHide = GetComponent<CanvasGroup>();
            if (_canvasGroupForHide == null)
                _canvasGroupForHide = gameObject.AddComponent<CanvasGroup>();
            _canvasGroupForHide.alpha = 0f;
            _canvasGroupForHide.blocksRaycasts = false;
            _canvasGroupForHide.interactable = false;
            _useCanvasGroupToHide = true;
        }

        if (dimBackgroundImage != null)
            dimBackgroundImage.raycastTarget = false;

        if (mainMenuButton == null)
            mainMenuButton = FindMainMenuButtonInChildren();

        EnsureEventSystem();
        EnsureMenuBuilt();
        SetPopupVisible(false);
        IsPaused = false;
        ClearUiSelectionIfUnderThisMenu();
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        TeardownMenuInput();
        UnwireAll();
    }

    /// <summary>Leaves the level and loads the main / start menu scene.</summary>
    public void GoToMainMenu() => LoadPauseDestination(mainMenuSceneName, "mainMenuSceneName");

    /// <summary>Leaves the level and loads the Test room scene.</summary>
    public void GoToTestRoom() => LoadPauseDestination(testRoomSceneName, "testRoomSceneName");

    /// <summary>Leaves the level and loads the Headquarters / HQ lobby scene.</summary>
    public void GoToHeadquarters() => LoadPauseDestination(headquartersSceneName, "headquartersSceneName");

    void LoadPauseDestination(string sceneName, string fieldLabel)
    {
        if (_loadingScene) return;
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogWarning($"[PausePopupUI] {fieldLabel} is empty.");
            return;
        }

        _loadingScene = true;
        IsPaused = false;
        SetPopupVisible(false);
        Time.timeScale = _savedTimeScale > 0f ? _savedTimeScale : 1f;
        TeardownMenuInput();
        ClearUiSelectionIfUnderThisMenu();
        ScreenFader.LoadScene(sceneName);
    }

    public void TogglePause()
    {
        // Tab + Esc + Start can hit both CombatStyleMenu and Pause in one frame.
        if (Time.unscaledTime - _lastToggleUnscaledTime < 0.2f)
            return;
        _lastToggleUnscaledTime = Time.unscaledTime;

        if (IsPaused) ResumeFromPause();
        else EnterPause();
    }

    void EnterPause()
    {
        if (IsPaused || _loadingScene) return;

        // Don't stack pause on top of an active Game Over popup.
        GameOverPopupUI gameOver = FindFirstObjectByType<GameOverPopupUI>();
        if (gameOver != null)
        {
            CanvasGroup goCanvas = gameOver.GetComponent<CanvasGroup>();
            if (goCanvas != null && goCanvas.blocksRaycasts && goCanvas.alpha > 0.01f)
                return;
        }

        FixPauseCanvasSetup();
        EnsureMenuBuilt();
        IsPaused = true;
        _savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        ClearUiSelectionIfUnderThisMenu();
        SetPopupVisible(true);
        ShowPage(Page.Main);
        Time.timeScale = 0f;
        SetupMenuInput();
        ConsumeMenuInputCooldown();
        RefreshMenuHighlight();
    }

    void ResumeFromPause()
    {
        if (!IsPaused) return;
        ForceClose(resumeTime: true);
    }

    void ForceClose(bool resumeTime)
    {
        IsPaused = false;
        ShowPage(Page.Main, refreshHighlight: false);
        SetPopupVisible(false);
        ResetAllButtonVisuals();
        TeardownMenuInput();
        ClearUiSelectionIfUnderThisMenu();
        if (resumeTime)
            Time.timeScale = _savedTimeScale > 0f ? _savedTimeScale : 1f;
    }

    void FixPauseCanvasSetup()
    {
        Canvas canvas = GetComponent<Canvas>();
        if (canvas == null)
            canvas = GetComponentInParent<Canvas>();
        if (canvas == null)
            return;

        Camera main = Camera.main;
        if (main != null)
            HudCanvasCameraSync.BindCanvasToCamera(canvas, main);
        else if (canvas.renderMode == RenderMode.ScreenSpaceCamera && canvas.worldCamera == null)
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        if (canvas.sortingOrder < 100)
            canvas.sortingOrder = 100;

        Canvas.ForceUpdateCanvases();
    }

    void EnsureMenuBuilt()
    {
        if (_pagesBuilt) return;
        if (mainMenuButton == null)
            mainMenuButton = FindMainMenuButtonInChildren();
        if (mainMenuButton == null)
        {
            Debug.LogWarning("[PausePopupUI] No Main Menu button found; Pause A-style menu cannot build.");
            return;
        }

        _pagesBuilt = true;
        DisableAutomaticNavigation(mainMenuButton);
        NormalizePauseLayout();

        // Existing prefab button becomes "Return to Main Menu".
        SetButtonLabel(mainMenuButton, "Return to Main Menu");
        mainMenuButton.onClick.RemoveAllListeners();

        _resumeButton = CloneButton(mainMenuButton, "Resume Button", "Resume");
        _optionsButton = CloneButton(mainMenuButton, "Options Button", "Options");
        _testRoomButton = CloneButton(mainMenuButton, "Test Room Button", "Return to Test Room");
        _headquartersButton = CloneButton(mainMenuButton, "Headquarters Button", "Return to Headquarters");
        _quitButton = CloneButton(mainMenuButton, "Quit Game Button", "Quit Game");

        LayoutMainButtons();
        BuildMainEntries();
        BuildOptionsHubPage();
        BuildAudioPage();
        BuildDisplayPage();
        BuildControlsPage();
        BuildHowToPlayPage();
        ShowPage(Page.Main, refreshHighlight: false);
        SetEntriesActive(_mainEntries, false);
    }

    /// <summary>
    /// Prefab authored Main Menu at y≈-488 and controls text with a huge margin,
    /// which pushed buttons / copy off-camera. Recenter into a readable 1080p frame.
    /// </summary>
    void NormalizePauseLayout()
    {
        if (_layoutNormalized) return;
        _layoutNormalized = true;

        RectTransform rootRt = transform as RectTransform;
        if (rootRt == null)
        {
            // Prefab root is a plain Transform; keep local XY near origin for camera framing.
            Vector3 lp = transform.localPosition;
            if (Mathf.Abs(lp.x) > 2f || Mathf.Abs(lp.y) > 2f)
                transform.localPosition = new Vector3(0f, 0f, 0f);
        }

        if (mainMenuButton != null)
        {
            RectTransform btnRt = mainMenuButton.transform as RectTransform;
            if (btnRt != null)
            {
                btnRt.anchorMin = new Vector2(0.5f, 0.5f);
                btnRt.anchorMax = new Vector2(0.5f, 0.5f);
                btnRt.pivot = new Vector2(0.5f, 0.5f);
                btnRt.anchoredPosition = new Vector2(0f, -36f);
                if (btnRt.sizeDelta.x < 220f)
                    btnRt.sizeDelta = new Vector2(280f, Mathf.Max(36f, btnRt.sizeDelta.y));
            }

            TMP_Text btnLabel = mainMenuButton.GetComponentInChildren<TMP_Text>(true);
            if (btnLabel != null)
            {
                btnLabel.enableAutoSizing = true;
                btnLabel.fontSizeMin = 18f;
                btnLabel.fontSizeMax = 28f;
                btnLabel.fontSize = 24f;
            }
        }

        if (controlsText != null)
        {
            RectTransform textRt = controlsText.rectTransform;
            textRt.anchorMin = new Vector2(0.5f, 0.5f);
            textRt.anchorMax = new Vector2(0.5f, 0.5f);
            textRt.pivot = new Vector2(0.5f, 0.5f);
            textRt.anchoredPosition = new Vector2(0f, 110f);
            textRt.sizeDelta = new Vector2(860f, 420f);
            controlsText.margin = Vector4.zero;
            controlsText.enableAutoSizing = true;
            controlsText.fontSizeMin = 18f;
            controlsText.fontSizeMax = 30f;
            controlsText.fontSize = 26f;
            controlsText.alignment = TextAlignmentOptions.TopLeft;
            controlsText.richText = true;
            controlsText.overflowMode = TextOverflowModes.Overflow;
            controlsText.gameObject.SetActive(false);
        }

        if (dimBackgroundImage != null)
        {
            RectTransform dimRt = dimBackgroundImage.rectTransform;
            dimRt.anchorMin = Vector2.zero;
            dimRt.anchorMax = Vector2.one;
            dimRt.offsetMin = Vector2.zero;
            dimRt.offsetMax = Vector2.zero;
            dimRt.anchoredPosition = Vector2.zero;
        }
    }

    void LayoutMainButtons()
    {
        float spacing = Mathf.Max(36f, buttonSpacing);
        // Center 6-button stack around origin so everything stays in camera.
        PlaceButton(_resumeButton, spacing * 2.5f);
        PlaceButton(_optionsButton, spacing * 1.5f);
        PlaceButton(_testRoomButton, spacing * 0.5f);
        PlaceButton(_headquartersButton, -spacing * 0.5f);
        PlaceButton(mainMenuButton, -spacing * 1.5f);
        PlaceButton(_quitButton, -spacing * 2.5f);
    }

    void BuildMainEntries()
    {
        _mainEntries.Clear();
        AddEntry(_mainEntries, _resumeButton, OptionKind.Resume, () => "Resume");
        AddEntry(_mainEntries, _optionsButton, OptionKind.OpenPage, () => "Options", Page.OptionsHub);
        AddEntry(_mainEntries, _testRoomButton, OptionKind.ReturnTestRoom, () => "Return to Test Room");
        AddEntry(_mainEntries, _headquartersButton, OptionKind.ReturnHeadquarters, () => "Return to Headquarters");
        AddEntry(_mainEntries, mainMenuButton, OptionKind.ReturnMainMenu, () => "Return to Main Menu");
        AddEntry(_mainEntries, _quitButton, OptionKind.Quit, () => "Quit Game");
        WireEntries(_mainEntries);
    }

    void BuildOptionsHubPage()
    {
        _optionsHubEntries.Clear();
        float spacing = Mathf.Max(40f, buttonSpacing);
        float top = spacing * 2f;
        Button audio = MakePageButton("Options Audio Button", "Audio", top);
        Button display = MakePageButton("Options Display Button", "Display", top - spacing);
        Button controlsBtn = MakePageButton("Options Controls Button", "Controls", top - spacing * 2f);
        Button howTo = MakePageButton("Options How To Play Button", "How to Play", top - spacing * 3f);
        Button back = MakePageButton("Options Hub Back Button", "Back", top - spacing * 4f);

        AddEntry(_optionsHubEntries, audio, OptionKind.OpenPage, () => "Audio", Page.Audio);
        AddEntry(_optionsHubEntries, display, OptionKind.OpenPage, () => "Display", Page.Display);
        AddEntry(_optionsHubEntries, controlsBtn, OptionKind.OpenPage, () => "Controls", Page.Controls);
        AddEntry(_optionsHubEntries, howTo, OptionKind.OpenPage, () => "How to Play", Page.HowToPlay);
        AddEntry(_optionsHubEntries, back, OptionKind.Back, () => "Back", Page.Main);
        WireEntries(_optionsHubEntries);
        SetEntriesActive(_optionsHubEntries, false);
    }

    void BuildAudioPage()
    {
        _audioEntries.Clear();
        float spacing = Mathf.Max(40f, buttonSpacing);
        float top = spacing * 2f;
        Button musicVol = MakePageButton("Music Volume Button", "Music Volume", top);
        Button musicMute = MakePageButton("Mute Music Button", "Mute Music", top - spacing);
        Button sfxVol = MakePageButton("Sfx Volume Button", "SFX Volume", top - spacing * 2f);
        Button sfxMute = MakePageButton("Mute Sfx Button", "Mute SFX", top - spacing * 3f);
        Button back = MakePageButton("Audio Back Button", "Back", top - spacing * 4f);

        AddEntry(_audioEntries, musicVol, OptionKind.MusicVolume, MusicVolumeLabel);
        AddEntry(_audioEntries, musicMute, OptionKind.MuteMusic, MuteMusicLabel);
        AddEntry(_audioEntries, sfxVol, OptionKind.SfxVolume, SfxVolumeLabel);
        AddEntry(_audioEntries, sfxMute, OptionKind.MuteSfx, MuteSfxLabel);
        AddEntry(_audioEntries, back, OptionKind.Back, () => "Back", Page.OptionsHub);
        WireEntries(_audioEntries);
        SetEntriesActive(_audioEntries, false);
    }

    void BuildDisplayPage()
    {
        _displayEntries.Clear();
        _resolutionList = GameSettings.SupportsResolutionList
            ? GameSettings.GetSortedResolutions()
            : Array.Empty<Resolution>();
        _resolutionIndex = GameSettings.FindClosestResolutionIndex(_resolutionList);

        float spacing = Mathf.Max(40f, buttonSpacing);
        float y = spacing;
        Button fullscreen = MakePageButton("Fullscreen Button", "Fullscreen", y);
        y -= spacing;
        Button resolution = null;
        if (GameSettings.SupportsResolutionList && _resolutionList.Length > 0)
        {
            resolution = MakePageButton("Resolution Button", "Resolution", y);
            y -= spacing;
        }
        Button back = MakePageButton("Display Back Button", "Back", y);

        AddEntry(_displayEntries, fullscreen, OptionKind.Fullscreen, FullscreenLabel);
        if (resolution != null)
            AddEntry(_displayEntries, resolution, OptionKind.Resolution, ResolutionLabel);
        AddEntry(_displayEntries, back, OptionKind.Back, () => "Back", Page.OptionsHub);
        WireEntries(_displayEntries);
        SetEntriesActive(_displayEntries, false);
    }

    void BuildControlsPage()
    {
        _controlsPageEntries.Clear();
        float spacing = Mathf.Max(40f, buttonSpacing);
        Button back = MakePageButton("Controls Back Button", "Back", -spacing * 4.2f);
        AddEntry(_controlsPageEntries, back, OptionKind.Back, () => "Back", Page.OptionsHub);
        WireEntries(_controlsPageEntries);
        SetEntriesActive(_controlsPageEntries, false);
    }

    void BuildHowToPlayPage()
    {
        _howToPlayEntries.Clear();
        float spacing = Mathf.Max(40f, buttonSpacing);
        Button next = MakePageButton("How To Next Button", "Next", -spacing * 3.6f);
        Button back = MakePageButton("How To Back Button", "Back", -spacing * 4.6f);
        AddEntry(_howToPlayEntries, next, OptionKind.HowToNext, () => "Next");
        AddEntry(_howToPlayEntries, back, OptionKind.HowToPrev, () => "Back");
        WireEntries(_howToPlayEntries);
        SetEntriesActive(_howToPlayEntries, false);
    }

    Button MakePageButton(string objectName, string label, float localY)
    {
        Button button = CloneButton(mainMenuButton, objectName, label);
        PlaceButton(button, localY);
        button.gameObject.SetActive(false);
        _generatedRoots.Add(button.gameObject);
        return button;
    }

    Button CloneButton(Button template, string objectName, string label)
    {
        GameObject clone = Instantiate(template.gameObject, template.transform.parent);
        clone.name = objectName;
        clone.SetActive(true);

        Button button = clone.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        Outline outline = clone.GetComponent<Outline>();
        if (outline != null)
            outline.enabled = false;

        SetButtonLabel(button, label);
        DisableAutomaticNavigation(button);
        _buttonBaseScales[button] = button.transform.localScale;
        BringButtonInFront(button);
        return button;
    }

    static void PlaceButton(Button button, float localY)
    {
        if (button == null) return;
        RectTransform rt = button.transform as RectTransform;
        if (rt == null) return;
        Vector2 pos = rt.anchoredPosition;
        pos.x = 0f;
        pos.y = localY;
        rt.anchoredPosition = pos;

        Vector3 lp = rt.localPosition;
        lp.z = 0f;
        rt.localPosition = lp;
    }

    static void BringButtonInFront(Button button)
    {
        if (button == null) return;
        button.transform.SetAsLastSibling();
        DisableAutomaticNavigation(button);
    }

    static void DisableAutomaticNavigation(Button button)
    {
        if (button == null) return;
        Navigation nav = button.navigation;
        nav.mode = Navigation.Mode.None;
        button.navigation = nav;
    }

    static void SetButtonLabel(Button button, string text)
    {
        if (button == null) return;
        TMP_Text tmp = button.GetComponentInChildren<TMP_Text>(true);
        if (tmp != null)
        {
            tmp.text = text ?? string.Empty;
            return;
        }
        Text legacy = button.GetComponentInChildren<Text>(true);
        if (legacy != null)
            legacy.text = text ?? string.Empty;
    }

    void AddEntry(List<MenuEntry> list, Button button, OptionKind kind, Func<string> label, Page targetPage = Page.Main)
    {
        if (button == null || list == null) return;
        list.Add(new MenuEntry { button = button, kind = kind, targetPage = targetPage, label = label });
        if (!_buttonBaseScales.ContainsKey(button))
            _buttonBaseScales[button] = button.transform.localScale;
    }

    void WireEntries(List<MenuEntry> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            MenuEntry entry = list[i];
            if (entry.button == null) continue;
            entry.button.onClick.RemoveAllListeners();
            MenuEntry captured = entry;
            entry.button.onClick.AddListener(() => ActivateEntry(captured));
        }
    }

    void UnwireAll()
    {
        UnwireList(_mainEntries);
        UnwireList(_optionsHubEntries);
        UnwireList(_audioEntries);
        UnwireList(_displayEntries);
        UnwireList(_controlsPageEntries);
        UnwireList(_howToPlayEntries);
    }

    static void UnwireList(List<MenuEntry> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].button != null)
                list[i].button.onClick.RemoveAllListeners();
        }
    }

    static void SetEntriesActive(List<MenuEntry> list, bool active)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].button != null)
                list[i].button.gameObject.SetActive(active);
        }
    }

    void ShowPage(Page page, bool refreshHighlight = true)
    {
        _currentPage = page;
        SetEntriesActive(_mainEntries, page == Page.Main);
        SetEntriesActive(_optionsHubEntries, page == Page.OptionsHub);
        SetEntriesActive(_audioEntries, page == Page.Audio);
        SetEntriesActive(_displayEntries, page == Page.Display);
        SetEntriesActive(_controlsPageEntries, page == Page.Controls);
        SetEntriesActive(_howToPlayEntries, page == Page.HowToPlay);

        bool showBody = page == Page.Controls || page == Page.HowToPlay;
        if (controlsText != null)
            controlsText.gameObject.SetActive(showBody);

        if (page == Page.Controls)
            BuildControlsText();
        else if (page == Page.HowToPlay)
            BeginHowToPlay();

        _activeEntries.Clear();
        List<MenuEntry> source = page switch
        {
            Page.OptionsHub => _optionsHubEntries,
            Page.Audio => _audioEntries,
            Page.Display => _displayEntries,
            Page.Controls => _controlsPageEntries,
            Page.HowToPlay => _howToPlayEntries,
            _ => _mainEntries
        };
        for (int i = 0; i < source.Count; i++)
        {
            if (source[i].button != null && source[i].button.gameObject.activeInHierarchy)
                _activeEntries.Add(source[i]);
        }

        _selectedIndex = 0;
        RefreshAllDynamicLabels();
        if (refreshHighlight)
            RefreshMenuHighlight();
    }

    void BeginHowToPlay()
    {
        _howToParts.Clear();
        _howToParts.AddRange(ZaphireHowToPlayContent.BuildParts());
        _howToPartIndex = 0;
        RefreshHowToPlayText();
    }

    void AdvanceHowToPlay()
    {
        if (_howToParts.Count == 0)
        {
            BeginHowToPlay();
            return;
        }

        if (_howToPartIndex >= _howToParts.Count - 1)
        {
            ShowPage(Page.OptionsHub);
            return;
        }

        _howToPartIndex++;
        RefreshHowToPlayText();
        RefreshMenuHighlight();
    }

    void RetreatHowToPlay()
    {
        if (_howToPartIndex <= 0)
        {
            ShowPage(Page.OptionsHub);
            return;
        }

        _howToPartIndex--;
        RefreshHowToPlayText();
        RefreshMenuHighlight();
    }

    void RefreshHowToPlayText()
    {
        if (controlsText == null) return;
        if (_howToParts.Count == 0)
        {
            controlsText.text = "How to Play is unavailable.";
            return;
        }

        _howToPartIndex = Mathf.Clamp(_howToPartIndex, 0, _howToParts.Count - 1);
        bool last = _howToPartIndex >= _howToParts.Count - 1;
        controlsText.richText = true;
        controlsText.text = ZaphireHowToPlayContent.AppendContinuePrompt(_howToParts[_howToPartIndex], last);
    }

    string MusicVolumeLabel() =>
        "Music Volume: " + Mathf.RoundToInt(GameSettings.MusicVolume * 100f) + "%";

    string SfxVolumeLabel() =>
        "SFX Volume: " + Mathf.RoundToInt(GameSettings.SfxVolume * 100f) + "%";

    string MuteMusicLabel() => "Mute Music: " + (GameSettings.MusicMuted ? "On" : "Off");

    string MuteSfxLabel() => "Mute SFX: " + (GameSettings.SfxMuted ? "On" : "Off");

    string FullscreenLabel() => "Fullscreen: " + (GameSettings.Fullscreen ? "On" : "Off");

    string ResolutionLabel()
    {
        if (_resolutionList == null || _resolutionList.Length == 0)
            return "Resolution: —";
        _resolutionIndex = Mathf.Clamp(_resolutionIndex, 0, _resolutionList.Length - 1);
        Resolution r = _resolutionList[_resolutionIndex];
        int hz = Mathf.RoundToInt((float)r.refreshRateRatio.value);
        return hz > 0
            ? $"Resolution: {r.width}x{r.height} @{hz}Hz"
            : $"Resolution: {r.width}x{r.height}";
    }

    void RefreshAllDynamicLabels()
    {
        RefreshListLabels(_mainEntries);
        RefreshListLabels(_optionsHubEntries);
        RefreshListLabels(_audioEntries);
        RefreshListLabels(_displayEntries);
        RefreshListLabels(_controlsPageEntries);
        RefreshListLabels(_howToPlayEntries);
    }

    static void RefreshListLabels(List<MenuEntry> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            MenuEntry entry = list[i];
            if (entry.button == null || entry.label == null) continue;
            SetButtonLabel(entry.button, entry.label());
        }
    }

    void SetupMenuInput()
    {
        if (_menuControls != null) return;
        _menuControls = new PlayerControls();
        _menuControls.Player.Move.performed += OnMenuMovePerformed;
        _menuControls.Player.Move.canceled += OnMenuMoveCanceled;
        _menuControls.Player.Dash.performed += OnMenuConfirm;
        _menuControls.Player.Jump.performed += OnMenuBack;
        _menuControls.Player.Enable();
    }

    void TeardownMenuInput()
    {
        if (_menuControls == null) return;
        _menuControls.Player.Move.performed -= OnMenuMovePerformed;
        _menuControls.Player.Move.canceled -= OnMenuMoveCanceled;
        _menuControls.Player.Dash.performed -= OnMenuConfirm;
        _menuControls.Player.Jump.performed -= OnMenuBack;
        _menuControls.Player.Disable();
        _menuControls.Dispose();
        _menuControls = null;
        _moveUpHeld = _moveDownHeld = _moveLeftHeld = _moveRightHeld = false;
    }

    void OnMenuConfirm(InputAction.CallbackContext ctx)
    {
        if (!ctx.performed || !IsPaused || _loadingScene || !CanAcceptMenuInput()) return;

        // Kaboodle-style: Confirm always advances How to Play pages.
        if (_currentPage == Page.HowToPlay)
        {
            AdvanceHowToPlay();
            ConsumeMenuInputCooldown();
            return;
        }

        ActivateSelectedEntry();
        ConsumeMenuInputCooldown();
    }

    void OnMenuBack(InputAction.CallbackContext ctx)
    {
        if (!ctx.performed || !IsPaused || _loadingScene || !CanAcceptMenuInput()) return;
        ConsumeMenuInputCooldown();
        HandleBack();
    }

    void OnMenuMovePerformed(InputAction.CallbackContext ctx)
    {
        Vector2 value = ctx.ReadValue<Vector2>();
        if (!IsPaused || !CanAcceptMenuInput())
        {
            UpdateStickHeldFlags(value);
            return;
        }

        if (value.y >= stickThreshold)
        {
            if (!_moveUpHeld) { _moveUpHeld = true; MoveSelection(-1); }
        }
        else _moveUpHeld = false;

        if (value.y <= -stickThreshold)
        {
            if (!_moveDownHeld) { _moveDownHeld = true; MoveSelection(1); }
        }
        else _moveDownHeld = false;

        if (value.x <= -stickThreshold)
        {
            if (!_moveLeftHeld) { _moveLeftHeld = true; HandleHorizontal(-1); }
        }
        else _moveLeftHeld = false;

        if (value.x >= stickThreshold)
        {
            if (!_moveRightHeld) { _moveRightHeld = true; HandleHorizontal(1); }
        }
        else _moveRightHeld = false;
    }

    void OnMenuMoveCanceled(InputAction.CallbackContext ctx)
    {
        _moveUpHeld = _moveDownHeld = _moveLeftHeld = _moveRightHeld = false;
    }

    void UpdateStickHeldFlags(Vector2 value)
    {
        _moveUpHeld = value.y >= stickThreshold;
        _moveDownHeld = value.y <= -stickThreshold;
        _moveLeftHeld = value.x <= -stickThreshold;
        _moveRightHeld = value.x >= stickThreshold;
    }

    bool CanAcceptMenuInput() => Time.unscaledTime >= _nextMenuInputTime;

    void ConsumeMenuInputCooldown() =>
        _nextMenuInputTime = Time.unscaledTime + Mathf.Max(0.05f, menuInputCooldown);

    void MoveSelection(int step)
    {
        if (_activeEntries.Count == 0 || step == 0) return;
        _selectedIndex = (_selectedIndex + step + _activeEntries.Count) % _activeEntries.Count;
        RefreshMenuHighlight();
        ConsumeMenuInputCooldown();
    }

    void HandleHorizontal(int dir)
    {
        if (_activeEntries.Count == 0) return;
        _selectedIndex = Mathf.Clamp(_selectedIndex, 0, _activeEntries.Count - 1);
        MenuEntry entry = _activeEntries[_selectedIndex];
        switch (entry.kind)
        {
            case OptionKind.MusicVolume:
                AdjustMusicVolume(dir);
                ConsumeMenuInputCooldown();
                break;
            case OptionKind.SfxVolume:
                AdjustSfxVolume(dir);
                ConsumeMenuInputCooldown();
                break;
            case OptionKind.Resolution:
                CycleResolution(dir);
                ConsumeMenuInputCooldown();
                break;
            default:
                MoveSelection(dir);
                break;
        }
    }

    void HandleBack()
    {
        switch (_currentPage)
        {
            case Page.Main:
                ResumeFromPause();
                break;
            case Page.HowToPlay:
                RetreatHowToPlay();
                break;
            case Page.Audio:
            case Page.Display:
            case Page.Controls:
                ShowPage(Page.OptionsHub);
                break;
            default:
                ShowPage(Page.Main);
                break;
        }
    }

    void ActivateSelectedEntry()
    {
        if (_activeEntries.Count == 0) return;
        _selectedIndex = Mathf.Clamp(_selectedIndex, 0, _activeEntries.Count - 1);
        ActivateEntry(_activeEntries[_selectedIndex]);
    }

    void ActivateEntry(MenuEntry entry)
    {
        if (entry == null || entry.button == null || _loadingScene) return;
        int index = _activeEntries.IndexOf(entry);
        if (index >= 0) _selectedIndex = index;

        switch (entry.kind)
        {
            case OptionKind.Resume:
                ResumeFromPause();
                break;
            case OptionKind.ReturnMainMenu:
                GoToMainMenu();
                break;
            case OptionKind.ReturnTestRoom:
                GoToTestRoom();
                break;
            case OptionKind.ReturnHeadquarters:
                GoToHeadquarters();
                break;
            case OptionKind.Quit:
                QuitGame();
                break;
            case OptionKind.OpenPage:
                ShowPage(entry.targetPage);
                break;
            case OptionKind.Back:
                ShowPage(entry.targetPage);
                break;
            case OptionKind.MusicVolume:
                AdjustMusicVolume(1);
                break;
            case OptionKind.SfxVolume:
                AdjustSfxVolume(1);
                break;
            case OptionKind.MuteMusic:
                GameSettings.ToggleMusicMuted();
                RefreshAllDynamicLabels();
                RefreshMenuHighlight();
                break;
            case OptionKind.MuteSfx:
                GameSettings.ToggleSfxMuted();
                RefreshAllDynamicLabels();
                RefreshMenuHighlight();
                break;
            case OptionKind.Fullscreen:
                GameSettings.ToggleFullscreen();
                RefreshAllDynamicLabels();
                RefreshMenuHighlight();
                break;
            case OptionKind.Resolution:
                CycleResolution(1);
                break;
            case OptionKind.HowToNext:
                AdvanceHowToPlay();
                break;
            case OptionKind.HowToPrev:
                RetreatHowToPlay();
                break;
        }
    }

    void AdjustMusicVolume(int dir)
    {
        GameSettings.SetMusicVolume(Mathf.Clamp01(GameSettings.MusicVolume + dir * volumeStep));
        RefreshAllDynamicLabels();
        RefreshMenuHighlight();
    }

    void AdjustSfxVolume(int dir)
    {
        GameSettings.SetSfxVolume(Mathf.Clamp01(GameSettings.SfxVolume + dir * volumeStep));
        RefreshAllDynamicLabels();
        RefreshMenuHighlight();
    }

    void CycleResolution(int dir)
    {
        if (!GameSettings.SupportsResolutionList || _resolutionList == null || _resolutionList.Length == 0)
            return;
        _resolutionIndex = (_resolutionIndex + dir + _resolutionList.Length) % _resolutionList.Length;
        Resolution r = _resolutionList[_resolutionIndex];
        int hz = Mathf.RoundToInt((float)r.refreshRateRatio.value);
        GameSettings.SetResolution(r.width, r.height, hz);
        RefreshAllDynamicLabels();
        RefreshMenuHighlight();
    }

    void QuitGame()
    {
        if (_loadingScene) return;
        Time.timeScale = _savedTimeScale > 0f ? _savedTimeScale : 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void RefreshMenuHighlight()
    {
        for (int i = 0; i < _activeEntries.Count; i++)
            SetButtonHighlighted(_activeEntries[i].button, i == _selectedIndex && IsPaused);

        if (!IsPaused || _activeEntries.Count == 0) return;
        Button selected = _activeEntries[Mathf.Clamp(_selectedIndex, 0, _activeEntries.Count - 1)].button;
        if (EventSystem.current != null && selected != null)
            EventSystem.current.SetSelectedGameObject(selected.gameObject);
    }

    void SetButtonHighlighted(Button button, bool selected)
    {
        if (button == null) return;
        if (!_buttonBaseScales.TryGetValue(button, out Vector3 baseScale))
        {
            baseScale = button.transform.localScale;
            _buttonBaseScales[button] = baseScale;
        }

        button.transform.localScale = baseScale * (selected ? (1f + Mathf.Max(0f, selectedScaleBonus)) : 1f);
        Color tint = selected ? selectedButtonColor : normalButtonColor;
        ColorBlock colors = button.colors;
        colors.normalColor = tint;
        colors.selectedColor = tint;
        colors.highlightedColor = tint;
        button.colors = colors;
        if (button.targetGraphic != null)
            button.targetGraphic.color = tint;

        Outline outline = button.GetComponent<Outline>();
        if (outline == null)
            outline = button.gameObject.AddComponent<Outline>();
        outline.effectColor = outlineColor;
        outline.effectDistance = outlineDistance;
        outline.enabled = selected;
    }

    void ResetAllButtonVisuals()
    {
        ResetListVisuals(_mainEntries);
        ResetListVisuals(_optionsHubEntries);
        ResetListVisuals(_audioEntries);
        ResetListVisuals(_displayEntries);
        ResetListVisuals(_controlsPageEntries);
        ResetListVisuals(_howToPlayEntries);
    }

    void ResetListVisuals(List<MenuEntry> list)
    {
        for (int i = 0; i < list.Count; i++)
            SetButtonHighlighted(list[i].button, false);
    }

    public void BuildControlsText()
    {
        if (controlsText == null || controls == null) return;
        var sb = new StringBuilder();
        sb.AppendLine("<b>Action | Keyboard | Gamepad</b>");
        sb.AppendLine("--------------------------------------");
        foreach (var entry in controls)
        {
            if (entry == null) continue;
            sb.AppendLine($"{entry.action} | {entry.keyboard} | {entry.gamepad}");
        }
        controlsText.text = sb.ToString();
    }

    void SetPopupVisible(bool visible)
    {
        if (_useCanvasGroupToHide && _canvasGroupForHide != null)
        {
            _canvasGroupForHide.alpha = visible ? 1f : 0f;
            _canvasGroupForHide.blocksRaycasts = visible;
            _canvasGroupForHide.interactable = visible;
        }
        else if (rootPanel != null)
        {
            rootPanel.SetActive(visible);
        }

        if (dimBackgroundImage != null)
        {
            Color c = dimBackgroundImage.color;
            c.a = visible ? dimAlpha : 0f;
            dimBackgroundImage.color = c;
            dimBackgroundImage.raycastTarget = false;
            dimBackgroundImage.gameObject.SetActive(visible);
        }

        if (!visible)
            ClearUiSelectionIfUnderThisMenu();
    }

    void ClearUiSelectionIfUnderThisMenu()
    {
        if (EventSystem.current == null) return;
        GameObject sel = EventSystem.current.currentSelectedGameObject;
        if (sel == null) return;
        Transform t = sel.transform;
        if (t == transform || t.IsChildOf(transform))
            EventSystem.current.SetSelectedGameObject(null);
    }

    Button FindMainMenuButtonInChildren()
    {
        Button[] buttons = GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button b = buttons[i];
            if (b == null) continue;
            TMP_Text txt = b.GetComponentInChildren<TMP_Text>(true);
            if (txt == null || string.IsNullOrWhiteSpace(txt.text)) continue;
            string label = txt.text.Trim().ToLowerInvariant();
            if (label.Contains("main menu") || label.Contains("return"))
                return b;
        }
        return buttons.Length > 0 ? buttons[0] : null;
    }

    static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        GameObject go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
    }
}
