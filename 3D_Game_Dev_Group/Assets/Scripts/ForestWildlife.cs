using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

internal sealed class ForestWildlife : MonoBehaviour
{
    private sealed class Animal
    {
        public Transform root;
        public Vector3 home, goal;
        public float speed, nextMove, clipTime;
        public bool walking;
        public AnimationClip idle, walk, clip;
        public Animator animator;
        public PlayableGraph graph;
        public AnimationClipPlayable playable;
    }

    private sealed class Flock
    {
        public Vector3 center;
        public float radius, phase, speed;
        public readonly List<Transform> birds = new();
    }

    private readonly List<Animal> animals = new();
    private readonly List<Flock> flocks = new();
    private Terrain[] terrain;
    private float waterHeight;
    private Bounds riverBounds;
    private System.Random random;

    internal static void Spawn(Transform river, Transform player)
    {
        if (river == null || player == null || !river.TryGetComponent(out Renderer surface))
            return;
        var host = new GameObject("Forest Wildlife");
        host.transform.SetParent(river.root, true);
        var wildlife = host.AddComponent<ForestWildlife>();
        wildlife.terrain = Terrain.activeTerrains;
        wildlife.waterHeight = river.position.y;
        wildlife.riverBounds = surface.bounds;
        wildlife.random = new System.Random(827319);
        wildlife.Populate(player.position);
    }

    private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    private bool Ground(Vector3 position, out float y, bool walkable)
    {
        foreach (Terrain tile in terrain)
        {
            Vector3 start = tile.GetPosition();
            Vector3 local = position - start;
            Vector3 size = tile.terrainData.size;
            if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z)
                continue;

            y = tile.SampleHeight(position) + start.y;
            return !walkable || (y > waterHeight + 1.2f &&
                tile.terrainData.GetSteepness(local.x / size.x, local.z / size.z) < 25f);
        }
        y = waterHeight;
        return false;
    }

    private bool Habitat(Vector3 candidate, out Vector3 grounded)
    {
        grounded = candidate;
        if (!Ground(candidate, out float y, true))
            return false;
        grounded.y = y;
        return !Physics.CheckSphere(grounded + Vector3.up * 0.65f, 0.40f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    private void Populate(Vector3 start)
    {
        AddSpecies("Deer", start, 12, 1.6f, 2.4f, "Walk");
        AddSpecies("Rabbit", start, 22, 0.55f, 2f, "Run");

        GameObject gull = Resources.Load<GameObject>("ForestWildlife/Gull");
        if (gull == null)
        {
            Debug.LogWarning("Forest wildlife gull model is missing.", this);
            return;
        }

        for (int i = 0; i < 5; i++)
        {
            float angle = i * Mathf.PI * 2f / 5f + Range(-.22f, .22f);
            float distance = i == 0 ? 44f : Range(95f, 230f);
            Vector3 center = start + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * distance;
            center.x = Mathf.Clamp(center.x, riverBounds.min.x + 40f, riverBounds.max.x - 40f);
            center.z = Mathf.Clamp(center.z, riverBounds.min.z + 40f, riverBounds.max.z - 40f);
            float radius = Range(20f, 33f);
            float peak = waterHeight;
            for (int j = 0; j < 48; j++)
            {
                float a = j * Mathf.PI / 24f;
                Vector3 sample = center + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (radius + 8f);
                if (Ground(sample, out float height, false))
                    peak = Mathf.Max(peak, height);
            }

            center.y = Mathf.Max(peak, start.y) + Range(25f, 38f);
            var flock = new Flock { center = center, radius = radius, phase = angle, speed = Range(.15f, .25f) };
            var parent = new GameObject($"Bird Flock {i + 1}").transform;
            parent.SetParent(transform, false);
            int count = random.Next(6, 10);
            for (int j = 0; j < count; j++)
                flock.birds.Add(Model(gull, parent, "Flying Gull", Range(1.05f, 1.4f), false, out _));
            flocks.Add(flock);
        }
    }

    private void AddSpecies(string species, Vector3 start, int count, float height, float speed, string movement)
    {
        string resource = "ForestWildlife/" + species;
        GameObject model = Resources.Load<GameObject>(resource);
        if (model == null)
        {
            Debug.LogWarning($"Forest wildlife {species} model is missing.", this);
            return;
        }

        AnimationClip[] clips = Resources.LoadAll<AnimationClip>(resource);
        AnimationClip FindClip(string requested) => System.Array.Find(clips, value =>
            value.name == requested || value.name.EndsWith("|" + requested, System.StringComparison.Ordinal));
        AnimationClip idle = FindClip("Idle");
        AnimationClip walk = FindClip(movement);

        for (int i = 0; i < count; i++)
        {
            for (int attempt = 0; attempt < 40; attempt++)
            {
                float range = i < 3 ? 80f : 370f;
                Vector3 candidate = start + new Vector3(Range(-range, range), 0f, Range(-range, range));
                if ((candidate - start).sqrMagnitude < 20f * 20f ||
                    !Habitat(candidate, out Vector3 position) ||
                    animals.Exists(other => (other.home - position).sqrMagnitude < 36f))
                    continue;

                Transform root = Model(model, transform, species, height * Range(.85f, 1.15f),
                    true, out Transform visual);
                root.SetPositionAndRotation(position, Quaternion.Euler(0f, Range(0f, 360f), 0f));
                var animal = new Animal { root = root, home = position, goal = position,
                    speed = speed * Range(.8f, 1.2f), nextMove = Time.time + Range(.6f, 3.5f),
                    animator = visual.GetComponentInChildren<Animator>(), idle = idle, walk = walk };
                animals.Add(animal);
                SetClip(animal, idle);
                break;
            }
        }
    }

    private static Transform Model(GameObject asset, Transform parent, string name, float size,
        bool ground, out Transform visual)
    {
        var root = new GameObject(name).transform;
        root.SetParent(parent, false);
        visual = Instantiate(asset, root).transform;
        Transform accessory = System.Array.Find(visual.GetComponentsInChildren<Transform>(), part => part.name == "Carrot");
        if (accessory != null)
            accessory.gameObject.SetActive(false);
        Renderer[] renderers = visual.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return root;

        Bounds box = renderers[0].bounds;
        foreach (Renderer renderer in renderers)
            box.Encapsulate(renderer.bounds);
        Vector3 anchor = box.center;
        if (ground)
            anchor.y = box.min.y;
        float scale = size / Mathf.Max(.001f, ground ? box.size.y : Mathf.Max(box.size.x, box.size.z));
        visual.localScale *= scale;
        visual.localPosition -= root.InverseTransformPoint(anchor) * scale;
        return root;
    }

    private static void SetClip(Animal animal, AnimationClip clip)
    {
        if (animal.animator == null || clip == null || animal.clip == clip || clip.legacy)
            return;
        if (animal.graph.IsValid())
            animal.graph.Destroy();
        animal.clip = clip;
        animal.clipTime = 0f;
        animal.animator.applyRootMotion = false;
        animal.graph = PlayableGraph.Create(animal.root.name + " Wildlife Animation");
        animal.graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        animal.playable = AnimationClipPlayable.Create(animal.graph, clip);
        AnimationPlayableOutput.Create(animal.graph, "Wildlife", animal.animator).SetSourcePlayable(animal.playable);
        animal.graph.Play();
    }

    private void Update()
    {
        float now = Time.time;
        float delta = Time.deltaTime;
        if (delta <= 0f)
            return;

        foreach (Animal animal in animals)
        {
            if (!animal.walking && now >= animal.nextMove)
            {
                animal.nextMove = now + Range(1.5f, 5f);
                Vector3 candidate = animal.home + new Vector3(Range(-14f, 14f), 0f, Range(-14f, 14f));
                if (Habitat(candidate, out animal.goal))
                {
                    animal.walking = true;
                    SetClip(animal, animal.walk);
                }
            }

            if (animal.walking)
            {
                Vector3 direction = animal.goal - animal.root.position;
                direction.y = 0f;
                Vector3 next = animal.root.position + Vector3.ClampMagnitude(direction, animal.speed * delta);
                if (direction.sqrMagnitude < .2f || !Habitat(next, out Vector3 ground) ||
                    Mathf.Abs(ground.y - animal.root.position.y) > .5f)
                {
                    animal.walking = false;
                    animal.nextMove = now + Range(1.5f, 4.5f);
                    SetClip(animal, animal.idle);
                }
                else
                {
                    animal.root.position = ground;
                    animal.root.rotation = Quaternion.RotateTowards(animal.root.rotation,
                        Quaternion.LookRotation(direction), 200f * delta);
                }
            }

            if (animal.graph.IsValid())
            {
                animal.clipTime = Mathf.Repeat(animal.clipTime + delta, Mathf.Max(.01f, animal.clip.length));
                animal.playable.SetTime(animal.clipTime);
                animal.graph.Evaluate(0f);
            }
        }

        foreach (Flock flock in flocks)
        for (int i = 0; i < flock.birds.Count; i++)
        {
            float angle = now * flock.speed + flock.phase - i / 3 * .14f;
            float radius = flock.radius + (i % 3 - 1) * 3f;
            Vector3 movement = new(Mathf.Sin(angle) * radius, Mathf.Sin(angle * 2f + i) * 1.7f,
                Mathf.Cos(angle) * radius);
            Quaternion direction = Quaternion.LookRotation(new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle)));
            flock.birds[i].SetPositionAndRotation(flock.center + movement,
                direction * Quaternion.Euler(0f, 0f, Mathf.Sin(now * .9f + i) * 12f));
        }
    }

    private void OnDestroy()
    {
        foreach (Animal animal in animals)
            if (animal.graph.IsValid())
                animal.graph.Destroy();
    }
}
