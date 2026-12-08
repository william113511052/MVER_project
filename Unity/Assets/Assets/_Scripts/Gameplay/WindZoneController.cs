using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class WindZoneController : MonoBehaviour
{
    [Header("風場推力與持續時間")]
    public float windSpeed = 7f;
    public float duration = 3f;
    public bool pushAlongTransformForward = true;
    public Vector3 windDirection = Vector3.forward;

    private BoxCollider _boxCollider;

    private void Awake()
    {
        _boxCollider = GetComponent<BoxCollider>();
        _boxCollider.isTrigger = true;
    }

    private void Start()
    {
        Destroy(gameObject, duration);
    }

    public void Initialize(Vector3 direction, float speed, float fullArenaSize = -1f)
    {
        Vector3 flatDir = new Vector3(direction.x, 0f, direction.z);
        windDirection = flatDir.sqrMagnitude > 0.001f ? flatDir.normalized : Vector3.forward;
        windSpeed = speed;

        // 同步旋轉物件，讓粒子特效與 transform.forward 一致指向吹風方向
        transform.rotation = Quaternion.LookRotation(windDirection, Vector3.up);

        if (fullArenaSize > 0f && _boxCollider != null)
        {
            _boxCollider.size = new Vector3(fullArenaSize, _boxCollider.size.y, fullArenaSize);
        }
    }

    private void OnTriggerStay(Collider other)
    {
        PlayerStatusAndCollision player = other.GetComponentInParent<PlayerStatusAndCollision>();
        if (player == null) return;

        Vector3 dir = pushAlongTransformForward ? transform.forward : windDirection;
        player.ApplyWindForce(dir, windSpeed);
    }
}