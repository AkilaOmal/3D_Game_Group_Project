using UnityEngine;

internal sealed class RiverFlowAudio : MonoBehaviour
{
    private const float Range = 2f;
    private PlayerMovement player;
    private CharacterController controller;
    private AudioSource source;
    private Renderer river;
    private Terrain terrain;
    private float nextCheck;
    private float targetVolume;

    internal void Configure(PlayerMovement owner, Transform water)
    {
        player = owner;
        controller = owner.GetComponent<CharacterController>();
        terrain = Terrain.activeTerrain;
        AudioClip clip = Resources.Load<AudioClip>("RiverFlow");
        if (terrain == null || clip == null || !water.TryGetComponent(out river))
        {
            enabled = false;
            return;
        }

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.clip = clip;
        source.volume = 0f;
    }

    private void Update()
    {
        if (!player.isActiveAndEnabled || Time.timeScale == 0f)
            targetVolume = 0f;
        else if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + 0.05f;
            float distance = DistanceToBank();
            targetVolume = distance <= Range ? Mathf.Lerp(0.85f, 0.45f, distance / Range) : 0f;
        }

        source.volume = Mathf.MoveTowards(source.volume, targetVolume, 2f * Time.unscaledDeltaTime);
        if (source.volume > 0f && !source.isPlaying)
            source.Play();
        else if (source.volume == 0f && source.isPlaying)
            source.Stop();
    }

    // The water plane also lies beneath the land. Probe the exposed shoreline
    // horizontally so the height of the player's pivot doesn't affect the range.
    private float DistanceToBank()
    {
        Bounds bounds = river.bounds;
        Vector3 origin = terrain.GetPosition();
        float surface = river.transform.position.y;
        bool IsWater(Vector3 p) =>
            p.x >= bounds.min.x && p.x <= bounds.max.x &&
            p.z >= bounds.min.z && p.z <= bounds.max.z &&
            terrain.SampleHeight(p) + origin.y < surface;

        // Measure from the capsule edge. Its center is offset from the model pivot.
        Bounds body = controller.bounds;
        Vector3 position = body.center;
        float radius = Mathf.Max(body.extents.x, body.extents.z);
        if (IsWater(position))
            return 0f;

        float nearest = Range + radius;
        bool found = false;
        const int directions = 24;
        for (int i = 0; i < directions; i++)
        {
            float angle = i * (2f * Mathf.PI / directions);
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            if (!IsWater(position + direction * nearest))
                continue;

            found = true;
            float dry = 0f;
            for (int j = 0; j < 5; j++)
            {
                float mid = (dry + nearest) * 0.5f;
                if (IsWater(position + direction * mid))
                    nearest = mid;
                else
                    dry = mid;
            }
        }
        return found ? Mathf.Max(0f, nearest - radius) : float.PositiveInfinity;
    }
}
