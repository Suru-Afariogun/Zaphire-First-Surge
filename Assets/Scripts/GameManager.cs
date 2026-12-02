using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One playable character entry. <see cref="GameManager.selectedPlayableCharacterId"/> picks the character;
/// <see cref="GameManager.selectedCombatStyle"/> picks among <see cref="styleVariantPrefabs"/> when that array is non-empty (same naming as today).
/// </summary>
[System.Serializable]
public class PlayableCharacterDefinition
{
    [Tooltip("Stable id for selection (e.g. \"Zaphire\"). If empty, the name of playerPrefab is used.")]
    public string characterId;

    [Tooltip("Spawn this prefab when the character has no style variants, or as a fallback.")]
    public GameObject playerPrefab;

    [Tooltip("Combat-style variants for this character only (weapon loadouts, etc.). When empty, playerPrefab is always spawned.")]
    public GameObject[] styleVariantPrefabs;
}

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    /// <summary>Default number of lives when starting a new game.</summary>
    public const int DefaultLives = 3;

    [Header("Selection Info")]
    public string selectedSaveFile;
    public string selectedBoss;

    [Header("Playable characters")]
    [Tooltip("When non-empty, the player spawn uses this roster. Bubble Blum belongs here, not under legacy global combat styles.")]
    public PlayableCharacterDefinition[] playableCharacters;

    [Tooltip("Must match PlayableCharacterDefinition.characterId, or the playerPrefab name if characterId is empty.")]
    public string selectedPlayableCharacterId;

    [Header("Combat styles (per character or legacy)")]
    [Tooltip("When using playableCharacters: name of the style variant prefab to spawn (from the current character's styleVariantPrefabs). When legacy mode: name in CombatStylePrefabs.")]
    public string selectedCombatStyle;

    [Tooltip("Legacy: flat list of style prefabs used when playableCharacters is empty. Prefer playableCharacters + per-character styleVariantPrefabs for new work.")]
    public GameObject[] CombatStylePrefabs;

    [Header("Testing (temporary)")]
    [Tooltip("Appended to CombatStylePrefabs when the GameManager awakens so combat-style cycling includes extra builds (e.g. Playable Bubble Blum). Remove when you have a character-select flow.")]
    public GameObject[] additionalCombatStylesForTesting;

    [Header("Global UI Prefabs")]
    [Tooltip("Game Over popup prefab (the panel only — no Canvas). Spawned as a child of the scene's Game Over Canvas.")]
    public GameObject gameOverPopupPrefab;
    [Tooltip("Name of the Canvas in each gameplay scene that should hold the Game Over popup. Create a Canvas with this name in boss fight (and other) scenes.")]
    public string gameOverCanvasName = "Game Over Canvas";

    [Tooltip("Pause popup prefab (the panel only — no Canvas). Spawned as a child of the scene's Pause Canvas in gameplay scenes.")]
    public GameObject pausePopupPrefab;
    [Tooltip("Name of the Canvas in each gameplay scene that should hold the Pause popup.")]
    public string pauseCanvasName = "Pause Canvas";

    /// <summary>Current lives in this play session; used when saving and restored when loading a slot.</summary>
    public int currentLives = DefaultLives;

    /// <summary>Name of the gameplay scene we are in (or last left); used when saving progress to a slot.</summary>
    public string currentSceneName;

    /// <summary>Boss names the player has beaten this session; persisted when saving to a slot.</summary>
    private List<string> _beatenBossesThisSession = new List<string>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Legacy helper kept for backward compatibility.
    /// Temporary test-style merging is currently disabled so roster-based playable characters are the source of truth.
    /// </summary>
    void MergeAdditionalCombatStylesForTesting()
    {
        if (additionalCombatStylesForTesting == null || additionalCombatStylesForTesting.Length == 0)
            return;

        var list = new List<GameObject>();
        if (CombatStylePrefabs != null)
        {
            foreach (GameObject p in CombatStylePrefabs)
            {
                if (p != null)
                    list.Add(p);
            }
        }

        foreach (GameObject add in additionalCombatStylesForTesting)
        {
            if (add == null) continue;
            bool dup = false;
            foreach (GameObject x in list)
            {
                if (x != null && x.name == add.name)
                {
                    dup = true;
                    break;
                }
            }
            if (!dup)
                list.Add(add);
        }

        CombatStylePrefabs = list.ToArray();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        // Also run once for the very first scene after GameManager is created.
        TrySpawnGameOverPopupForCurrentScene();
        TrySpawnPausePopupForCurrentScene();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TrySpawnGameOverPopupForCurrentScene();
        TrySpawnPausePopupForCurrentScene();
    }

    /// <summary>
    /// Spawns the Game Over popup under this scene's "Game Over Canvas" (no Canvas in the prefab).
    /// Called on Start (for first scene) and on every sceneLoaded.
    /// </summary>
    private void TrySpawnGameOverPopupForCurrentScene()
    {
        var existing = Object.FindFirstObjectByType<GameOverPopupUI>();
        if (gameOverPopupPrefab == null || existing != null) return;

        GameObject canvasGO = GameObject.Find(gameOverCanvasName);
        if (canvasGO == null)
        {
            Debug.LogWarning("[GameManager] No GameObject named \"" + gameOverCanvasName + "\" in this scene. Add a Canvas with that name to show the Game Over popup.");
            return;
        }

        GameObject popup = Instantiate(gameOverPopupPrefab, canvasGO.transform, false);

        RectTransform popupRect = popup.GetComponent<RectTransform>();
        if (popupRect != null)
        {
            popupRect.anchorMin = Vector2.zero;
            popupRect.anchorMax = Vector2.one;
            popupRect.offsetMin = Vector2.zero;
            popupRect.offsetMax = Vector2.zero;
        }

        Debug.Log("[GameManager] Game Over popup instantiated under " + gameOverCanvasName + ".");
    }

    /// <summary>
    /// Spawns the Pause popup under this scene's "Pause Canvas" (no Canvas in the prefab).
    /// Called on Start (for first scene) and on every sceneLoaded.
    /// </summary>
    private void TrySpawnPausePopupForCurrentScene()
    {
        var existing = Object.FindFirstObjectByType<PausePopupUI>();
        if (pausePopupPrefab == null || existing != null) return;

        GameObject canvasGO = GameObject.Find(pauseCanvasName);
        if (canvasGO == null)
        {
            Debug.LogWarning("[GameManager] No GameObject named \"" + pauseCanvasName + "\" in this scene. Add a Canvas with that name to show the Pause popup.");
            return;
        }

        GameObject popup = Instantiate(pausePopupPrefab, canvasGO.transform, false);

        RectTransform popupRect = popup.GetComponent<RectTransform>();
        if (popupRect != null)
        {
            popupRect.anchorMin = Vector2.zero;
            popupRect.anchorMax = Vector2.one;
            popupRect.offsetMin = Vector2.zero;
            popupRect.offsetMax = Vector2.zero;
        }

        Debug.Log("[GameManager] Pause popup instantiated under " + pauseCanvasName + ".");
    }

    /// <summary>
    /// True when <see cref="playableCharacters"/> is configured (first entry non-null).
    /// </summary>
    public bool UsesPlayableCharacterRoster()
    {
        return playableCharacters != null && playableCharacters.Length > 0 && playableCharacters[0] != null;
    }

    /// <summary>Effective character id for a definition (characterId, else playerPrefab.name).</summary>
    public static string GetEffectiveCharacterId(PlayableCharacterDefinition def)
    {
        if (def == null) return "";
        if (!string.IsNullOrWhiteSpace(def.characterId))
            return def.characterId.Trim();
        return def.playerPrefab != null ? def.playerPrefab.name : "";
    }

    /// <summary>
    /// Sets default character + style when nothing is selected. Call when starting a session or as a fallback.
    /// </summary>
    public void SetDefaultCombatStyle()
    {
        if (UsesPlayableCharacterRoster())
        {
            PlayableCharacterDefinition first = playableCharacters[0];
            selectedPlayableCharacterId = GetEffectiveCharacterId(first);

            if (first.styleVariantPrefabs != null && first.styleVariantPrefabs.Length > 0)
            {
                GameObject p0 = FirstNonNullInArray(first.styleVariantPrefabs);
                if (p0 != null)
                {
                    selectedCombatStyle = p0.name;
                    Debug.Log("Default playable character set to: " + selectedPlayableCharacterId + ", style: " + selectedCombatStyle);
                    return;
                }
            }

            if (first.playerPrefab != null)
            {
                selectedCombatStyle = first.playerPrefab.name;
                Debug.Log("Default playable character set to: " + selectedPlayableCharacterId + " (no style variants).");
                return;
            }

            Debug.LogWarning("Playable characters roster: first entry has no playerPrefab or style variants.");
            return;
        }

        if (CombatStylePrefabs != null && CombatStylePrefabs.Length > 0 && CombatStylePrefabs[0] != null)
        {
            selectedCombatStyle = CombatStylePrefabs[0].name;
            Debug.Log("Default combat style set to (legacy): " + selectedCombatStyle);
        }
        else
        {
            Debug.LogWarning("No playable characters or legacy CombatStylePrefabs assigned in GameManager!");
        }
    }

    /// <summary>
    /// Ensures character + style strings are valid before gameplay (e.g. boss fight load).
    /// </summary>
    public void EnsureDefaultPlayerSelection()
    {
        if (UsesPlayableCharacterRoster())
        {
            if (string.IsNullOrEmpty(selectedPlayableCharacterId))
                SetDefaultCombatStyle();

            PlayableCharacterDefinition def = GetSelectedPlayableCharacterDefinition();
            if (def == null)
            {
                SetDefaultCombatStyle();
                return;
            }

            if (def.styleVariantPrefabs != null && def.styleVariantPrefabs.Length > 0)
            {
                if (string.IsNullOrEmpty(selectedCombatStyle) || IndexOfStyleInCharacter(def, selectedCombatStyle) < 0)
                {
                    GameObject p = FirstNonNullInArray(def.styleVariantPrefabs);
                    if (p != null)
                        selectedCombatStyle = p.name;
                }
            }
            else if (def.playerPrefab != null)
            {
                selectedCombatStyle = def.playerPrefab.name;
            }

            return;
        }

        if (string.IsNullOrEmpty(selectedCombatStyle))
            SetDefaultCombatStyle();
    }

    /// <summary>
    /// Prefab to spawn for the player. Uses the playable character roster when configured; otherwise legacy <see cref="CombatStylePrefabs"/>.
    /// </summary>
    public GameObject GetSelectedPlayerPrefab()
    {
        if (UsesPlayableCharacterRoster())
        {
            if (string.IsNullOrEmpty(selectedPlayableCharacterId))
                SetDefaultCombatStyle();

            PlayableCharacterDefinition def = GetSelectedPlayableCharacterDefinition();
            if (def == null)
            {
                Debug.LogError("[GameManager] playableCharacters is invalid.");
                return null;
            }

            if (string.IsNullOrEmpty(selectedCombatStyle))
                EnsureDefaultPlayerSelection();

            if (def.styleVariantPrefabs != null && def.styleVariantPrefabs.Length > 0)
            {
                int idx = IndexOfStyleInCharacter(def, selectedCombatStyle);
                if (idx >= 0 && def.styleVariantPrefabs[idx] != null)
                    return def.styleVariantPrefabs[idx];

                GameObject fallback = FirstNonNullInArray(def.styleVariantPrefabs);
                if (fallback != null)
                {
                    Debug.LogWarning("[GameManager] Style \"" + selectedCombatStyle + "\" not found for character \"" + selectedPlayableCharacterId + "\". Using first variant.");
                    return fallback;
                }
            }

            if (def.playerPrefab != null)
                return def.playerPrefab;

            Debug.LogError("[GameManager] Playable character \"" + selectedPlayableCharacterId + "\" has no playerPrefab.");
            return null;
        }

        return GetSelectedCombatStylePrefab_Legacy();
    }

    /// <summary>
    /// Returns a spawn prefab for a second local player: a different playable character than
    /// <see cref="selectedPlayableCharacterId"/> when using <see cref="playableCharacters"/>, or a different legacy
    /// combat-style prefab than <see cref="selectedCombatStyle"/>. Temporary co-op rule until character select supports P2.
    /// </summary>
    public GameObject GetCoopBuddyPlayerPrefabDifferentFromPrimary()
    {
        EnsureDefaultPlayerSelection();
        if (UsesPlayableCharacterRoster())
        {
            if (playableCharacters == null || playableCharacters.Length < 2)
                return null;

            for (int i = 0; i < playableCharacters.Length; i++)
            {
                PlayableCharacterDefinition def = playableCharacters[i];
                if (def == null) continue;
                if (string.Equals(GetEffectiveCharacterId(def), selectedPlayableCharacterId, System.StringComparison.OrdinalIgnoreCase))
                    continue;
                return GetSpawnPrefabForPlayableDefinition(def);
            }

            return null;
        }

        return GetCoopBuddyPrefab_Legacy();
    }

    GameObject GetSpawnPrefabForPlayableDefinition(PlayableCharacterDefinition def)
    {
        if (def == null) return null;

        if (def.styleVariantPrefabs != null && def.styleVariantPrefabs.Length > 0)
        {
            int idx = IndexOfStyleInCharacter(def, selectedCombatStyle);
            if (idx >= 0 && def.styleVariantPrefabs[idx] != null)
                return def.styleVariantPrefabs[idx];

            GameObject fallback = FirstNonNullInArray(def.styleVariantPrefabs);
            if (fallback != null)
                return fallback;
        }

        return def.playerPrefab;
    }

    GameObject GetCoopBuddyPrefab_Legacy()
    {
        if (CombatStylePrefabs == null || CombatStylePrefabs.Length == 0)
            return null;

        if (!string.IsNullOrEmpty(selectedCombatStyle))
        {
            foreach (GameObject p in CombatStylePrefabs)
            {
                if (p == null) continue;
                if (!string.Equals(p.name, selectedCombatStyle, System.StringComparison.OrdinalIgnoreCase))
                    return p;
            }
        }

        if (CombatStylePrefabs.Length >= 2 && CombatStylePrefabs[1] != null)
            return CombatStylePrefabs[1];

        return null;
    }

    /// <summary>Same as <see cref="GetSelectedPlayerPrefab"/>; kept for older call sites.</summary>
    public GameObject GetSelectedCombatStylePrefab()
    {
        return GetSelectedPlayerPrefab();
    }

    GameObject GetSelectedCombatStylePrefab_Legacy()
    {
        if (string.IsNullOrEmpty(selectedCombatStyle))
            SetDefaultCombatStyle();

        if (!string.IsNullOrEmpty(selectedCombatStyle) && CombatStylePrefabs != null)
        {
            foreach (GameObject prefab in CombatStylePrefabs)
            {
                if (prefab != null && prefab.name == selectedCombatStyle)
                    return prefab;
            }
            Debug.LogWarning("No matching prefab found for: " + selectedCombatStyle);
        }

        if (CombatStylePrefabs != null && CombatStylePrefabs.Length > 0 && CombatStylePrefabs[0] != null)
        {
            Debug.LogWarning("Using default prefab as fallback (legacy CombatStylePrefabs).");
            return CombatStylePrefabs[0];
        }

        Debug.LogError("No combat style prefabs available (legacy).");
        return null;
    }

    PlayableCharacterDefinition GetSelectedPlayableCharacterDefinition()
    {
        if (!UsesPlayableCharacterRoster())
            return null;

        for (int i = 0; i < playableCharacters.Length; i++)
        {
            PlayableCharacterDefinition def = playableCharacters[i];
            if (def == null) continue;
            if (string.Equals(GetEffectiveCharacterId(def), selectedPlayableCharacterId, System.StringComparison.OrdinalIgnoreCase))
                return def;
        }

        return playableCharacters[0];
    }

    static GameObject FirstNonNullInArray(GameObject[] arr)
    {
        if (arr == null) return null;
        for (int i = 0; i < arr.Length; i++)
        {
            if (arr[i] != null)
                return arr[i];
        }
        return null;
    }

    static int IndexOfStyleInCharacter(PlayableCharacterDefinition def, string stylePrefabName)
    {
        if (def?.styleVariantPrefabs == null || string.IsNullOrEmpty(stylePrefabName))
            return -1;
        for (int i = 0; i < def.styleVariantPrefabs.Length; i++)
        {
            GameObject p = def.styleVariantPrefabs[i];
            if (p != null && p.name == stylePrefabName)
                return i;
        }
        return -1;
    }

    int GetCurrentPlayableCharacterIndex()
    {
        if (!UsesPlayableCharacterRoster())
            return 0;
        if (string.IsNullOrEmpty(selectedPlayableCharacterId))
            SetDefaultCombatStyle();
        for (int i = 0; i < playableCharacters.Length; i++)
        {
            PlayableCharacterDefinition def = playableCharacters[i];
            if (def == null) continue;
            if (string.Equals(GetEffectiveCharacterId(def), selectedPlayableCharacterId, System.StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return 0;
    }

    /// <summary>
    /// Saves the current scene name for the selected save file
    /// </summary>
    public void SaveCurrentScene(string sceneName)
    {
        if (!string.IsNullOrEmpty(selectedSaveFile))
        {
            string key = GetSaveFileSceneKey(selectedSaveFile);
            PlayerPrefs.SetString(key, sceneName);
            PlayerPrefs.Save();
            Debug.Log("Saved scene '" + sceneName + "' for " + selectedSaveFile);
        }
    }

    /// <summary>
    /// Gets the saved scene name for a specific save file
    /// </summary>
    public string GetSavedScene(string saveFileName)
    {
        if (string.IsNullOrEmpty(saveFileName))
            return null;

        string key = GetSaveFileSceneKey(saveFileName);
        string sceneName = PlayerPrefs.GetString(key, "");
        
        // Return null if no save found (empty string means no save)
        return string.IsNullOrEmpty(sceneName) ? null : sceneName;
    }

    /// <summary>
    /// Checks if a save file has a saved scene
    /// </summary>
    public bool HasSaveFile(string saveFileName)
    {
        return !string.IsNullOrEmpty(GetSavedScene(saveFileName));
    }

    /// <summary>
    /// Gets the PlayerPrefs key for a save file's scene
    /// </summary>
    private string GetSaveFileSceneKey(string saveFileName)
    {
        return saveFileName.Replace(" ", "_") + "_LastScene";
    }

    /// <summary>Returns the PlayerPrefs key used to store lives for the given save slot.</summary>
    private string GetSaveFileLivesKey(string saveFileName)
    {
        return saveFileName.Replace(" ", "_") + "_Lives";
    }

    /// <summary>Returns the PlayerPrefs key used to store beaten boss names (comma-separated) for the given save slot.</summary>
    private string GetSaveFileBeatenBossesKey(string saveFileName)
    {
        return saveFileName.Replace(" ", "_") + "_BeatenBosses";
    }

    /// <summary>Gets the saved lives count for a save file; returns DefaultLives if never saved.</summary>
    public int GetSavedLives(string saveFileName)
    {
        if (string.IsNullOrEmpty(saveFileName)) return DefaultLives;
        return PlayerPrefs.GetInt(GetSaveFileLivesKey(saveFileName), DefaultLives);
    }

    /// <summary>Writes the lives count for a save file to PlayerPrefs.</summary>
    public void SetSavedLives(string saveFileName, int lives)
    {
        if (string.IsNullOrEmpty(saveFileName)) return;
        PlayerPrefs.SetInt(GetSaveFileLivesKey(saveFileName), lives);
        PlayerPrefs.Save();
    }

    /// <summary>Gets the list of boss names the player has beaten for this save file.</summary>
    public string[] GetBeatenBosses(string saveFileName)
    {
        if (string.IsNullOrEmpty(saveFileName)) return new string[0];
        string raw = PlayerPrefs.GetString(GetSaveFileBeatenBossesKey(saveFileName), "");
        if (string.IsNullOrEmpty(raw)) return new string[0];
        return raw.Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>Stores the list of beaten boss names for this save file.</summary>
    public void SetBeatenBosses(string saveFileName, IEnumerable<string> bossNames)
    {
        if (string.IsNullOrEmpty(saveFileName)) return;
        string raw = bossNames != null ? string.Join(",", bossNames) : "";
        PlayerPrefs.SetString(GetSaveFileBeatenBossesKey(saveFileName), raw);
        PlayerPrefs.Save();
    }

    /// <summary>Records that the player beat this boss this session; used when saving to a slot.</summary>
    public void RecordBossDefeated(string bossName)
    {
        if (string.IsNullOrEmpty(bossName)) return;
        if (!_beatenBossesThisSession.Contains(bossName))
            _beatenBossesThisSession.Add(bossName);
    }

    /// <summary>Returns the list of boss names beaten in the current session (for saving to a slot).</summary>
    public List<string> GetBeatenBossesThisSession()
    {
        return new List<string>(_beatenBossesThisSession);
    }

    /// <summary>Clears the list of bosses beaten this session (e.g. when starting a new game).</summary>
    public void ClearBeatenBossesThisSession()
    {
        _beatenBossesThisSession.Clear();
    }

    /// <summary>Loads the save file's lives and beaten bosses into runtime and sets selectedSaveFile. Call before loading the scene when continuing.</summary>
    public void LoadSaveFileState(string saveFileName)
    {
        if (string.IsNullOrEmpty(saveFileName)) return;
        selectedSaveFile = saveFileName;
        currentLives = GetSavedLives(saveFileName);
        _beatenBossesThisSession = new List<string>(GetBeatenBosses(saveFileName));
    }

    /// <summary>Saves current scene name, lives, and beaten bosses to the given slot and sets it as the selected save file.</summary>
    public void SaveFullProgressToSlot(string saveFileName)
    {
        if (string.IsNullOrEmpty(saveFileName)) return;
        selectedSaveFile = saveFileName;
        string keyScene = GetSaveFileSceneKey(saveFileName);
        PlayerPrefs.SetString(keyScene, currentSceneName ?? "");
        PlayerPrefs.SetInt(GetSaveFileLivesKey(saveFileName), currentLives);
        SetBeatenBosses(saveFileName, _beatenBossesThisSession);
        PlayerPrefs.Save();
        Debug.Log("Saved progress to " + saveFileName + ": scene=" + currentSceneName + ", lives=" + currentLives);
    }

    // ============================================
    // COMBAT STYLE CYCLING (weapon wheel style)
    // ============================================

    /// <summary>
    /// Cycles to the next combat style in the array (wraps around)
    /// </summary>
    public void CycleToNextCombatStyle()
    {
        if (UsesPlayableCharacterRoster())
        {
            CyclePlayableCharacterOrStyle(+1);
            return;
        }

        if (CombatStylePrefabs == null || CombatStylePrefabs.Length == 0)
        {
            Debug.LogWarning("No combat styles available to cycle!");
            return;
        }

        int currentIndex = GetLegacyCombatStyleIndex();
        int nextIndex = (currentIndex + 1) % CombatStylePrefabs.Length;

        if (CombatStylePrefabs[nextIndex] != null)
        {
            selectedCombatStyle = CombatStylePrefabs[nextIndex].name;
            Debug.Log("Switched to combat style: " + selectedCombatStyle);
            RespawnPlayerAfterCombatStyleChange();
        }
    }

    /// <summary>
    /// Cycles to the previous combat style in the array (wraps around)
    /// </summary>
    public void CycleToPreviousCombatStyle()
    {
        if (UsesPlayableCharacterRoster())
        {
            CyclePlayableCharacterOrStyle(-1);
            return;
        }

        if (CombatStylePrefabs == null || CombatStylePrefabs.Length == 0)
        {
            Debug.LogWarning("No combat styles available to cycle!");
            return;
        }

        int currentIndex = GetLegacyCombatStyleIndex();
        int previousIndex = currentIndex - 1;
        if (previousIndex < 0)
            previousIndex = CombatStylePrefabs.Length - 1;

        if (CombatStylePrefabs[previousIndex] != null)
        {
            selectedCombatStyle = CombatStylePrefabs[previousIndex].name;
            Debug.Log("Switched to combat style: " + selectedCombatStyle);
            RespawnPlayerAfterCombatStyleChange();
        }
    }

    /// <summary>
    /// With a playable roster, combat-style inputs temporarily cycle playable characters only.
    /// (Per-character style variant cycling is intentionally disabled for now.)
    /// </summary>
    void CyclePlayableCharacterOrStyle(int delta)
    {
        int charIdx = GetCurrentPlayableCharacterIndex();

        int n = playableCharacters.Length;
        for (int step = 0; step < n; step++)
        {
            charIdx = (charIdx + delta + n) % n;
            if (playableCharacters[charIdx] != null)
                break;
        }

        PlayableCharacterDefinition nextDef = playableCharacters[charIdx];
        selectedPlayableCharacterId = GetEffectiveCharacterId(nextDef);

        if (nextDef.styleVariantPrefabs != null && nextDef.styleVariantPrefabs.Length > 0)
        {
            GameObject p = FirstNonNullInArray(nextDef.styleVariantPrefabs);
            selectedCombatStyle = p != null ? p.name : (nextDef.playerPrefab != null ? nextDef.playerPrefab.name : "");
        }
        else
        {
            selectedCombatStyle = nextDef.playerPrefab != null ? nextDef.playerPrefab.name : "";
        }

        Debug.Log("Switched playable character to: " + selectedPlayableCharacterId + ", spawn name: " + selectedCombatStyle);
        RespawnPlayerAfterCombatStyleChange();
    }

    /// <summary>
    /// Respawns the player from <see cref="PlayerSpawner"/> so the new combat style / character prefab is active in the scene.
    /// </summary>
    void RespawnPlayerAfterCombatStyleChange()
    {
        if (PlayerSpawner.Instance != null)
        {
            PlayerSpawner.Instance.RespawnForCurrentSelection();
            return;
        }

        PlayerSpawner spawner = Object.FindFirstObjectByType<PlayerSpawner>();
        if (spawner != null)
            spawner.RespawnForCurrentSelection();
    }

    static int CountNonNull(GameObject[] arr)
    {
        if (arr == null) return 0;
        int c = 0;
        for (int i = 0; i < arr.Length; i++)
        {
            if (arr[i] != null) c++;
        }
        return c;
    }

    static int AdvanceToNonNullIndex(GameObject[] styles, int startIndex, int delta)
    {
        int n = styles.Length;
        int idx = startIndex;
        for (int tries = 0; tries < n; tries++)
        {
            idx = (idx + delta + n) % n;
            if (styles[idx] != null)
                return idx;
        }
        return startIndex;
    }

    int GetLegacyCombatStyleIndex()
    {
        if (string.IsNullOrEmpty(selectedCombatStyle))
            SetDefaultCombatStyle();

        if (CombatStylePrefabs == null)
            return 0;

        for (int i = 0; i < CombatStylePrefabs.Length; i++)
        {
            if (CombatStylePrefabs[i] != null && CombatStylePrefabs[i].name == selectedCombatStyle)
                return i;
        }

        return 0;
    }
}
