using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class WaterPurificationCenterInteraction : MonoBehaviour
{
    [SerializeField, Min(0f)] private float enterDistance = 8f;
    [SerializeField, Min(0f)] private float doorDistance = 5f;
    [SerializeField, Min(0f)] private float promptRepeatDelay = 2f;

    private PlayerMovement player;
    private GameManager game;
    private Renderer centerRenderer;
    private bool insideCenter;
    private Vector3 outsidePosition;
    private Quaternion outsideRotation;
    private Vector3 insideDoorPosition;
    private float nextPromptTime;

    private void Awake()
    {
        centerRenderer = GetComponentInChildren<Renderer>(true);
    }

    private void Start()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        game = GameManager.Instance;
    }

    private void Update()
    {
        if (Time.timeScale <= 0f)
            return;

        if (player == null)
            player = FindAnyObjectByType<PlayerMovement>();
        if (game == null)
            game = GameManager.Instance;
        if (player == null || game == null || !player.isActiveAndEnabled || centerRenderer == null)
            return;

        // A water recovery teleport or another respawn must return the interaction
        // to its outside state so the player can enter again when they come back.
        if (insideCenter && HorizontalDistance(player.transform.position, insideDoorPosition) >
            Mathf.Max(doorDistance * 4f, 20f))
            insideCenter = false;

        if (insideCenter)
        {
            if (HorizontalDistance(player.transform.position, insideDoorPosition) > doorDistance)
                return;

            ShowPrompt("Press E to go outside");
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                MovePlayer(outsidePosition, outsideRotation);
                insideCenter = false;
                nextPromptTime = Time.time + 2.5f;
                game.ShowMessage("You are outside the Water Purification Center.");
            }
            return;
        }

        Bounds bounds = centerRenderer.bounds;
        Vector3 nearestPoint = bounds.ClosestPoint(player.transform.position);
        if (HorizontalDistance(player.transform.position, nearestPoint) > enterDistance)
            return;

        ShowPrompt("Enter the Water Purification Center - Press E");
        if (Keyboard.current == null || !Keyboard.current.eKey.wasPressedThisFrame)
            return;

        outsidePosition = player.transform.position;
        outsideRotation = player.transform.rotation;
        // Keep the current ground height; the renderer's bounds bottom can be below
        // ground level and put the character into the water recovery trigger.
        insideDoorPosition = new Vector3(bounds.center.x, outsidePosition.y, bounds.center.z);
        MovePlayer(insideDoorPosition, outsideRotation);
        insideCenter = true;
        nextPromptTime = Time.time + 2.5f;
        game.ShowMessage("You are inside the Water Purification Center.");
    }

    private void ShowPrompt(string message)
    {
        if (Time.time < nextPromptTime)
            return;

        nextPromptTime = Time.time + promptRepeatDelay;
        game.ShowMessage(message);
    }

    private void MovePlayer(Vector3 position, Quaternion rotation)
    {
        CharacterController controller = player.GetComponent<CharacterController>();
        bool wasEnabled = controller != null && controller.enabled;
        if (wasEnabled)
            controller.enabled = false;

        player.transform.SetPositionAndRotation(position, rotation);

        if (wasEnabled)
            controller.enabled = true;
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        Vector2 offset = new Vector2(a.x - b.x, a.z - b.z);
        return offset.magnitude;
    }
}
