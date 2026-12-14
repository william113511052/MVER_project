using UnityEngine;

public class VRCornerHudFollower : MonoBehaviour
{
    [Header("追蹤目標")]
    public Transform targetCamera;

    [Header("跟隨設定（公尺）")]
    public bool centerInFrontOfCamera = true; // 打勾後以視野正前方為中心，由 VRStatusUIController 負責各階段排版
    public float followDistance = 1.4f;
    public float leftOffset = 0f;
    public float downOffset = 0f;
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
        if (targetCamera == null)
        {
            if (Camera.main != null) targetCamera = Camera.main.transform;
            else return;
        }

        Vector3 flatForward = targetCamera.forward;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude < 0.0001f)
        {
            flatForward = Vector3.forward;
        }
        flatForward.Normalize();

        Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward).normalized;

        float xOff = centerInFrontOfCamera ? 0f : leftOffset;
        float yOff = centerInFrontOfCamera ? 0f : downOffset;

        Vector3 desiredPos =
            targetCamera.position +
            flatForward * followDistance +
            flatRight * xOff +
            Vector3.up * yOff;

        transform.position = Vector3.Lerp(transform.position, desiredPos, smoothSpeed * Time.deltaTime);

        Quaternion desiredRot = Quaternion.LookRotation(transform.position - targetCamera.position, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, smoothSpeed * Time.deltaTime);
    }
}