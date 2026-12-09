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
    public float groundY = 1.275f;
    public float dropGravity = 20f;
    public Vector3 arenaCenter = Vector3.zero;
    public float arenaHalfSize = 8f;
    public float fallGravity = 18f;
    public float despawnY = -12f;

    [Header("音效時機微調")]
    public float landAudioLeadTime = 0.1f; // 落地前提前幾秒播放砸地聲

    [Header("滾動預警條")]
    public bool showProjectionWhileRolling = false;

    public BoulderState CurrentState { get; private set; } = BoulderState.Rolling;
    public bool IsFalling => CurrentState == BoulderState.FallingOffEdge;
    public Vector3 MoveDirection => _moveDirection;

    public event Action<BoulderController> OnLanded;

    private Vector3 _moveDirection = Vector3.back;
    private Rigidbody _rb;
    private AudioSource _impactAudioSource; // 專用：砸地音效
    private AudioSource _rollAudioSource;   // 專用：持續滾動音效
    private float _verticalVelocity;
    private bool _hasPlayedLandAudio;
    private bool _hasHit;

    private GameObject _attachedWarningObj;
    private WarningIndicatorVisual _attachedWarningVisual;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _rb.useGravity = false;
        _rb.isKinematic = true;
        _rb.constraints = RigidbodyConstraints.None;

        _impactAudioSource = ConfigureSpatialAudioSource(gameObject.AddComponent<AudioSource>(), loop: false);
        _rollAudioSource = ConfigureSpatialAudioSource(gameObject.AddComponent<AudioSource>(), loop: true);
    }

    private AudioSource ConfigureSpatialAudioSource(AudioSource src, bool loop)
    {
        src.playOnAwake = false;
        src.loop = loop;
        src.spatialBlend = 0.75f; // 保留 VR 3D 方向感，同時遠處也聽得清楚
        src.minDistance = 4f;
        src.maxDistance = 30f;
        src.rolloffMode = AudioRolloffMode.Linear;
        return src;
    }

    private void Start()
    {
        Destroy(gameObject, lifeTime);
    }

    public void BeginDrop(float targetGroundY, float gravity, Vector3 fallbackDirection, float speed)
    {
        groundY = targetGroundY;
        dropGravity = gravity;
        moveSpeed = speed;

        Vector3 flatDir = new Vector3(fallbackDirection.x, 0f, fallbackDirection.z);
        _moveDirection = flatDir.sqrMagnitude > 0.001f ? flatDir.normalized : Vector3.back;

        _verticalVelocity = 0f;
        _hasPlayedLandAudio = false;
        CurrentState = BoulderState.Dropping;
        StopRollingAudio();
    }

    public void StartRolling(Vector3 direction, float speed)
    {
        Vector3 flatDir = new Vector3(direction.x, 0f, direction.z);
        _moveDirection = flatDir.sqrMagnitude > 0.001f ? flatDir.normalized : Vector3.back;
        moveSpeed = speed;
        _verticalVelocity = 0f;
        CurrentState = BoulderState.Rolling;
        UpdateAttachedWarning();
        StartRollingAudio();
    }

    public void Initialize(Vector3 direction, float speed)
    {
        StartRolling(direction, speed);
    }

    public void AttachWarningIndicator(GameObject warningObj)
    {
        DestroyAttachedWarning();
        _attachedWarningObj = warningObj;
        _attachedWarningVisual = warningObj != null ? warningObj.GetComponent<WarningIndicatorVisual>() : null;
        UpdateAttachedWarning();
    }

    public void StopRollingAudio()
    {
        if (_rollAudioSource != null && _rollAudioSource.isPlaying)
        {
            _rollAudioSource.Stop();
        }
    }

    private void PlayLandAudio()
    {
        if (_hasPlayedLandAudio) return;
        _hasPlayedLandAudio = true;

        GameAudioManager audioMgr = GameAudioManager.Instance;
        if (audioMgr != null && audioMgr.boulderLandClip != null && _impactAudioSource != null)
        {
            _impactAudioSource.PlayOneShot(audioMgr.boulderLandClip, audioMgr.sfxVolume);
        }
    }

    private void StartRollingAudio()
    {
        GameAudioManager audioMgr = GameAudioManager.Instance;
        if (audioMgr != null && audioMgr.boulderRollLoopClip != null && _rollAudioSource != null)
        {
            _rollAudioSource.clip = audioMgr.boulderRollLoopClip;
            _rollAudioSource.volume = audioMgr.sfxVolume;
            _rollAudioSource.loop = true;
            if (!_rollAudioSource.isPlaying)
            {
                _rollAudioSource.Play();
            }
        }
    }

    private float EstimateTimeToLand(float currentY)
    {
        float heightLeft = currentY - groundY;
        if (heightLeft <= 0f) return 0f;

        float downSpeed = Mathf.Max(0f, -_verticalVelocity);
        if (dropGravity <= 0.001f)
        {
            return downSpeed > 0.001f ? heightLeft / downSpeed : float.PositiveInfinity;
        }

        // 解 0.5*g*t^2 + v*t - h = 0 得到精準剩餘落地時間
        float disc = downSpeed * downSpeed + 2f * dropGravity * heightLeft;
        return (-downSpeed + Mathf.Sqrt(disc)) / dropGravity;
    }

    private void FixedUpdate()
    {
        if (CurrentState == BoulderState.Dropping)
        {
            _verticalVelocity -= dropGravity * Time.fixedDeltaTime;
            Vector3 nextPos = _rb.position + Vector3.up * (_verticalVelocity * Time.fixedDeltaTime);

            // 距離落地剩餘時間 <= landAudioLeadTime（預設 0.1 秒）時提前播放砸地音效
            if (!_hasPlayedLandAudio && EstimateTimeToLand(nextPos.y) <= landAudioLeadTime)
            {
                PlayLandAudio();
            }

            if (nextPos.y <= groundY)
            {
                nextPos.y = groundY;
                _verticalVelocity = 0f;
                _rb.MovePosition(nextPos);

                CurrentState = BoulderState.Rolling;
                PlayLandAudio();     // 保底（若尚未提前觸發）
                StartRollingAudio(); // 獨立 AudioSource 開始播放滾動聲
                OnLanded?.Invoke(this);
            }
            else
            {
                _rb.MovePosition(nextPos);
            }
            return;
        }

        Vector3 delta = _moveDirection * (moveSpeed * Time.fixedDeltaTime);

        if (CurrentState == BoulderState.Rolling)
        {
            float dx = Mathf.Abs(_rb.position.x - arenaCenter.x);
            float dz = Mathf.Abs(_rb.position.z - arenaCenter.z);
            if (dx > arenaHalfSize || dz > arenaHalfSize)
            {
                CurrentState = BoulderState.FallingOffEdge;
                DestroyAttachedWarning();
                StopRollingAudio();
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

            GameAudioManager.Instance?.PlayPlayerHit();
            player.TakeRockHit(hitDir);
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        StopRollingAudio();
        DestroyAttachedWarning();
    }
}