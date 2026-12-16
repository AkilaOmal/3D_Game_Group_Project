using UnityEditor;
using UnityEngine;

internal sealed class NoticeBoardAndLetterMaterialImport : AssetPostprocessor
{
    private void OnPostprocessModel(GameObject model)
    {
        string materialPath = assetPath switch
        {
            "Assets/notice-board-low-poly/source/Doska_low.fbx" =>
                "Assets/notice-board-low-poly/source/Notice Board.mat",
            "Assets/letter/source/Sketchfab_2017_04_11_20_53_56.blend" =>
                "Assets/letter/source/Letter.mat",
            _ => null
        };
        if (materialPath == null)
            return;

        context.DependsOnSourceAsset(materialPath);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
            return;

        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] slots = renderer.sharedMaterials;
            if (slots.Length == 0)
                slots = new Material[1];
            for (int index = 0; index < slots.Length; index++)
                slots[index] = material;
            renderer.sharedMaterials = slots;
        }
    }
}
