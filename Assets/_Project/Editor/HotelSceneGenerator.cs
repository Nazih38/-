#if UNITY_EDITOR
using System.IO;
using HotelTycoon.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HotelTycoon.EditorTools
{
    /// <summary>
    /// Editor entry point for the playable MVP. It creates a brand-new scene, asks
    /// <see cref="SceneBootstrap"/> to build the whole hotel in it, saves the scene as an
    /// asset and registers it in Build Settings, so the first Play press is enough.
    ///
    /// The runtime builder is used on purpose: the generated scene and the runtime-built
    /// one can never drift apart, because there is only one construction path.
    /// </summary>
    public static class HotelSceneGenerator
    {
        private const string SceneFolder = "Assets/_Project/Scenes";
        private const string ScenePath = SceneFolder + "/HotelMVP.unity";
        private const string MenuRoot = "Tools/Hotel MVP/";

        [MenuItem(MenuRoot + "Generate Playable Scene", priority = 0)]
        public static void GeneratePlayableScene()
        {
            if (!EnsureTextMeshProEssentials())
            {
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject root = SceneBootstrap.Build();
            if (root == null)
            {
                EditorUtility.DisplayDialog(
                    "Hotel MVP",
                    "The playable scene could not be generated. Check the Console for details.",
                    "OK");
                return;
            }

            // The menu must produce an asset, not just an unsaved scene.
            if (!Directory.Exists(SceneFolder))
            {
                Directory.CreateDirectory(SceneFolder);
                AssetDatabase.Refresh();
            }

            EditorSceneManager.MarkSceneDirty(scene);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError("[HotelSceneGenerator] Failed to save the scene to " + ScenePath);
                return;
            }

            RegisterSceneInBuildSettings();

            Selection.activeGameObject = root;
            EditorGUIUtility.PingObject(root);

            EditorUtility.DisplayDialog(
                "Hotel MVP",
                "Playable scene generated at " + ScenePath + "\n\n" +
                "Press Play, then:\n" +
                "• WASD + mouse to walk\n" +
                "• F to open the front desk\n" +
                "• E while looking at a room door to request maintenance",
                "Let's play");
        }

        [MenuItem(MenuRoot + "Build Into Current Scene", priority = 1)]
        public static void BuildIntoCurrentScene()
        {
            if (!EnsureTextMeshProEssentials())
            {
                return;
            }

            GameObject root = SceneBootstrap.Build();
            if (root == null)
            {
                EditorUtility.DisplayDialog(
                    "Hotel MVP",
                    "This scene already contains a GameManager. Use File > New Scene, then run the tool again.",
                    "OK");
                return;
            }

            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
            Debug.Log("[HotelSceneGenerator] Hotel MVP built into the current scene.");
        }

        /// <summary>
        /// TMP components need the "TMP Essential Resources" package assets; without them
        /// every label renders as an error and the UI is unusable. Fail loudly and early.
        /// </summary>
        private static bool EnsureTextMeshProEssentials()
        {
            string[] settings = AssetDatabase.FindAssets("t:TMP_Settings");
            if (settings != null && settings.Length > 0)
            {
                return true;
            }

            EditorUtility.DisplayDialog(
                "Hotel MVP · TextMeshPro required",
                "TextMeshPro essential resources are not imported yet.\n\n" +
                "Open Window > TextMeshPro > Import TMP Essential Resources, wait for the import " +
                "to finish, then run Tools > Hotel MVP > Generate Playable Scene again.",
                "OK");

            return false;
        }

        private static void RegisterSceneInBuildSettings()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;

            for (int i = 0; i < scenes.Length; i++)
            {
                if (scenes[i] != null && scenes[i].path == ScenePath)
                {
                    return;
                }
            }

            EditorBuildSettingsScene[] updated = new EditorBuildSettingsScene[scenes.Length + 1];
            updated[0] = new EditorBuildSettingsScene(ScenePath, true);
            for (int i = 0; i < scenes.Length; i++)
            {
                updated[i + 1] = scenes[i];
            }

            EditorBuildSettings.scenes = updated;
            Debug.Log("[HotelSceneGenerator] Added " + ScenePath + " to Build Settings as scene 0.");
        }
    }
}
#endif
