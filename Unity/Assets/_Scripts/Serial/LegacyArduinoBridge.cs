using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO.Ports;
using System.Text;
using System.Threading;
using UnityEngine;

public class LegacyArduinoBridge : MonoBehaviour
{
    [Header("序列埠設定（115200 bps）")]
    public string portName = "COM3";
    public int baudRate = 115200;
    public float sendRateHz = 20f;

    [Header("蓄力與玩法參數")]
    public float prepDelaySeconds = 0.8f;    // 風場蓄力時間
    public float boulderDropHeight = 8f;     // 滾石空中生成高度（離地距離）
    public float boulderDropGravity = 20f;   // 滾石空中落下的重力加速度
    public float boulderGroundY = 1.275f;    // 滾石貼地時的中心高度
    public float joyDeadzone = 0.12f;
    public bool invertJoyY = false;
    public bool updateWarningDirectionDuringPrep = true;
    public float boulderSpeed = 8f;
    public float windSpeed = 7f;
    public float windManaCost = 30f;

    [Header("場景元件參考")]
    public GridCoordinateMapper gridMapper;
    public PlayerStatusAndCollision player;
    public VRStatusUIController hudUI;
    public GameObject boulderPrefab;
    public GameObject windZonePrefab;
    public GameObject warningIndicatorPrefab;

    [Header("魔力與遊戲狀態 (0:待機 1:進行中 2:結束)")]
    public float currentMana = 100f;
    public float maxMana = 100f;
    public float manaRegenPerSec = 10f;
    public int gameState = 1;

    private SerialPort _serialPort;
    private Thread _readThread;
    private volatile bool _isRunning;
    private readonly ConcurrentQueue<string> _lineQueue = new ConcurrentQueue<string>();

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
    private Transform _activeBoulder;
    private float _sendTimer;

    private void Start()
    {
        if (player != null)
        {
            player.OnPlayerEliminated += HandlePlayerEliminated;
        }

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
            _readThread = new Thread(ReadLoop) { IsBackground = true };
            _readThread.Start();
            Debug.Log($"[Serial] 已連線至 {portName} ({baudRate} bps)");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Serial] 開啟失敗: {e.Message}");
        }
    }

    private void ReadLoop()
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

    private void Update()
    {
        while (_lineQueue.TryDequeue(out string line))
        {
            ParseArduinoLine(line);
        }

        if (gameState == 1)
        {
            if (currentMana < maxMana)
            {
                currentMana = Mathf.Min(maxMana, currentMana + manaRegenPerSec * Time.deltaTime);
            }

            if (hudUI != null && hudUI.isTimerRunning && hudUI.remainingTime <= 0f)
            {
                EndGame("時間到！玩家 1 生存勝利！", Color.green);
            }
            else if (_isPrepping)
            {
                if (updateWarningDirectionDuringPrep && _warningInstance != null)
                {
                    Vector3 liveDir = GetCurrentJoystickWorldDirection();
                    RefreshWarningVisual(liveDir);
                }

                if (_pendingMode == 0)
                {
                    // 防呆：若滾石在落地前就砸中玩家而被銷毀，立即清除預警狀態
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

        SendGameStateToArduino();
    }

    private void HandlePlayerEliminated(string reason)
    {
        EndGame(reason, Color.red);
    }

    private void EndGame(string message, Color color)
    {
        if (gameState == 2) return;

        gameState = 2;
        ClearPrepState();

        if (hudUI != null)
        {
            hudUI.isTimerRunning = false;
            hudUI.SetAlertMessage(message, color);
        }

        Debug.Log($"[Game] 遊戲結束: {message}");
    }

    private void ClearPrepState()
    {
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

        if (hudUI != null && gameState == 1)
        {
            hudUI.ClearAlertMessage();
        }
    }

    private void ParseArduinoLine(string line)
    {
        // === 新版純 ASCII 封包：<KEY,1> 與 <JOY,0.12,-0.80,1> ===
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

        // === 相容舊版中文除錯輸出 ===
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
                ? ZoneFromGrid(gridMapper.WorldToGrid(player.transform.position))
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

    private void StartPrep(int mode, int zoneIndex)
    {
        if (gameState != 1 || _isPrepping) return;
        if (mode == 1 && currentMana < windManaCost) return;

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

        // === 滾石模式：按下按鍵當下直接於空中生成並落下 ===
        if (mode == 0 && boulderPrefab != null)
        {
            Vector3 airSpawnPos = gridMapper != null
                ? gridMapper.ZoneIndexToWorldCenter(zoneIndex, boulderGroundY + boulderDropHeight)
                : new Vector3(0f, boulderGroundY + boulderDropHeight, 0f);

            GameObject rock = Instantiate(boulderPrefab, airSpawnPos, Quaternion.LookRotation(_lockedFireDir, Vector3.up));
            _activeBoulder = rock.transform;

            if (rock.TryGetComponent<BoulderController>(out var bc))
            {
                _droppingBoulder = bc;
                bc.OnLanded += HandleDroppingBoulderLanded;
                bc.BeginDrop(boulderGroundY, boulderDropGravity, _lockedFireDir, boulderSpeed);
            }
            else
            {
                ClearPrepState();
            }
        }

        if (hudUI != null)
        {
            hudUI.SetAlertMessage(mode == 0 ? "警告！滾石落下中！" : "警告！風場蓄力中！", Color.yellow);
        }
    }

    private void HandleDroppingBoulderLanded(BoulderController boulder)
    {
        if (boulder != _droppingBoulder) return;

        Vector3 dir = updateWarningDirectionDuringPrep
            ? GetCurrentJoystickWorldDirection()
            : _lockedFireDir;

        // 先接出預警條所有權，避免 ClearPrepState() 把它刪掉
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
        if (windZonePrefab == null || currentMana < windManaCost) return;

        Vector3 dir = updateWarningDirectionDuringPrep
            ? GetCurrentJoystickWorldDirection()
            : _lockedFireDir;

        currentMana -= windManaCost;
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
        if (_serialPort == null || !_serialPort.IsOpen || gridMapper == null) return;

        _sendTimer += Time.deltaTime;
        if (_sendTimer < 1f / sendRateHz) return;
        _sendTimer = 0f;

        Vector2Int pGrid = new Vector2Int(-1, -1);
        if (player != null && !player.IsEliminated && IsInsideArena(player.transform.position))
        {
            pGrid = gridMapper.WorldToGrid(player.transform.position);
        }

        Vector2Int bGrid = new Vector2Int(-1, -1);
        if (_activeBoulder != null && IsInsideArena(_activeBoulder.position))
        {
            bGrid = gridMapper.WorldToGrid(_activeBoulder.position);
        }

        string msg = $"<OUT,{pGrid.x},{pGrid.y},{bGrid.x},{bGrid.y},{Mathf.RoundToInt(currentMana)},{gameState}>\n";
        try
        {
            _serialPort.Write(msg);
        }
        catch (Exception) { }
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

        _isRunning = false;
        if (_readThread != null && _readThread.IsAlive) _readThread.Join(200);
        if (_serialPort != null && _serialPort.IsOpen) _serialPort.Close();
    }
}