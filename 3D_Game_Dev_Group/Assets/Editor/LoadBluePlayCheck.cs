using System.Reflection;
using UnityEditor;
using UnityEngine;

internal static class LoadBluePlayCheck
{
    [MenuItem("Tools/Prepare Load Blue Play Check %#&b")]
    private static void Prepare()
    {
        if (!EditorApplication.isPlaying)
            return;
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var center = Object.FindAnyObjectByType<WaterPurificationCenterInteraction>();
        var mission = center.gameObject.AddComponent<PurificationRepairMission>();
        if (!mission.Initialize())
            return;
        typeof(PurificationRepairMission).GetField("stage", fields).SetValue(mission, 3);
        typeof(PurificationRepairMission).GetMethod("BeginStage", fields).Invoke(mission, null);
        typeof(WaterPurificationCenterInteraction).GetField("repairMission", fields).SetValue(center, mission);
        var actor = GameObject.Find("god").transform;
        var player = Object.FindAnyObjectByType<PlayerMovement>();
        var controller = player.GetComponent<CharacterController>();
        Vector3 spot = actor.position + Vector3.right * 3f;
        for (int i = 0; i < 8; i++)
        {
            Vector3 candidate = actor.position + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.right * 3f;
            if (Physics.Raycast(candidate + Vector3.up * 8f, Vector3.down, out RaycastHit ground, 20f))
            {
                candidate.y = ground.point.y + 0.1f;
                if (Mathf.Abs(candidate.y - actor.position.y) < 1f)
                {
                    spot = candidate;
                    break;
                }
            }
        }
        Vector3 towards = actor.position - spot;
        towards.y = 0f;
        controller.enabled = false;
        player.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(towards));
        player.ResetMotionForTeleport();
        controller.enabled = true;
        var oak = GameObject.Find("Oak clearing flowers and grass");
        Debug.Log($"Load Blue check: {oak?.transform.childCount} plants, actor {actor.position}, player {spot}");
    }
}
