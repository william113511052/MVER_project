using System;
using System.Collections.Concurrent;
using System.IO.Ports;
using System.Threading;
using UnityEngine;

public class ArduinoSerialManager : MonoBehaviour
{
    [Header("序列埠設定")]
    public string portName = "COM3"; // 請依裝置管理員實際 COM 埠修改
    public int baudRate = 115200;
    public float sendRateHz = 20f;

    public event Action<string> OnPacketReceived;

    private SerialPort _serialPort;
    private Thread _readThread;
    private volatile bool _isRunning;
    private readonly ConcurrentQueue<string> _incomingQueue = new ConcurrentQueue<string>();
    private float _sendTimer;

    private void Start()
    {
        OpenPort();
    }

    public void OpenPort()
    {
        try
        {
            _serialPort = new SerialPort(portName, baudRate)
            {
                ReadTimeout = 100,
                WriteTimeout = 100,
                NewLine = "\n"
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
                if (line.StartsWith("<") && line.EndsWith(">"))
                {
                    _incomingQueue.Enqueue(line);
                }
            }
            catch (TimeoutException) { }
            catch (Exception) { }
        }
    }

    private void Update()
    {
        // 在 Unity 主執行緒派發收到的封包，避免跨執行緒操作場景物件報錯
        while (_incomingQueue.TryDequeue(out string packet))
        {
            OnPacketReceived?.Invoke(packet);
        }
    }

    /// <summary>
    /// 供遊戲管理器定時呼叫（15~20 Hz），回傳玩家/滾石網格座標、魔力與狀態
    /// </summary>
    public void SendGameState(int px, int py, int bx, int by, int mana, int state)
    {
        if (_serialPort == null || !_serialPort.IsOpen) return;

        _sendTimer += Time.deltaTime;
        if (_sendTimer < 1f / sendRateHz) return;
        _sendTimer = 0f;

        string msg = $"<OUT,{px},{py},{bx},{by},{mana},{state}>\n";
        try
        {
            _serialPort.Write(msg);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Serial] 寫入失敗: {e.Message}");
        }
    }

    private void OnDestroy()
    {
        _isRunning = false;
        if (_readThread != null && _readThread.IsAlive) _readThread.Join(200);
        if (_serialPort != null && _serialPort.IsOpen) _serialPort.Close();
    }
}