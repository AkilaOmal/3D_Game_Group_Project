
//using UnityEngine;

//public class BoatCameraFollow : MonoBehaviour
//{
//    public Transform target;

//    public float distance = 7f;
//    public float height = 4f;
//    public float smoothSpeed = 5f;

//    void LateUpdate()
//    {
//        if (target == null)
//        {
//            return;
//        }

//        Vector3 wantedPosition =
//            target.position -
//            target.forward * distance +
//            Vector3.up * height;

//        transform.position = Vector3.Lerp(
//            transform.position,
//            wantedPosition,
//            smoothSpeed * Time.deltaTime
//        );

//        transform.LookAt(target.position + Vector3.up * 1.5f);
//    }
//}




using UnityEngine;

public class BoatCameraFollow : MonoBehaviour
{
    public Transform target;

    public float distance = 15f;
    public float height = 8f;
    public float smoothSpeed = 5f;

    void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        // Camera eka boat eke passe saha uda thiyanna
        Vector3 wantedPosition = target.position
            + new Vector3(0f, height, -distance);

        transform.position = Vector3.Lerp(
            transform.position,
            wantedPosition,
            smoothSpeed * Time.deltaTime
        );

        // Boat eka balanna
        transform.LookAt(target.position);
    }
}
