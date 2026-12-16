using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(AutomaticBoatCollector2))]
public sealed class BoatWaypointAutoStart : MonoBehaviour
{
    private IEnumerator Start()
    {
        // Level 1 pauses the game while its start menu is open.
        yield return new WaitUntil(() => Time.timeScale > 0f);

        AutomaticBoatCollector2 collector = GetComponent<AutomaticBoatCollector2>();
        if (collector.trashObjects == null || collector.trashObjects.Length == 0)
        {
            var trashObjects = new List<GameObject>();
            foreach (FloatingTrash trash in FindObjectsByType<FloatingTrash>())
            {
                if (trash.gameObject.scene == gameObject.scene)
                    trashObjects.Add(trash.gameObject);
            }

            collector.trashObjects = trashObjects.ToArray();
        }

        collector.StartCollection();
    }
}
