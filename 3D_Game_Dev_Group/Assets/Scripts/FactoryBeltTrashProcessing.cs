using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class FactoryBeltTrashProcessing : MonoBehaviour
{
    private const float Reach = 5f;
    private const float TravelSpeed = 5f;
    private const int Reward = 70;
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

    private GameObject trash;
    private Transform player;
    private Renderer tape;
    private int tapeSlot;
    private Vector3 start;
    private Vector3 end;
    private bool processing;
    private float nextPrompt;
    private AudioSource rollingAudio;
    private AudioClip rollingClip;

    public void Prepare(GameObject unloadedTrash, Transform disposalPlayer)
    {
        trash = unloadedTrash;
        player = disposalPlayer;
        foreach (Renderer candidate in GetComponentsInChildren<Renderer>())
        {
            Material[] materials = candidate.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] != null &&
                    (materials[i].name == "Factory Belt Tape" || materials[i].name == "Tape"))
                {
                    tape = candidate;
                    tapeSlot = i;
                    break;
                }
            }
            if (tape != null)
                break;
        }

        if (tape == null)
        {
            Debug.LogWarning("FactoryBelt has no Tape material to animate.", this);
            enabled = false;
            return;
        }

        Bounds bounds = tape.localBounds;
        Vector3 x = Horizontal(tape.transform.TransformVector(Vector3.right * bounds.extents.x));
        Vector3 y = Horizontal(tape.transform.TransformVector(Vector3.up * bounds.extents.y));
        Vector3 z = Horizontal(tape.transform.TransformVector(Vector3.forward * bounds.extents.z));
        Vector3 axis = x.sqrMagnitude > y.sqrMagnitude ? x : y;
        if (z.sqrMagnitude > axis.sqrMagnitude)
            axis = z;

        Vector3 center = tape.transform.TransformPoint(bounds.center);
        center.y = tape.bounds.max.y;
        start = center - axis * 0.9f;
        end = center + axis * 0.9f;

        GameObject factory = GameObject.Find("RecycleFactory");
        Vector3 destination = factory != null ? factory.transform.position : trash.transform.position;
        bool startIsCloser = Horizontal(start - destination).sqrMagnitude <
            Horizontal(end - destination).sqrMagnitude;
        if (factory != null ? startIsCloser : !startIsCloser)
            (start, end) = (end, start);
    }

    private void Update()
    {
        if (processing || trash == null || player == null || Time.timeScale <= 0f ||
            Horizontal(player.position - start).sqrMagnitude > Reach * Reach ||
            Mathf.Abs(player.position.y - start.y) > Reach)
            return;

        GameManager game = GameManager.Instance;
        if (game == null)
            return;

        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            processing = true;
            StartCoroutine(ProcessTrash(game));
        }
        else if (Time.time >= nextPrompt)
        {
            game.ShowMessage("Press F to start the factory belt");
            nextPrompt = Time.time + 2.5f;
        }
    }

    private IEnumerator ProcessTrash(GameManager game)
    {
        StartRollingSound();
        Material original = tape.sharedMaterials[tapeSlot];
        Material movingTape = new Material(original);
        Material[] materials = tape.sharedMaterials;
        materials[tapeSlot] = movingTape;
        tape.sharedMaterials = materials;
        Vector2 initialOffset = movingTape.HasProperty(BaseMap)
            ? movingTape.GetTextureOffset(BaseMap) : Vector2.zero;

        float lift = 0f;
        Renderer[] wasteRenderers = trash.GetComponentsInChildren<Renderer>();
        foreach (Renderer renderer in wasteRenderers)
            lift = Mathf.Max(lift, trash.transform.position.y - renderer.bounds.min.y);
        Vector3 height = Vector3.up * lift;
        float duration = Mathf.Max(0.25f, Vector3.Distance(start, end) / TravelSpeed);
        for (float elapsed = 0f; elapsed < duration && trash != null; elapsed += Time.deltaTime)
        {
            trash.transform.position = Vector3.Lerp(start, end, elapsed / duration) + height;
            if (movingTape.HasProperty(BaseMap))
                movingTape.SetTextureOffset(BaseMap, initialOffset + Vector2.down * elapsed);
            yield return null;
        }

        materials = tape.sharedMaterials;
        materials[tapeSlot] = original;
        tape.sharedMaterials = materials;
        Destroy(movingTape);
        StopRollingSound();
        if (trash == null)
            yield break;

        trash.transform.position = end + height;
        trash.SetActive(false);
        game.AwardPoints(Reward);
        VillageConversation leader = FindAnyObjectByType<VillageConversation>();
        if (leader != null)
            leader.QueueRecyclingDebrief();
        game.ShowMessage("Trash processed. +70 points. Return to the Village Leader.");
    }

    private void StartRollingSound()
    {
        const int sampleRate = 22050;
        float[] samples = new float[sampleRate * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / sampleRate;
            float pulse = 0.65f + 0.35f * Mathf.Cos(2f * Mathf.PI * 9f * t);
            float rollers = Mathf.Sin(2f * Mathf.PI * 73f * t) * 0.25f
                + Mathf.Sin(2f * Mathf.PI * 117f * t) * 0.12f;
            float rattle = Mathf.Sin(2f * Mathf.PI * 263f * t)
                * Mathf.Sin(2f * Mathf.PI * 347f * t) * 0.08f;
            samples[i] = pulse * (rollers + rattle);
        }

        rollingClip = AudioClip.Create("Factory belt rolling", samples.Length, 1, sampleRate, false);
        rollingClip.SetData(samples, 0);
        rollingAudio = gameObject.AddComponent<AudioSource>();
        rollingAudio.playOnAwake = false;
        rollingAudio.clip = rollingClip;
        rollingAudio.loop = true;
        rollingAudio.spatialBlend = 1f;
        rollingAudio.minDistance = 5f;
        rollingAudio.maxDistance = 35f;
        rollingAudio.volume = 0.45f;
        rollingAudio.Play();
    }

    private void StopRollingSound()
    {
        if (rollingAudio != null)
            rollingAudio.Stop();
        if (rollingClip != null)
            Destroy(rollingClip);
        rollingClip = null;
    }

    private void OnDisable()
    {
        StopRollingSound();
    }

    private static Vector3 Horizontal(Vector3 value)
    {
        value.y = 0f;
        return value;
    }
}
