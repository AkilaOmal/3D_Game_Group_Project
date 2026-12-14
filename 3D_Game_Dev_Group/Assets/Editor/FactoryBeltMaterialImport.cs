using UnityEditor;
using UnityEngine;

internal sealed class FactoryBeltMaterialImport : AssetPostprocessor
{
    private const string Source = "Assets/belt/belt/source/";

    private void OnPostprocessModel(GameObject model)
    {
        if (assetPath != Source + "Factory.fbx")
            return;

        const string framePath = Source + "Factory Belt Frame.mat";
        context.DependsOnSourceAsset(framePath);
        Material frame = AssetDatabase.LoadAssetAtPath<Material>(framePath);
        if (frame == null)
            return;

        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            bool changed = false;
            bool isTape = false;
            for (int i = 0; i < materials.Length; i++)
            {
                Material current = materials[i];
                if (current != null && (current.name == "Tape" || current.name == "Factory Belt Tape"))
                {
                    isTape = true;
                    continue;
                }

                materials[i] = frame;
                changed = true;
            }

            if (changed)
                renderer.sharedMaterials = materials;

            if (isTape)
            {
                Bounds bounds = renderer.localBounds;
                BoxCollider blocker = renderer.gameObject.AddComponent<BoxCollider>();
                blocker.center = bounds.center;
                blocker.size = Vector3.Max(bounds.size, Vector3.one * 0.02f);
            }
        }
    }
}
