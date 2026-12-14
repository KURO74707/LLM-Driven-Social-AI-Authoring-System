using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Builds the Team Building sandbox scene described in the README, wired and ready to play.</summary>
[InitializeOnLoad]
public static class TeamBuildingSandboxSceneMenu
{
    private const string ScenePath = "Assets/TeamBuilding/Scenes/TeamBuildingSandbox.unity";
    private const string CastFolder = "Assets/TeamBuilding/Cast";
    private static readonly string[] CoreCast = { "Morgan", "Sam", "Alex", "Priya" };
    // Drop this file into Library/ to have the scene built (or opened) after the next script reload.
    private const string RequestFlag = "Library/TeamBuildingSandbox.request";

    static TeamBuildingSandboxSceneMenu()
    {
        if (!File.Exists(RequestFlag)) return;
        File.Delete(RequestFlag);
        EditorApplication.delayCall += OpenOrCreate;
    }

    [MenuItem("Team Building/Open Sandbox Scene")]
    public static void OpenOrCreate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (File.Exists(ScenePath)) { EditorSceneManager.OpenScene(ScenePath); return; }
        Create();
    }

    private static void Create()
    {
        TeamBuildingCastMenu.CreateSampleCast();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        var llmGo = new GameObject("LLMClient");
        var llm = llmGo.AddComponent<LLMClient>();
        var llmSo = new SerializedObject(llm);
        // Same LM Studio settings as Cai_W10, but with room for the Director's multi-witness JSON.
        llmSo.FindProperty("apiUrl").stringValue = "http://127.0.0.1:1235/v1/chat/completions";
        llmSo.FindProperty("model").stringValue = "zai-org/glm-4.6v-flash";
        llmSo.FindProperty("useNpcResponseSchema").boolValue = false; // the Director sends its own format
        llmSo.FindProperty("temperature").floatValue = 0.8f;
        llmSo.FindProperty("maxTokens").intValue = 800;
        llmSo.FindProperty("timeoutSeconds").intValue = 120;
        llmSo.ApplyModifiedPropertiesWithoutUndo();

        var directorGo = new GameObject("Social Director");
        var director = directorGo.AddComponent<SocialDirector>();
        directorGo.AddComponent<SocialSandboxPanel>();
        var dSo = new SerializedObject(director);
        dSo.FindProperty("llm").objectReferenceValue = llm;
        var cast = CoreCast
            .Select(n => AssetDatabase.LoadAssetAtPath<NpcDefinitionAsset>($"{CastFolder}/{n}.asset"))
            .Where(a => a != null).ToArray();
        var castProp = dSo.FindProperty("cast");
        castProp.arraySize = cast.Length;
        for (int i = 0; i < cast.Length; i++) castProp.GetArrayElementAtIndex(i).objectReferenceValue = cast[i];
        dSo.ApplyModifiedPropertiesWithoutUndo();

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();
        Selection.activeGameObject = directorGo;
        Debug.Log($"[TEAM BUILDING] Sandbox scene ready at {ScenePath} with {cast.Length} NPCs. Start LM Studio on port 1235, then press Play.");
    }
}
