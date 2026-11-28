//using UnityEngine;

//public class BoatCameraFollow : MonoBehaviour
//{
//    [Header("Boat Target")]
//    public Transform target;

//    [Header("Camera Position")]
//    public Vector3 cameraOffset = new Vector3(0f, 5f, -12f);

//    [Header("Camera Settings")]
//    public float smoothSpeed = 5f;
//    public float lookHeight = 1.5f;

//    void LateUpdate()
//    {
//        if (target == null)
//            return;

//        // Fixed world position offset
//        Vector3 desiredPosition =
//            target.position + cameraOffset;

//        // Smooth position follow
//        transform.position = Vector3.Lerp(
//            transform.position,
//            desiredPosition,
//            smoothSpeed * Time.deltaTime
//        );

//        // Look at boat
//        Vector3 lookPosition =
//            target.position + Vector3.up * lookHeight;

//        transform.LookAt(lookPosition);
//    }
//}



using UnityEngine;

public class BoatCameraFollow : MonoBehaviour
{
    public Transform target;

    public float distance = 12f;
    public float height = 5f;
    public float lookHeight = 1.5f;

    void LateUpdate()
    {
        if (target == null) return;

        // Boat eke direction eka anuwa camera position eka hadanawa
        Vector3 behind = -target.forward * distance;

        // Boat ekata fixed distance ekakin camera eka thiyenawa
        Vector3 desiredPosition =
            target.position + behind + Vector3.up * height;

        transform.position = desiredPosition;

        // Camera eka boat eka balagena thiyenawa
        Vector3 lookPosition =
            target.position + Vector3.up * lookHeight;

        transform.LookAt(lookPosition);
    }
}
