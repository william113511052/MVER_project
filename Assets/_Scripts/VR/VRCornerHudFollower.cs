using UnityEngine;

public class VRCornerHudFollower : MonoBehaviour
{
    [Header("追蹤目標")]
    public Transform targetCamera;

    [Header("左下角相對位置（公尺）")]
    public float followDistance = 1.2f;
    public float leftOffset = -0.35f;
    public float downOffset = -0.22f;
    public float smoothSpeed = 10f;

    private void Awake()
    {
        if (targetCamera == null && Camera.main != null)
        {
            targetCamera = Camera.main.transform;
        }
    }

    private void LateUpdate()
    {
        if (targetCamera == null) return;

        Vector3 flatForward = targetCamera.forward;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude < 0.0001f)
        {
            flatForward = Vector3.forward;
        }
        flatForward.Normalize();

        Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward).normalized;

        Vector3 desiredPos =
            targetCamera.position +
            flatForward * followDistance +
            flatRight * leftOffset +
            Vector3.up * downOffset;

        transform.position = Vector3.Lerp(transform.position, desiredPos, smoothSpeed * Time.deltaTime);

        Quaternion desiredRot = Quaternion.LookRotation(transform.position - targetCamera.position, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, smoothSpeed * Time.deltaTime);
    }
}