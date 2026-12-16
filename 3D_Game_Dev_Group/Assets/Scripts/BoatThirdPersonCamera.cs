
using UnityEngine;

public class BoatThirdPersonCamera : MonoBehaviour
{
    [Header("Target")]
    public Transform target;

    [Header("Camera Position")]
    public float distance = 9f;
    public float height = 5f;
    public float lookHeight = 1.5f;

    [Header("Smoothness")]
    public float positionSmooth = 5f;
    public float rotationSmooth = 8f;

    void LateUpdate()
    {
        if (target == null)
            return;

        // Position behind the boat
        Vector3 desiredPosition =
            target.position -
            target.forward * distance +
            Vector3.up * height;

        // Smooth camera movement
        transform.position = Vector3.Lerp(
            transform.position,
            desiredPosition,
            positionSmooth * Time.deltaTime
        );

        // Look at the boat
        Vector3 lookPosition =
            target.position +
            Vector3.up * lookHeight;

        Quaternion desiredRotation =
            Quaternion.LookRotation(
                lookPosition - transform.position
            );

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            desiredRotation,
            rotationSmooth * Time.deltaTime
        );
    }
}
