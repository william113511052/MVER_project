using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class WindZoneController : MonoBehaviour
{
    [Header("風場推力與持續時間")]
    public float windSpeed = 7f;
    public float duration = 3f;
    public bool pushAlongTransformForward = false;
    public Vector3 windDirection = Vector3.forward;

    private void Start()
    {
        Destroy(gameObject, duration);
    }

    public void Initialize(Vector3 direction, float speed)
    {
        Vector3 flatDir = new Vector3(direction.x, 0f, direction.z);
        windDirection = flatDir.sqrMagnitude > 0.001f ? flatDir.normalized : Vector3.forward;
        windSpeed = speed;
    }

    private void OnTriggerStay(Collider other)
    {
        PlayerStatusAndCollision player = other.GetComponentInParent<PlayerStatusAndCollision>();
        if (player == null) return;

        Vector3 dir = pushAlongTransformForward ? transform.forward : windDirection;
        player.ApplyWindForce(dir, windSpeed);
    }
}