using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public class BoulderController : MonoBehaviour
{
    public enum BoulderState
    {
        Dropping,       // 剛生成，從空中垂直落下（尚未滾動）
        Rolling,        // 已落地，在場地內水平滾動
        FallingOffEdge  // 已滾出場地邊緣，往深淵下墜
    }

    [Header("移動與生命週期")]
    public float moveSpeed = 8f;
    public float rollSpinSpeed = 360f;
    public float lifeTime = 12f;

    [Header("空中落下與場外墜落")]
    public float groundY = 1.275f;    // 滾石半徑（貼地時的中心高度）
    public float dropGravity = 20f;   // 剛生成從空中落下的重力
    public Vector3 arenaCenter = Vector3.zero;
    public float arenaHalfSize = 8f;  // 對應 16x16 地板邊緣 (+-8)
    public float fallGravity = 18f;   // 滾出場外後的重力加速度
    public float despawnY = -12f;     // 低於此高度即消失

    [Header("滾動預警條")]
    public bool showProjectionWhileRolling = false; // 滾動時是否保留球底紅圈

    public BoulderState CurrentState { get; private set; } = BoulderState.Rolling;
    public bool IsFalling => CurrentState == BoulderState.FallingOffEdge;

    /// <summary>當滾石從空中首次落地時觸發</summary>
    public event Action<BoulderController> OnLanded;

    private Vector3 _moveDirection = Vector3.back;
    private Rigidbody _rb;
    private float _verticalVelocity;
    private bool _hasHit;

    private GameObject _attachedWarningObj;
    private WarningIndicatorVisual _attachedWarningVisual;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _rb.useGravity = false;
        _rb.isKinematic = true;
        _rb.constraints = RigidbodyConstraints.None;
    }

    private void Start()
    {
        Destroy(gameObject, lifeTime);
    }

    /// <summary>從空中開始垂直落下，落地時會觸發 OnLanded</summary>
    public void BeginDrop(float targetGroundY, float gravity, Vector3 fallbackDirection, float speed)
    {
        groundY = targetGroundY;
        dropGravity = gravity;
        moveSpeed = speed;

        Vector3 flatDir = new Vector3(fallbackDirection.x, 0f, fallbackDirection.z);
        _moveDirection = flatDir.sqrMagnitude > 0.001f ? flatDir.normalized : Vector3.back;

        _verticalVelocity = 0f;
        CurrentState = BoulderState.Dropping;
    }

    /// <summary>開始沿指定方向水平滾動</summary>
    public void StartRolling(Vector3 direction, float speed)
    {
        Vector3 flatDir = new Vector3(direction.x, 0f, direction.z);
        _moveDirection = flatDir.sqrMagnitude > 0.001f ? flatDir.normalized : Vector3.back;
        moveSpeed = speed;
        _verticalVelocity = 0f;
        CurrentState = BoulderState.Rolling;
        UpdateAttachedWarning();
    }

    // 保留舊呼叫介面相容性
    public void Initialize(Vector3 direction, float speed)
    {
        StartRolling(direction, speed);
    }

    /// <summary>接手預警條，讓滾石邊滾邊收起後方路徑</summary>
    public void AttachWarningIndicator(GameObject warningObj)
    {
        DestroyAttachedWarning();
        _attachedWarningObj = warningObj;
        _attachedWarningVisual = warningObj != null ? warningObj.GetComponent<WarningIndicatorVisual>() : null;
        UpdateAttachedWarning();
    }

    private void FixedUpdate()
    {
        if (CurrentState == BoulderState.Dropping)
        {
            _verticalVelocity -= dropGravity * Time.fixedDeltaTime;
            Vector3 nextPos = _rb.position + Vector3.up * (_verticalVelocity * Time.fixedDeltaTime);

            if (nextPos.y <= groundY)
            {
                nextPos.y = groundY;
                _verticalVelocity = 0f;
                _rb.MovePosition(nextPos);

                CurrentState = BoulderState.Rolling;
                OnLanded?.Invoke(this);
            }
            else
            {
                _rb.MovePosition(nextPos);
            }
            return;
        }

        // === Rolling 或 FallingOffEdge 階段 ===
        Vector3 delta = _moveDirection * (moveSpeed * Time.fixedDeltaTime);

        if (CurrentState == BoulderState.Rolling)
        {
            float dx = Mathf.Abs(_rb.position.x - arenaCenter.x);
            float dz = Mathf.Abs(_rb.position.z - arenaCenter.z);
            if (dx > arenaHalfSize || dz > arenaHalfSize)
            {
                CurrentState = BoulderState.FallingOffEdge;
                DestroyAttachedWarning();
            }
        }

        if (CurrentState == BoulderState.FallingOffEdge)
        {
            _verticalVelocity -= fallGravity * Time.fixedDeltaTime;
            delta.y = _verticalVelocity * Time.fixedDeltaTime;
        }

        Vector3 movedPos = _rb.position + delta;
        _rb.MovePosition(movedPos);

        Vector3 spinAxis = Vector3.Cross(Vector3.up, _moveDirection);
        if (spinAxis.sqrMagnitude > 0.001f)
        {
            Quaternion deltaRot = Quaternion.AngleAxis(rollSpinSpeed * Time.fixedDeltaTime, spinAxis.normalized);
            _rb.MoveRotation(deltaRot * _rb.rotation);
        }

        if (movedPos.y < despawnY)
        {
            Destroy(gameObject);
        }
    }

    private void LateUpdate()
    {
        if (CurrentState == BoulderState.Rolling && _attachedWarningObj != null)
        {
            UpdateAttachedWarning();
        }
    }

    private void UpdateAttachedWarning()
    {
        if (_attachedWarningObj == null) return;

        if (CurrentState != BoulderState.Rolling)
        {
            DestroyAttachedWarning();
            return;
        }

        Vector3 groundOrigin = new Vector3(transform.position.x, 0.05f, transform.position.z);
        if (_attachedWarningVisual != null)
        {
            _attachedWarningVisual.UpdateIndicator(
                groundOrigin,
                _moveDirection,
                showDirectionBar: true,
                showProjection: showProjectionWhileRolling,
                clampToMinLength: false);
        }
    }

    private void DestroyAttachedWarning()
    {
        if (_attachedWarningObj != null)
        {
            Destroy(_attachedWarningObj);
            _attachedWarningObj = null;
            _attachedWarningVisual = null;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_hasHit) return;
        if (CurrentState == BoulderState.FallingOffEdge && _rb.position.y < 0f) return;

        PlayerStatusAndCollision player = other.GetComponentInParent<PlayerStatusAndCollision>();
        if (player != null)
        {
            _hasHit = true;

            Vector3 hitDir = _moveDirection;
            if (CurrentState == BoulderState.Dropping)
            {
                Vector3 away = player.transform.position - transform.position;
                away.y = 0f;
                hitDir = away.sqrMagnitude > 0.001f ? away.normalized : _moveDirection;
            }

            player.TakeRockHit(hitDir);
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        DestroyAttachedWarning();
    }
}