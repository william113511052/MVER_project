using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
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
    public float sendRateHz = 15f;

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
    public float boulderManaCost = 15f;      // 投放滾石消耗魔力
    public float windManaCost = 70f;         // 施放風場消耗魔力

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
    public float manaRegenPerSec = 20f;      // 每秒回復魔力
    public int gameState = 1;

    private const string HexChars = "0123456789ABCDEF";
    private const float HeartbeatInterval = 0.5f;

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
    private readonly List<BoulderController> _activeBoulders = new List<BoulderController>();
    private Camera _playerCamera;

    private readonly byte[] _gridCells = new byte[64];
    private readonly char[] _hexBuffer = new char[32];
    private string _lastSentPacket = string.Empty;
    private float _sendTimer;
    private float _heartbeatTimer;

    private void Start()
    {
        if (player != null)
        {
            player.OnPlayerEliminated += HandlePlayerEliminated;
            _playerCamera = player.GetComponentInChildren<Camera>();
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

        // 相容舊版中文除錯輸出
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
        if (gameState != 1 || _isPrepping) return;

        float manaCost = mode == 0 ? boulderManaCost : windManaCost;
        if (currentMana < manaCost)
        {
            Debug.Log($"[Mana] 魔力不足！目前 {currentMana:F1}，需要 {manaCost:F0}");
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
        if (_serialPort == null || !_serialPort.IsOpen || gridMapper == null) return;

        float interval = 1f / Mathf.Max(1f, sendRateHz);
        _sendTimer += Time.deltaTime;
        _heartbeatTimer += Time.deltaTime;
        if (_sendTimer < interval) return;
        _sendTimer = 0f;

        string frameHex = BuildLedFrameHex();
        int manaInt = Mathf.Clamp(Mathf.RoundToInt(currentMana), 0, 100);
        string msg = $"<F,{frameHex},{manaInt},{gameState}>\n";

        // 畫面與魔力皆無變動時，改為每 0.5 秒送一次心跳，大幅降低序列埠干擾
        if (msg == _lastSentPacket && _heartbeatTimer < HeartbeatInterval) return;

        _lastSentPacket = msg;
        _heartbeatTimer = 0f;

        try
        {
            _serialPort.Write(msg);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Serial] 寫入失敗: {e.Message}");
        }
    }

    private string BuildLedFrameHex()
    {
        Array.Clear(_gridCells, 0, 64);

        // 清理已銷毀的滾石
        for (int i = _activeBoulders.Count - 1; i >= 0; i--)
        {
            if (_activeBoulders[i] == null)
            {
                _activeBoulders.RemoveAt(i);
            }
        }

        // 圖層 1（橘色 = 1）：所有場上滾石前方的預警軌跡（含空中瞄準與滾動中剩餘路徑）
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

        // 圖層 2（紅色 = 2）：所有場上滾石目前所在格子
        for (int i = 0; i < _activeBoulders.Count; i++)
        {
            BoulderController bc = _activeBoulders[i];
            if (bc.CurrentState == BoulderController.BoulderState.FallingOffEdge) continue;

            Vector3 bp = bc.transform.position;
            if (!IsInsideArena(bp)) continue;

            Vector2Int bg = gridMapper.WorldToGrid(bp);
            _gridCells[bg.y * 8 + bg.x] = 2;
        }

        // 圖層 3（綠色 = 3）：玩家位置（最上層，永遠清楚可見）
        if (player != null && !player.IsEliminated)
        {
            Vector3 pp = GetPlayerWorldPosition();
            if (IsInsideArena(pp))
            {
                Vector2Int pg = gridMapper.WorldToGrid(pp);
                _gridCells[pg.y * 8 + pg.x] = 3;
            }
        }

        // 每 2 格（各 2-bit）打包成 1 個 Hex 字元，共 32 字元
        for (int i = 0; i < 32; i++)
        {
            int nibble = ((_gridCells[i * 2] & 0x03) << 2) | (_gridCells[i * 2 + 1] & 0x03);
            _hexBuffer[i] = HexChars[nibble];
        }

        return new string(_hexBuffer);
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
                _gridCells[idx] = 1; // 橘色預警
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

        _isRunning = false;
        if (_readThread != null && _readThread.IsAlive) _readThread.Join(200);
        if (_serialPort != null && _serialPort.IsOpen) _serialPort.Close();
    }
}