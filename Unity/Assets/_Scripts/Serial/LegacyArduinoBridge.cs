using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
#if !UNITY_ANDROID && !UNITY_IOS
using System.IO.Ports;
#endif
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.InputSystem;

public class LegacyArduinoBridge : MonoBehaviour
{
    public enum MatchPhase
    {
        Waiting,    // 待機：循環播放音樂 1
        Countdown,  // 倒數 3-2-1：停音樂 1，最一開始播一次倒數音效
        Playing,    // 進行中：播 GO! 並循環播放緊張音樂 2
        GameOver    // 結束：停音樂 2，播勝利／落敗音效後回音樂 1 循環
    }

    [Header("序列埠設定（僅 PC 直接連線使用，115200 bps）")]
    public string portName = "COM3";
    public int baudRate = 115200;
    public float sendRateHz = 15f;

    [Header("Wi-Fi UDP 轉發設定（Build 到 Quest 3S 會自動啟用）")]
    public bool useUdpInEditor = false;
    public string pcBridgeIp = "255.255.255.255"; // 建議填電腦的 Wi-Fi IPv4（例如 192.168.1.100），留 255.255.255.255 則自動廣播搜尋
    public int pcBridgePort = 9000;
    public int questListenPort = 9001;

    [Header("流程與按鈕設定")]
    public float startCountdownSeconds = 3f;
    public float goBannerSeconds = 0.7f;
    public float restartLockSeconds = 1.5f;
    public bool enableKeyboardStart = true;

    [Header("UI 提示文字顏色（直接在 Inspector 點色盤修改）")]
    public Color startPromptColor = Color.white;
    public Color countdown3Color = Color.red;
    public Color countdown2Color = new Color(1f, 0.55f, 0f, 1f);
    public Color countdown1Color = Color.green;
    public Color goColor = Color.green;
    public Color windWarningColor = Color.cyan;
    public Color winColor = Color.green;
    public Color loseColor = Color.red;

    [Header("蓄力與玩法參數")]
    public float prepDelaySeconds = 0.8f;
    public float boulderDropHeight = 8f;
    public float boulderDropGravity = 20f;
    public float boulderGroundY = 1.275f;
    public float joyDeadzone = 0.12f;
    public bool invertJoyY = false;
    public bool updateWarningDirectionDuringPrep = true;
    public float boulderSpeed = 8f;
    public float windSpeed = 7f;
    public float boulderManaCost = 15f;
    public float windManaCost = 70f;

    [Header("場景元件參考")]
    public GridCoordinateMapper gridMapper;
    public PlayerStatusAndCollision player;
    public VRStatusUIController hudUI;
    public GameAudioManager audioManager;
    public GameObject boulderPrefab;
    public GameObject windZonePrefab;
    public GameObject warningIndicatorPrefab;

    [Header("魔力與遊戲狀態 (0:待機/倒數 1:進行中 2:結束)")]
    public float currentMana = 100f;
    public float maxMana = 100f;
    public float manaRegenPerSec = 20f;
    public int gameState = 0;

    private const string HexChars = "0123456789ABCDEF";
    private const float HeartbeatInterval = 0.5f;

    private static readonly string[] Pattern3 =
    {
        "..XXXX..",
        ".X....X.",
        "......X.",
        "...XXX..",
        "......X.",
        "......X.",
        ".X....X.",
        "..XXXX.."
    };

    private static readonly string[] Pattern2 =
    {
        "..XXXX..",
        ".X....X.",
        "......X.",
        ".....X..",
        "....X...",
        "...X....",
        "..X.....",
        ".XXXXXX."
    };

    private static readonly string[] Pattern1 =
    {
        "...XX...",
        "..XXX...",
        "...XX...",
        "...XX...",
        "...XX...",
        "...XX...",
        "...XX...",
        ".XXXXXX."
    };

    private static readonly string[] PatternSmile =
    {
        ".XXXXXX.",
        "X......X",
        "X.X..X.X",
        "X......X",
        "X.X..X.X",
        "X..XX..X",
        "X......X",
        ".XXXXXX."
    };

    private static readonly string[] PatternSad =
    {
        ".XXXXXX.",
        "X......X",
        "X.X..X.X",
        "X......X",
        "X..XX..X",
        "X.X..X.X",
        "X......X",
        ".XXXXXX."
    };

#if !UNITY_ANDROID && !UNITY_IOS
    private SerialPort _serialPort;
#endif
    private UdpClient _udpClient;
    private IPEndPoint _udpTargetEndPoint;
    private Thread _readThread;
    private volatile bool _isRunning;
    private readonly ConcurrentQueue<string> _lineQueue = new ConcurrentQueue<string>();

    private InputAction _startMatchAction;

    private MatchPhase _phase = MatchPhase.Waiting;
    private bool _player2Won;
    private float _countdownTimer;
    private int _lastCountdownDigit = -1;
    private float _goBannerTimer;
    private float _restartLockTimer;
    private Vector3 _initialPlayerPos = new Vector3(0f, 0f, -4f);

    private float _latestJoyX;
    private float _latestJoyY;
    private bool _prevJoyPressed;

    private bool _isPrepping;
    private float _prepTimer;
    private int _pendingMode;      // 0 = 滾石, 1 = 風場
    private int _pendingZoneIndex; // 0 ~ 15
    private Vector3 _lockedFireDir = Vector3.back;
    private GameObject _warningInstance;
    private BoulderController _droppingBoulder;
    private readonly List<BoulderController> _activeBoulders = new List<BoulderController>();
    private Camera _playerCamera;

    private readonly byte[] _gridCells = new byte[64];
    private readonly char[] _hexBuffer = new char[32];
    private string _lastSentPacket = string.Empty;
    private float _sendTimer;
    private float _heartbeatTimer;

    private bool UsingUdp
    {
        get
        {
#if UNITY_ANDROID || UNITY_IOS
            return true;
#else
            return useUdpInEditor;
#endif
        }
    }

    private void Awake()
    {
        _startMatchAction = new InputAction("StartMatchButton", InputActionType.Button);
        _startMatchAction.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
        if (enableKeyboardStart)
        {
            _startMatchAction.AddBinding("<Keyboard>/space");
            _startMatchAction.AddBinding("<Keyboard>/enter");
        }
    }

    private void OnEnable()
    {
        _startMatchAction?.Enable();
    }

    private void OnDisable()
    {
        _startMatchAction?.Disable();
    }

    private void Start()
    {
        if (audioManager == null)
        {
            audioManager = GetComponent<GameAudioManager>();
            if (audioManager == null) audioManager = GameAudioManager.Instance;
        }

        if (player != null)
        {
            _initialPlayerPos = player.transform.position;
            player.OnPlayerEliminated += HandlePlayerEliminated;
            _playerCamera = player.GetComponentInChildren<Camera>();
        }

        if (UsingUdp)
        {
            StartUdpTransport();
        }
        else
        {
            StartSerialTransport();
        }

        EnterWaitingState();
    }

    private void StartUdpTransport()
    {
        try
        {
            _udpClient = new UdpClient(questListenPort);
            _udpClient.EnableBroadcast = true;

            IPAddress targetIp = IPAddress.Broadcast;
            if (!string.IsNullOrWhiteSpace(pcBridgeIp) && IPAddress.TryParse(pcBridgeIp.Trim(), out IPAddress parsed))
            {
                targetIp = parsed;
            }
            _udpTargetEndPoint = new IPEndPoint(targetIp, pcBridgePort);

            _isRunning = true;
            _readThread = new Thread(UdpReadLoop) { IsBackground = true };
            _readThread.Start();

            SendRawUdp("<HELLO>\n");
            Debug.Log($"[UDP] Listening on :{questListenPort} -> PC Bridge {_udpTargetEndPoint}");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[UDP] Init failed: {e.Message}");
        }
    }

    private void UdpReadLoop()
    {
        IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
        while (_isRunning && _udpClient != null)
        {
            try
            {
                byte[] data = _udpClient.Receive(ref remote);
                if (data == null || data.Length == 0) continue;

                // 收到 PC 轉發程式封包後，自動鎖定電腦單播 IP
                if (remote != null && remote.Address != null)
                {
                    _udpTargetEndPoint = new IPEndPoint(remote.Address, pcBridgePort);
                }

                string text = Encoding.UTF8.GetString(data);
                string[] lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < lines.Length; i++)
                {
                    string trimmed = lines[i].Trim();
                    if (!string.IsNullOrEmpty(trimmed) && trimmed != "<HELLO>")
                    {
                        _lineQueue.Enqueue(trimmed);
                    }
                }
            }
            catch (SocketException)
            {
                if (!_isRunning) break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception) { }
        }
    }

    private void SendRawUdp(string msg)
    {
        if (_udpClient == null || _udpTargetEndPoint == null) return;
        try
        {
            byte[] bytes = Encoding.UTF8.GetBytes(msg);
            _udpClient.Send(bytes, bytes.Length, _udpTargetEndPoint);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[UDP] Send failed: {e.Message}");
        }
    }

    private void StartSerialTransport()
    {
#if !UNITY_ANDROID && !UNITY_IOS
        try
        {
            _serialPort = new SerialPort(portName, baudRate)
            {
                ReadTimeout = 100,
                WriteTimeout = 100,
                NewLine = "\n",
                Encoding = Encoding.UTF8
            };
            _serialPort.Open();
            _isRunning = true;
            _readThread = new Thread(SerialReadLoop) { IsBackground = true };
            _readThread.Start();
            Debug.Log($"[Serial] Connected to {portName} ({baudRate} bps)");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Serial] Open failed: {e.Message}");
        }
#endif
    }

#if !UNITY_ANDROID && !UNITY_IOS
    private void SerialReadLoop()
    {
        while (_isRunning && _serialPort != null && _serialPort.IsOpen)
        {
            try
            {
                string line = _serialPort.ReadLine().Trim();
                if (!string.IsNullOrEmpty(line))
                {
                    _lineQueue.Enqueue(line);
                }
            }
            catch (TimeoutException) { }
            catch (Exception) { }
        }
    }
#endif

    private bool IsTransportReady()
    {
        if (UsingUdp)
        {
            return _udpClient != null && _udpTargetEndPoint != null;
        }
#if !UNITY_ANDROID && !UNITY_IOS
        return _serialPort != null && _serialPort.IsOpen;
#else
        return false;
#endif
    }

    private void EnterWaitingState()
    {
        ClearPrepState();
        ClearAllFieldObjects();

        _phase = MatchPhase.Waiting;
        gameState = 0;
        currentMana = maxMana;
        _goBannerTimer = 0f;

        if (player != null)
        {
            player.IsGameplayRunning = false;
            player.ResetPlayer(_initialPlayerPos);
        }

        if (hudUI != null)
        {
            hudUI.ResetTimer();
            hudUI.SetLayoutMode(VRStatusUIController.HudLayoutMode.PreGameCenter);
            hudUI.SetAlertMessage("DODGE THE ROCKS & SURVIVE\nPRESS A TO START", startPromptColor);
        }

        audioManager?.PlayLobbyBgm();
        ForceImmediateSerialSync();
    }

    private void StartCountdown()
    {
        ClearPrepState();
        ClearAllFieldObjects();

        _phase = MatchPhase.Countdown;
        gameState = 0;
        currentMana = maxMana;
        _countdownTimer = startCountdownSeconds;
        _lastCountdownDigit = -1;

        audioManager?.StopBgm();
        audioManager?.PlayCountdownTick();

        if (player != null)
        {
            player.IsGameplayRunning = false;
            player.ResetPlayer(_initialPlayerPos);
        }

        if (hudUI != null)
        {
            hudUI.ResetTimer();
            hudUI.SetLayoutMode(VRStatusUIController.HudLayoutMode.CountdownCenter);
        }

        UpdateCountdownVisual();
        ForceImmediateSerialSync();
    }

    private void BeginMatch()
    {
        _phase = MatchPhase.Playing;
        gameState = 1;
        currentMana = maxMana;
        _goBannerTimer = goBannerSeconds;

        if (player != null)
        {
            player.IsGameplayRunning = true;
        }

        if (hudUI != null)
        {
            hudUI.SetLayoutMode(VRStatusUIController.HudLayoutMode.CountdownCenter);
            hudUI.isTimerRunning = true;
            hudUI.SetAlertMessage("GO!", goColor);
        }

        audioManager?.PlayCountdownGo();
        audioManager?.PlayBattleBgm();
        ForceImmediateSerialSync();
    }

    private void UpdateCountdownVisual()
    {
        int digit = Mathf.Clamp(Mathf.CeilToInt(_countdownTimer), 1, 3);
        if (digit != _lastCountdownDigit)
        {
            _lastCountdownDigit = digit;
            if (hudUI != null)
            {
                Color c = digit == 3 ? countdown3Color : (digit == 2 ? countdown2Color : countdown1Color);
                hudUI.SetAlertMessage(digit.ToString(), c);
            }
            ForceImmediateSerialSync();
        }
    }

    private void ClearAllFieldObjects()
    {
        for (int i = _activeBoulders.Count - 1; i >= 0; i--)
        {
            if (_activeBoulders[i] != null)
            {
                _activeBoulders[i].StopRollingAudio();
                Destroy(_activeBoulders[i].gameObject);
            }
        }
        _activeBoulders.Clear();

        WindZoneController[] winds = FindObjectsByType<WindZoneController>(FindObjectsSortMode.None);
        for (int i = 0; i < winds.Length; i++)
        {
            if (winds[i] != null)
            {
                winds[i].StopWindAudio();
                Destroy(winds[i].gameObject);
            }
        }
    }

    private void StopAllFieldAudio()
    {
        for (int i = 0; i < _activeBoulders.Count; i++)
        {
            if (_activeBoulders[i] != null)
            {
                _activeBoulders[i].StopRollingAudio();
            }
        }

        WindZoneController[] winds = FindObjectsByType<WindZoneController>(FindObjectsSortMode.None);
        for (int i = 0; i < winds.Length; i++)
        {
            if (winds[i] != null)
            {
                winds[i].StopWindAudio();
            }
        }
    }

    private void ForceImmediateSerialSync()
    {
        _sendTimer = 1f / Mathf.Max(1f, sendRateHz);
        _lastSentPacket = string.Empty;
    }

    private void Update()
    {
        while (_lineQueue.TryDequeue(out string line))
        {
            ParseArduinoLine(line);
        }

        switch (_phase)
        {
            case MatchPhase.Waiting:
                if (_startMatchAction != null && _startMatchAction.WasPressedThisFrame())
                {
                    StartCountdown();
                }
                break;

            case MatchPhase.Countdown:
                _countdownTimer -= Time.deltaTime;
                if (_countdownTimer <= 0f)
                {
                    BeginMatch();
                }
                else
                {
                    UpdateCountdownVisual();
                }
                break;

            case MatchPhase.Playing:
                UpdatePlayingPhase();
                break;

            case MatchPhase.GameOver:
                if (_restartLockTimer > 0f)
                {
                    _restartLockTimer -= Time.deltaTime;
                }
                else if (_startMatchAction != null && _startMatchAction.WasPressedThisFrame())
                {
                    StartCountdown();
                }
                break;
        }

        SendGameStateToArduino();
    }

    private void UpdatePlayingPhase()
    {
        if (currentMana < maxMana)
        {
            currentMana = Mathf.Min(maxMana, currentMana + manaRegenPerSec * Time.deltaTime);
        }

        if (_goBannerTimer > 0f)
        {
            _goBannerTimer -= Time.deltaTime;
            if (_goBannerTimer <= 0f && hudUI != null)
            {
                hudUI.SetLayoutMode(VRStatusUIController.HudLayoutMode.InGame);
                if (!(_isPrepping && _pendingMode == 1))
                {
                    hudUI.ClearAlertMessage();
                }
            }
        }

        if (hudUI != null && hudUI.isTimerRunning && hudUI.remainingTime <= 0f)
        {
            EndGame(player2Won: false, "YOU WIN!\nPRESS A TO RESTART", winColor);
            return;
        }

        if (_isPrepping)
        {
            if (updateWarningDirectionDuringPrep && _warningInstance != null)
            {
                Vector3 liveDir = GetCurrentJoystickWorldDirection();
                RefreshWarningVisual(liveDir);
            }

            if (_pendingMode == 0)
            {
                if (_droppingBoulder == null)
                {
                    ClearPrepState();
                }
            }
            else
            {
                _prepTimer -= Time.deltaTime;
                if (_prepTimer <= 0f)
                {
                    ClearPrepState();
                    ExecuteWindFire();
                }
            }
        }
    }

    private void HandlePlayerEliminated(string reason)
    {
        if (_phase != MatchPhase.Playing) return;
        EndGame(player2Won: true, $"{reason} YOU LOSE!\nPRESS A TO RESTART", loseColor);
    }

    private void EndGame(bool player2Won, string message, Color color)
    {
        if (_phase == MatchPhase.GameOver) return;

        _phase = MatchPhase.GameOver;
        _player2Won = player2Won;
        _restartLockTimer = restartLockSeconds;
        gameState = 2;
        ClearPrepState();
        StopAllFieldAudio();

        if (player != null)
        {
            player.IsGameplayRunning = false;
        }

        if (hudUI != null)
        {
            hudUI.isTimerRunning = false;
            hudUI.SetLayoutMode(VRStatusUIController.HudLayoutMode.GameOverCenter);
            hudUI.SetAlertMessage(message, color);
        }

        audioManager?.PlayGameOverResult(player1Won: !player2Won);

        ForceImmediateSerialSync();
        Debug.Log($"[Game] Game Over (Player2Won={player2Won}): {message}");
    }

    private void ClearPrepState()
    {
        bool wasWindPrep = _isPrepping && _pendingMode == 1;

        if (_droppingBoulder != null)
        {
            _droppingBoulder.OnLanded -= HandleDroppingBoulderLanded;
            _droppingBoulder = null;
        }

        _isPrepping = false;

        if (_warningInstance != null)
        {
            Destroy(_warningInstance);
            _warningInstance = null;
        }

        if (wasWindPrep && hudUI != null && _phase == MatchPhase.Playing && _goBannerTimer <= 0f)
        {
            hudUI.ClearAlertMessage();
        }
    }

    private void ParseArduinoLine(string line)
    {
        if (line.StartsWith("<", StringComparison.Ordinal) && line.EndsWith(">", StringComparison.Ordinal))
        {
            string body = line.Substring(1, line.Length - 2);
            string[] tokens = body.Split(',');
            if (tokens.Length == 2 && tokens[0] == "KEY" && tokens[1].Length > 0)
            {
                if (TryMapKeyToZone(tokens[1][0], out int zone))
                {
                    StartPrep(mode: 0, zoneIndex: zone);
                }
                return;
            }

            if (tokens.Length == 4 && tokens[0] == "JOY")
            {
                if (float.TryParse(tokens[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float vx))
                {
                    _latestJoyX = Mathf.Abs(vx) < joyDeadzone ? 0f : vx;
                }
                if (float.TryParse(tokens[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float vy))
                {
                    _latestJoyY = Mathf.Abs(vy) < joyDeadzone ? 0f : vy;
                }

                bool pressedNow = tokens[3].Trim() == "1";
                HandleJoystickButtonEdge(pressedNow);
                return;
            }
        }

        int keyIdx = line.IndexOf(">>> 按下按鍵:", StringComparison.Ordinal);
        if (keyIdx >= 0)
        {
            string after = line.Substring(keyIdx + ">>> 按下按鍵:".Length).Trim();
            if (after.Length > 0 && TryMapKeyToZone(after[0], out int zone))
            {
                StartPrep(mode: 0, zoneIndex: zone);
            }
            return;
        }

        if (line.Contains("X:") && line.Contains("Y:"))
        {
            string[] parts = line.Split('|');
            if (parts.Length >= 2)
            {
                string xStr = parts[0].Replace("X:", "").Trim();
                string yStr = parts[1].Replace("Y:", "").Trim();

                if (float.TryParse(xStr, NumberStyles.Float, CultureInfo.InvariantCulture, out float vx))
                {
                    _latestJoyX = Mathf.Abs(vx) < joyDeadzone ? 0f : vx;
                }
                if (float.TryParse(yStr, NumberStyles.Float, CultureInfo.InvariantCulture, out float vy))
                {
                    _latestJoyY = Mathf.Abs(vy) < joyDeadzone ? 0f : vy;
                }
            }

            bool pressedNow = line.Contains("搖桿按鈕: 按下");
            HandleJoystickButtonEdge(pressedNow);
        }
    }

    private void HandleJoystickButtonEdge(bool pressedNow)
    {
        if (pressedNow && !_prevJoyPressed)
        {
            int windZone = gridMapper != null && player != null
                ? ZoneFromGrid(gridMapper.WorldToGrid(GetPlayerWorldPosition()))
                : 5;
            StartPrep(mode: 1, zoneIndex: windZone);
        }
        _prevJoyPressed = pressedNow;
    }

    private Vector3 GetCurrentJoystickWorldDirection()
    {
        float zAxis = invertJoyY ? -_latestJoyY : _latestJoyY;
        Vector3 dir = new Vector3(_latestJoyX, 0f, zAxis);
        if (dir.sqrMagnitude < 0.01f)
        {
            return Vector3.back;
        }
        return dir.normalized;
    }

    private Vector3 GetPlayerWorldPosition()
    {
        if (_playerCamera != null) return _playerCamera.transform.position;
        return player != null ? player.transform.position : Vector3.zero;
    }

    private void StartPrep(int mode, int zoneIndex)
    {
        if (_phase != MatchPhase.Playing || _isPrepping) return;

        float manaCost = mode == 0 ? boulderManaCost : windManaCost;
        if (currentMana < manaCost)
        {
            Debug.Log($"[Mana] Not enough mana: {currentMana:F1}/{manaCost:F0}");
            return;
        }

        currentMana = Mathf.Max(0f, currentMana - manaCost);
        _sendTimer = 1f / Mathf.Max(1f, sendRateHz);

        _isPrepping = true;
        _prepTimer = prepDelaySeconds;
        _pendingMode = mode;
        _pendingZoneIndex = zoneIndex;
        _lockedFireDir = GetCurrentJoystickWorldDirection();

        if (_warningInstance != null) Destroy(_warningInstance);
        if (gridMapper != null && warningIndicatorPrefab != null)
        {
            Vector3 pos = gridMapper.ZoneIndexToWorldCenter(zoneIndex, 0.05f);
            _warningInstance = Instantiate(warningIndicatorPrefab, pos, Quaternion.LookRotation(_lockedFireDir, Vector3.up));
            RefreshWarningVisual(_lockedFireDir);
        }

        if (mode == 0 && boulderPrefab != null)
        {
            Vector3 airSpawnPos = gridMapper != null
                ? gridMapper.ZoneIndexToWorldCenter(zoneIndex, boulderGroundY + boulderDropHeight)
                : new Vector3(0f, boulderGroundY + boulderDropHeight, 0f);

            GameObject rock = Instantiate(boulderPrefab, airSpawnPos, Quaternion.LookRotation(_lockedFireDir, Vector3.up));

            if (rock.TryGetComponent<BoulderController>(out var bc))
            {
                _activeBoulders.Add(bc);
                _droppingBoulder = bc;
                bc.OnLanded += HandleDroppingBoulderLanded;
                bc.BeginDrop(boulderGroundY, boulderDropGravity, _lockedFireDir, boulderSpeed);
            }
            else
            {
                ClearPrepState();
            }
        }

        if (mode == 1 && hudUI != null)
        {
            _goBannerTimer = 0f;
            hudUI.SetLayoutMode(VRStatusUIController.HudLayoutMode.InGame);
            hudUI.SetAlertMessage("WARNING: STRONG WIND!", windWarningColor);
        }
    }

    private void HandleDroppingBoulderLanded(BoulderController boulder)
    {
        if (boulder != _droppingBoulder) return;

        Vector3 dir = updateWarningDirectionDuringPrep
            ? GetCurrentJoystickWorldDirection()
            : _lockedFireDir;

        GameObject handoffWarning = _warningInstance;
        _warningInstance = null;

        ClearPrepState();

        if (boulder != null)
        {
            boulder.StartRolling(dir, boulderSpeed);
            if (handoffWarning != null)
            {
                boulder.AttachWarningIndicator(handoffWarning);
            }
        }
        else if (handoffWarning != null)
        {
            Destroy(handoffWarning);
        }
    }

    private void RefreshWarningVisual(Vector3 aimDir)
    {
        if (_warningInstance == null || gridMapper == null) return;

        Vector3 pos = gridMapper.ZoneIndexToWorldCenter(_pendingZoneIndex, 0.05f);
        if (_warningInstance.TryGetComponent<WarningIndicatorVisual>(out var visual))
        {
            visual.UpdateIndicator(pos, aimDir, showDirectionBar: _pendingMode == 0);
        }
        else
        {
            _warningInstance.transform.position = pos;
            _warningInstance.transform.rotation = Quaternion.LookRotation(aimDir, Vector3.up);
        }
    }

    private void ExecuteWindFire()
    {
        if (windZonePrefab == null) return;

        Vector3 dir = updateWarningDirectionDuringPrep
            ? GetCurrentJoystickWorldDirection()
            : _lockedFireDir;

        Vector3 windCenter = gridMapper != null
            ? new Vector3(gridMapper.arenaCenter.x, 1.5f, gridMapper.arenaCenter.z)
            : new Vector3(0f, 1.5f, 0f);

        GameObject wind = Instantiate(windZonePrefab, windCenter, Quaternion.LookRotation(dir, Vector3.up));
        if (wind.TryGetComponent<WindZoneController>(out var wc))
        {
            float arenaSpan = gridMapper != null ? gridMapper.arenaSize : 16f;
            wc.Initialize(dir, windSpeed, arenaSpan);
        }
    }

    private void SendGameStateToArduino()
    {
        if (!IsTransportReady() || gridMapper == null) return;

        float interval = 1f / Mathf.Max(1f, sendRateHz);
        _sendTimer += Time.deltaTime;
        _heartbeatTimer += Time.deltaTime;
        if (_sendTimer < interval) return;
        _sendTimer = 0f;

        string frameHex = BuildLedFrameHex();
        int manaInt = Mathf.Clamp(Mathf.RoundToInt(currentMana), 0, 100);
        string msg = $"<F,{frameHex},{manaInt},{gameState}>\n";

        if (msg == _lastSentPacket && _heartbeatTimer < HeartbeatInterval) return;

        _lastSentPacket = msg;
        _heartbeatTimer = 0f;

        if (UsingUdp)
        {
            SendRawUdp(msg);
        }
        else
        {
#if !UNITY_ANDROID && !UNITY_IOS
            try
            {
                _serialPort.Write(msg);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Serial] Write failed: {e.Message}");
            }
#endif
        }
    }

    private string BuildLedFrameHex()
    {
        Array.Clear(_gridCells, 0, 64);

        if (_phase == MatchPhase.Countdown)
        {
            int digit = Mathf.Clamp(Mathf.CeilToInt(_countdownTimer), 1, 3);
            if (digit == 3) DrawPattern(Pattern3, colorCode: 2);
            else if (digit == 2) DrawPattern(Pattern2, colorCode: 1);
            else DrawPattern(Pattern1, colorCode: 3);
        }
        else if (_phase == MatchPhase.GameOver)
        {
            if (_player2Won)
            {
                DrawPattern(PatternSmile, colorCode: 3);
            }
            else
            {
                DrawPattern(PatternSad, colorCode: 2);
            }
        }
        else
        {
            for (int i = _activeBoulders.Count - 1; i >= 0; i--)
            {
                if (_activeBoulders[i] == null)
                {
                    _activeBoulders.RemoveAt(i);
                }
            }

            if (_phase == MatchPhase.Playing)
            {
                for (int i = 0; i < _activeBoulders.Count; i++)
                {
                    BoulderController bc = _activeBoulders[i];
                    if (bc.CurrentState == BoulderController.BoulderState.FallingOffEdge) continue;

                    Vector3 origin = bc.transform.position;
                    if (!IsInsideArena(origin)) continue;

                    Vector3 dir = (bc == _droppingBoulder && updateWarningDirectionDuringPrep)
                        ? GetCurrentJoystickWorldDirection()
                        : bc.MoveDirection;

                    MarkWarningRay(origin, dir);
                }

                for (int i = 0; i < _activeBoulders.Count; i++)
                {
                    BoulderController bc = _activeBoulders[i];
                    if (bc.CurrentState == BoulderController.BoulderState.FallingOffEdge) continue;

                    Vector3 bp = bc.transform.position;
                    if (!IsInsideArena(bp)) continue;

                    Vector2Int bg = gridMapper.WorldToGrid(bp);
                    _gridCells[bg.y * 8 + bg.x] = 2;
                }
            }

            if (player != null && !player.IsEliminated)
            {
                Vector3 pp = GetPlayerWorldPosition();
                if (IsInsideArena(pp))
                {
                    Vector2Int pg = gridMapper.WorldToGrid(pp);
                    _gridCells[pg.y * 8 + pg.x] = 3;
                }
            }
        }

        for (int i = 0; i < 32; i++)
        {
            int nibble = ((_gridCells[i * 2] & 0x03) << 2) | (_gridCells[i * 2 + 1] & 0x03);
            _hexBuffer[i] = HexChars[nibble];
        }

        return new string(_hexBuffer);
    }

    private void DrawPattern(string[] pattern, byte colorCode)
    {
        for (int y = 0; y < 8 && y < pattern.Length; y++)
        {
            string row = pattern[y];
            for (int x = 0; x < 8 && x < row.Length; x++)
            {
                if (row[x] == 'X')
                {
                    _gridCells[y * 8 + x] = colorCode;
                }
            }
        }
    }

    private void MarkWarningRay(Vector3 origin, Vector3 direction)
    {
        Vector3 flatDir = new Vector3(direction.x, 0f, direction.z);
        if (flatDir.sqrMagnitude < 0.001f) return;
        flatDir.Normalize();

        float maxDist = gridMapper.arenaSize * 1.5f;
        const float step = 0.5f;

        for (float d = 0f; d <= maxDist; d += step)
        {
            Vector3 p = origin + flatDir * d;
            if (!IsInsideArena(p)) break;

            Vector2Int g = gridMapper.WorldToGrid(p);
            int idx = g.y * 8 + g.x;
            if (_gridCells[idx] == 0)
            {
                _gridCells[idx] = 1;
            }
        }
    }

    private bool IsInsideArena(Vector3 pos)
    {
        return pos.x >= gridMapper.MinX && pos.x <= gridMapper.MaxX &&
               pos.z >= gridMapper.MinZ && pos.z <= gridMapper.MaxZ;
    }

    private bool TryMapKeyToZone(char key, out int zoneIndex)
    {
        const string layout = "123A456B789C*0#D";
        int idx = layout.IndexOf(key);
        zoneIndex = idx;
        return idx >= 0;
    }

    private int ZoneFromGrid(Vector2Int grid)
    {
        int zoneCol = Mathf.Clamp(grid.x / 2, 0, 3);
        int zoneRow = Mathf.Clamp(grid.y / 2, 0, 3);
        return zoneRow * 4 + zoneCol;
    }

    private void OnDestroy()
    {
        if (player != null)
        {
            player.OnPlayerEliminated -= HandlePlayerEliminated;
        }
        if (_droppingBoulder != null)
        {
            _droppingBoulder.OnLanded -= HandleDroppingBoulderLanded;
        }

        _startMatchAction?.Dispose();

        _isRunning = false;
        if (_udpClient != null)
        {
            _udpClient.Close();
            _udpClient = null;
        }
        if (_readThread != null && _readThread.IsAlive) _readThread.Join(200);
#if !UNITY_ANDROID && !UNITY_IOS
        if (_serialPort != null && _serialPort.IsOpen) _serialPort.Close();
#endif
    }
}