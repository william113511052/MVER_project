using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public class BoulderController : MonoBehaviour
{
    [Header("移動與生命週期")]
    public float moveSpeed = 8f;
    public float rollSpinSpeed = 360f;
    public float lifeTime = 8f;

    [Header("碰撞設定")]
    public string wallTag = "Wall";
    public float arenaHalfSize = 8.2f;

    private Vector3 _moveDirection = Vector3.back;
    private Rigidbody _rb;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
    }

    private void Start()
    {
        Destroy(gameObject, lifeTime);
    }

    public void Initialize(Vector3 direction, float speed)
    {
        Vector3 flatDir = new Vector3(direction.x, 0f, direction.z);
        _moveDirection = flatDir.sqrMagnitude > 0.001f ? flatDir.normalized : Vector3.back;
        moveSpeed = speed;
    }

    private void FixedUpdate()
    {
        Vector3 step = _moveDirection * (moveSpeed * Time.fixedDeltaTime);
        _rb.MovePosition(_rb.position + step);

        Vector3 spinAxis = Vector3.Cross(Vector3.up, _moveDirection);
        if (spinAxis.sqrMagnitude > 0.001f)
        {
            transform.Rotate(spinAxis.normalized, rollSpinSpeed * Time.fixedDeltaTime, Space.World);
        }

        if (Mathf.Abs(transform.position.x) > arenaHalfSize || Mathf.Abs(transform.position.z) > arenaHalfSize)
        {
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(wallTag))
        {
            Destroy(gameObject);
            return;
        }

        PlayerStatusAndCollision player = other.GetComponentInParent<PlayerStatusAndCollision>();
        if (player != null)
        {
            player.TakeRockHit(_moveDirection);
            Destroy(gameObject);
        }
    }
}