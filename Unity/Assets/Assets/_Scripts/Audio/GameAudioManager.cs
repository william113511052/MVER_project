using System.Collections;
using UnityEngine;

public class GameAudioManager : MonoBehaviour
{
    public static GameAudioManager Instance { get; private set; }

    [Header("背景音樂 (BGM)")]
    public AudioClip lobbyBgm;          // 音樂 1：待機與結束後循環播放
    public AudioClip battleBgm;         // 音樂 2：正式對戰時的緊張音樂
    public float battleBgmStartDelay = 0.2f; // GO! 後延遲幾秒才開始播音樂 2
    [Range(0f, 1f)] public float bgmVolume = 0.45f;

    [Header("倒數與勝負音效 (2D)")]
    public AudioClip countdownTickClip; // 倒數音效（最一開始播一次）
    public AudioClip countdownGoClip;   // GO! 音效
    public AudioClip winClip;           // 玩家 1 勝利音效
    public AudioClip loseClip;          // 玩家 1 落敗音效
    [Range(0f, 1f)] public float uiSfxVolume = 0.85f;

    [Header("場地、滾石與玩家音效")]
    public AudioClip boulderLandClip;     // 滾石砸到地面的重擊聲
    public AudioClip boulderRollLoopClip; // 滾石持續滾動循環聲
    public AudioClip windLoopClip;        // 風場風聲
    public AudioClip playerHitClip;       // 玩家被滾石砸中音效
    public AudioClip dashClip;            // 玩家 1 滑步 (Dash) 音效
    [Range(0f, 1f)] public float sfxVolume = 0.9f;

    [Header("結束音效播完後切回音樂 1 的緩衝秒數")]
    public float postResultDelay = 0.3f;

    private AudioSource _bgmSource;
    private AudioSource _uiSfxSource;
    private Coroutine _bgmDelayCoroutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        _bgmSource = gameObject.AddComponent<AudioSource>();
        _bgmSource.loop = true;
        _bgmSource.playOnAwake = false;
        _bgmSource.spatialBlend = 0f;

        _uiSfxSource = gameObject.AddComponent<AudioSource>();
        _uiSfxSource.loop = false;
        _uiSfxSource.playOnAwake = false;
        _uiSfxSource.spatialBlend = 0f;
    }

    public void PlayLobbyBgm()
    {
        CancelPendingBgmRoutine();
        if (lobbyBgm == null) return;

        if (_bgmSource.clip == lobbyBgm && _bgmSource.isPlaying)
        {
            _bgmSource.volume = bgmVolume;
            return;
        }

        _bgmSource.clip = lobbyBgm;
        _bgmSource.volume = bgmVolume;
        _bgmSource.loop = true;
        _bgmSource.Play();
    }

    public void PlayBattleBgm()
    {
        CancelPendingBgmRoutine();
        if (battleBgm == null) return;

        if (battleBgmStartDelay > 0f)
        {
            _bgmDelayCoroutine = StartCoroutine(PlayBattleBgmAfterDelay(battleBgmStartDelay));
        }
        else
        {
            StartBattleBgmNow();
        }
    }

    private IEnumerator PlayBattleBgmAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        _bgmDelayCoroutine = null;
        StartBattleBgmNow();
    }

    private void StartBattleBgmNow()
    {
        if (battleBgm == null) return;
        _bgmSource.clip = battleBgm;
        _bgmSource.volume = bgmVolume;
        _bgmSource.loop = true;
        _bgmSource.Play();
    }

    public void StopBgm()
    {
        CancelPendingBgmRoutine();
        if (_bgmSource != null && _bgmSource.isPlaying)
        {
            _bgmSource.Stop();
        }
    }

    public void PlayCountdownTick()
    {
        if (countdownTickClip != null)
        {
            _uiSfxSource.PlayOneShot(countdownTickClip, uiSfxVolume);
        }
    }

    public void PlayCountdownGo()
    {
        if (countdownGoClip != null)
        {
            _uiSfxSource.PlayOneShot(countdownGoClip, uiSfxVolume);
        }
    }

    public void PlayPlayerHit()
    {
        if (playerHitClip != null)
        {
            _uiSfxSource.PlayOneShot(playerHitClip, sfxVolume);
        }
    }

    public void PlayDash()
    {
        if (dashClip != null)
        {
            _uiSfxSource.PlayOneShot(dashClip, sfxVolume);
        }
    }

    public void PlayGameOverResult(bool player1Won)
    {
        StopBgm();

        AudioClip resultClip = player1Won ? winClip : loseClip;
        float waitSeconds = 1.5f;

        if (resultClip != null)
        {
            _uiSfxSource.PlayOneShot(resultClip, uiSfxVolume);
            waitSeconds = resultClip.length + postResultDelay;
        }

        _bgmDelayCoroutine = StartCoroutine(ReturnToLobbyBgmAfterDelay(waitSeconds));
    }

    private IEnumerator ReturnToLobbyBgmAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        _bgmDelayCoroutine = null;
        PlayLobbyBgm();
    }

    private void CancelPendingBgmRoutine()
    {
        if (_bgmDelayCoroutine != null)
        {
            StopCoroutine(_bgmDelayCoroutine);
            _bgmDelayCoroutine = null;
        }
    }
}