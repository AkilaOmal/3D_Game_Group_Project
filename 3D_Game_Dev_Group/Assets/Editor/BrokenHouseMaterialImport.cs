using UnityEditor;
using UnityEngine;

internal sealed class BrokenHouseMaterialImport : AssetPostprocessor
{
    private const string Source = "Assets/hello-neighbor-broken-house/source/";

    private Material OnAssignMaterialModel(Material imported, Renderer renderer)
    {
        if (assetPath != Source + "Broken House.obj" || imported == null)
            return null;

        string name = imported.name;
        if (name.EndsWith(" (Instance)", System.StringComparison.Ordinal))
            name = name.Substring(0, name.Length - " (Instance)".Length);

        // The OBJ slots use the MTL material names. Some imports expose the
        // diffuse texture name instead, especially for the two shared wood maps.
        name = name switch
        {
            "blockhouse_dif" => "blockhouse_Inst",
            "brick_1_dif" or "brick_2_norm" => "brick_4_Inst",
            "floor_25_dif" => "floor_old_Inst",
            "roof_1_dif" => "roof_3_Inst",
            "wood_37_dif" => "wood_48_Inst",
            "wood_old_dif" => "wood_old_Inst",
            "wood_old_white_dif" => "wood_old_white_Inst",
            _ => name
        };

        if (!name.EndsWith("_Inst", System.StringComparison.Ordinal))
            return null;

        string materialPath = Source + "Materials/" + name + ".mat";
        context.DependsOnSourceAsset(materialPath);
        return AssetDatabase.LoadAssetAtPath<Material>(materialPath);
    }
}
