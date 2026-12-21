using System.IO;
using TeamBuilding.Social;
using UnityEditor;
using UnityEngine;

/// <summary>Generates editable NPC Definition assets for the design doc's cast.</summary>
public static class TeamBuildingCastMenu
{
    private const string Folder = "Assets/TeamBuilding/Cast";

    [MenuItem("Team Building/Generate Day 0 assets")]
    public static void GenerateDayZero()
    {
        const string path = Folder + "/Greg.asset";
        var greg = AssetDatabase.LoadAssetAtPath<NpcDefinitionAsset>(path);
        if (!greg) greg = ScriptableObject.CreateInstance<NpcDefinitionAsset>();
        greg.CopyFrom(DayZeroContent.GregDefinition());
        if (!AssetDatabase.Contains(greg)) AssetDatabase.CreateAsset(greg, path);
        else EditorUtility.SetDirty(greg);
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Team Building/Create Sample Cast Assets")]
    public static void CreateSampleCast()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
        }
        int created = 0, skipped = 0;
        foreach (var npc in TeamBuildingCast.FullCast())
        {
            string path = $"{Folder}/{npc.DisplayName}.asset";
            if (AssetDatabase.LoadAssetAtPath<NpcDefinitionAsset>(path) != null) { skipped++; continue; }
            var asset = ScriptableObject.CreateInstance<NpcDefinitionAsset>();
            asset.CopyFrom(npc);
            AssetDatabase.CreateAsset(asset, path);
            created++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[TEAM BUILDING] Created {created} NPC assets in {Folder}" + (skipped > 0 ? $" ({skipped} already existed and were left unchanged)." : "."));
    }
}
