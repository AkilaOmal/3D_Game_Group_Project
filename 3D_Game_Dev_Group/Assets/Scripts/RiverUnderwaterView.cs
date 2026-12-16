using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

internal sealed class RiverUnderwaterView : MonoBehaviour
{
    private static readonly int EffectWeight = Shader.PropertyToID("_EffectWeight");
    private static readonly int SurfaceHeight = Shader.PropertyToID("_SurfaceHeight");
    private PlayerMovement player;
    private float surface;
    private Bounds river;
    private Camera view;
    private UniversalAdditionalCameraData cameraData;
    private CameraOverrideOption previousDepth;
    private MeshRenderer overlay;
    private Mesh mesh;
    private Material material;
    private float cameraBlend;
    private float haze;

    internal void Configure(PlayerMovement owner, float surfaceHeight, Bounds riverBounds)
    {
        player = owner;
        surface = surfaceHeight;
        river = riverBounds;
    }

    private void OnEnable() => CinemachineCore.CameraUpdatedEvent.AddListener(UpdateView);

    private void UpdateView(CinemachineBrain brain)
    {
        Camera output = brain.OutputCamera;
        if (player == null || output == null || !output.CompareTag("MainCamera"))
            return;
        if (view != output)
        {
            ReleaseView();
            view = output;
        }

        float playerDepth = surface - player.transform.position.y;
        float desiredBlend = player.isActiveAndEnabled && player.IsDiving
            ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1.65f, playerDepth))
            : 0f;
        cameraBlend = Mathf.MoveTowards(cameraBlend, desiredBlend, 5f * Time.unscaledDeltaTime);
        Transform cameraTransform = output.transform;
        if (cameraBlend > 0f)
        {
            Vector3 position = cameraTransform.position;
            Vector3 focus = player.transform.position + Vector3.up * 0.65f;
            Vector3 offset = position - focus;
            Vector3 submerged = focus + Vector3.ClampMagnitude(offset, 5.5f);
            submerged.y = Mathf.Min(submerged.y, surface - 0.45f);
            Vector3 adjusted = Vector3.Lerp(position, submerged, cameraBlend);
            Vector3 look = focus - adjusted;
            if (look.sqrMagnitude > 0.01f)
                cameraTransform.SetPositionAndRotation(adjusted,
                    Quaternion.Slerp(cameraTransform.rotation, Quaternion.LookRotation(look), cameraBlend));
        }

        Vector3 eye = cameraTransform.position;
        bool overRiver = eye.x >= river.min.x && eye.x <= river.max.x &&
            eye.z >= river.min.z && eye.z <= river.max.z;
        float desiredHaze = player.isActiveAndEnabled && overRiver
            ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.02f, 0.35f, surface - eye.y))
            : 0f;
        haze = Mathf.MoveTowards(haze, desiredHaze, 8f * Time.unscaledDeltaTime);
        if (haze > 0f && overlay == null)
            CreateOverlay();
        if (overlay != null)
        {
            overlay.enabled = haze > 0f;
            material.SetFloat(EffectWeight, haze);
            if (cameraData != null)
                cameraData.requiresDepthOption = haze > 0f ? CameraOverrideOption.On : previousDepth;
        }
    }

    private void CreateOverlay()
    {
        Shader shader = Resources.Load<Shader>("RiverUnderwater");
        if (shader == null)
            return;

        var quad = new GameObject("Underwater river view", typeof(MeshFilter), typeof(MeshRenderer));
        quad.transform.SetParent(view.transform, false);
        quad.transform.localPosition = Vector3.forward * (view.nearClipPlane + 0.05f);
        mesh = new Mesh { name = "Underwater screen quad" };
        mesh.vertices = new[]
        {
            new Vector3(-1f, -1f, 0f), new Vector3(-1f, 1f, 0f),
            new Vector3(1f, 1f, 0f), new Vector3(1f, -1f, 0f)
        };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
        quad.GetComponent<MeshFilter>().sharedMesh = mesh;
        material = new Material(shader);
        material.SetFloat(SurfaceHeight, surface);
        overlay = quad.GetComponent<MeshRenderer>();
        overlay.sharedMaterial = material;
        overlay.shadowCastingMode = ShadowCastingMode.Off;
        overlay.receiveShadows = false;
        if (view.TryGetComponent(out cameraData))
            previousDepth = cameraData.requiresDepthOption;
    }

    private void ReleaseView()
    {
        if (cameraData != null)
            cameraData.requiresDepthOption = previousDepth;
        if (overlay != null)
        {
            overlay.enabled = false;
            Destroy(overlay.gameObject);
        }
        if (material != null)
            Destroy(material);
        if (mesh != null)
            Destroy(mesh);
        overlay = null;
        cameraData = null;
        material = null;
        mesh = null;
        cameraBlend = haze = 0f;
    }

    private void OnDisable()
    {
        CinemachineCore.CameraUpdatedEvent.RemoveListener(UpdateView);
        ReleaseView();
        view = null;
    }
}
