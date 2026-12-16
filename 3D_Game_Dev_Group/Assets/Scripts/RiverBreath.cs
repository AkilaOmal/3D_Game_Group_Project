using UnityEngine;

internal sealed class RiverBreath : MonoBehaviour
{
    private const float BreathCapacity = 30f;
    private const float WarningTime = 8f;
    private PlayerMovement player;
    private Transform riverSurface;
    private Vector3 checkpoint;
    private Quaternion checkpointRotation;
    private float remaining = BreathCapacity;
    private GUIStyle heading;

    internal void Configure(PlayerMovement owner, Transform surface)
    {
        player = owner;
        riverSurface = surface;
        Transform safePoint = owner.GetComponent<CannotSwim>()?.safePoint;
        checkpoint = safePoint != null ? safePoint.position : owner.transform.position;
        checkpointRotation = owner.transform.rotation;
    }

    private void Update()
    {
        if (player == null || !player.isActiveAndEnabled || Time.timeScale <= 0f)
            return;

        remaining = player.IsHoldingBreath
            ? Mathf.Max(0f, remaining - Time.deltaTime)
            : Mathf.Min(BreathCapacity, remaining + Time.deltaTime * 15f);
        if (remaining > 0f)
            return;

        FindAnyObjectByType<PurificationRepairMission>()?.RestartRiverObjectives();
        CharacterController controller = player.GetComponent<CharacterController>();
        controller.enabled = false;
        player.transform.SetPositionAndRotation(checkpoint, checkpointRotation);
        controller.enabled = true;
        player.ResetMotionForTeleport();
        if (riverSurface != null)
        {
            foreach (Collider surfaceCollider in riverSurface.GetComponents<Collider>())
                if (surfaceCollider.enabled && !surfaceCollider.isTrigger)
                    Physics.IgnoreCollision(controller, surfaceCollider);
        }

        remaining = BreathCapacity;
        GameManager.Instance?.ShowMessage("Out of breath. Level 3 restarted. Check the notice board.", 5f);
    }

    private void OnGUI()
    {
        if (player == null || !player.isActiveAndEnabled || Time.timeScale <= 0f ||
            (!player.IsHoldingBreath && remaining >= BreathCapacity))
            return;

        heading ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            fontSize = 16
        };
        heading.normal.textColor = Color.white;
        heading.hover.textColor = Color.white;

        float width = Mathf.Min(360f, Screen.width - 32f);
        float left = (Screen.width - width) * 0.5f;
        bool low = remaining <= WarningTime && player.IsHoldingBreath;
        GUI.Box(new Rect(left, 16f, width, low ? 78f : 48f), GUIContent.none);
        GUI.Label(new Rect(left, 18f, width, 24f), $"BREATH  {Mathf.CeilToInt(remaining)}s", heading);
        Color previous = GUI.color;
        GUI.color = low ? new Color(1f, 0.5f, 0.15f) : new Color(0.22f, 0.86f, 0.95f);
        GUI.DrawTexture(new Rect(left + 12f, 46f, (width - 24f) * remaining / BreathCapacity, 8f),
            Texture2D.whiteTexture);
        GUI.color = previous;
        if (low)
            GUI.Label(new Rect(left, 61f, width, 27f), "Hold SPACE to surface and tread water", heading);
    }
}
