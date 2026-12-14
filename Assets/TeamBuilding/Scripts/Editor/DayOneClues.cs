using System.IO;
using TeamBuilding.Social;
using UnityEditor;
using UnityEngine;

public static class DayOneClues
{
    public const string Folder = "Assets/TeamBuilding/Data/Clues/";

    [MenuItem("Team Building/Create missing clue assets")]
    public static void Create()
    {
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        foreach (var info in Evidence.All())
        {
            var path = Folder + info.Id + ".asset";
            if (File.Exists(path)) continue;
            var clue = ScriptableObject.CreateInstance<ClueDefinitionAsset>();
            clue.id = info.Id;
            clue.displayName = info.DisplayName;
            clue.description = info.Description;
            clue.revealsPlayerSecret = info.RevealsPlayerSecret;
            AssetDatabase.CreateAsset(clue, path);
        }
        AssetDatabase.SaveAssets();
    }
}
