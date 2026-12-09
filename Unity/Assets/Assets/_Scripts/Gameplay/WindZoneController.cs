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
    private AudioSource _windAudio;
    private float _elapsed;
    private float _baseVolume = 0.8f;

    private void Awake()
    {
        _boxCollider = GetComponent<BoxCollider>();
        _boxCollider.isTrigger = true;
    }

    private void Start()
    {
        StartWindAudio();
        Destroy(gameObject, duration);
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        if (_windAudio != null && _windAudio.isPlaying)
        {
            const float fadeOutSeconds = 0.35f;
            float remain = duration - _elapsed;
            if (remain < fadeOutSeconds)
            {
                _windAudio.volume = _baseVolume * Mathf.Clamp01(remain / fadeOutSeconds);
            }
        }
    }

    private void StartWindAudio()
    {
        GameAudioManager audioMgr = GameAudioManager.Instance;
        if (audioMgr == null || audioMgr.windLoopClip == null) return;

        _windAudio = GetComponent<AudioSource>();
        if (_windAudio == null)
        {
            _windAudio = gameObject.AddComponent<AudioSource>();
        }
        _baseVolume = audioMgr.sfxVolume;
        _windAudio.clip = audioMgr.windLoopClip;
        _windAudio.volume = _baseVolume;
        _windAudio.loop = true;
        _windAudio.spatialBlend = 0.25f; // 環繞整個競技場的風聲
        _windAudio.Play();
    }

    public void StopWindAudio()
    {
        if (_windAudio != null && _windAudio.isPlaying)
        {
            _windAudio.Stop();
        }
    }

    public void Initialize(Vector3 direction, float speed, float fullArenaSize = -1f)
    {
        Vector3 flatDir = new Vector3(direction.x, 0f, direction.z);
        windDirection = flatDir.sqrMagnitude > 0.001f ? flatDir.normalized : Vector3.forward;
        windSpeed = speed;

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