using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Hook for the Options scene UI (e.g. a single button that opens the test room).
/// Assign this to a Canvas object and wire the button OnClick to <see cref="LoadTestRoom"/>.
/// The target scene must be added to File → Build Settings → Scenes In Build.
/// </summary>
public class OptionsSceneUI : MonoBehaviour
{
    [Tooltip("Must match the scene name exactly as listed in File → Build Settings → Scenes In Build (see the scene asset name in the Project window).")]
    public string testRoomSceneName = "Test room";

    public void LoadTestRoom()
    {
        if (string.IsNullOrWhiteSpace(testRoomSceneName))
        {
            Debug.LogWarning("[OptionsSceneUI] testRoomSceneName is empty.");
            return;
        }

        if (!IsSceneInBuildList(testRoomSceneName))
        {
            Debug.LogError(
                "[OptionsSceneUI] Scene is not in the build list (File → Build Settings → Scenes In Build), or the name does not match the scene file. Requested: \"" +
                testRoomSceneName + "\"");
            return;
        }

        ScreenFader.LoadScene(testRoomSceneName);
    }

    static bool IsSceneInBuildList(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return false;
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);
            if (string.IsNullOrEmpty(path)) continue;
            if (Path.GetFileNameWithoutExtension(path) == sceneName)
                return true;
        }
        return false;
    }
}
