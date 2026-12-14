import socket
import threading
import time
import serial

SERIAL_PORT = "COM3"      # 若 Arduino 換 COM 埠就改這裡
BAUD_RATE = 115200
UDP_LISTEN_PORT = 9000    # 電腦監聽 Port（與 Unity pcBridgePort 相同）

quest_addr = None
addr_lock = threading.Lock()
running = True


def get_local_ip():
    try:
        s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        s.connect(("8.8.8.8", 80))
        ip = s.getsockname()[0]
        s.close()
        return ip
    except Exception:
        return "127.0.0.1"


def serial_to_udp(ser, sock):
    global running
    while running:
        try:
            raw = ser.readline()
            if not raw:
                continue
            line = raw.decode("utf-8", errors="ignore").strip()
            if not line:
                continue

            with addr_lock:
                target = quest_addr

            if target is not None:
                sock.sendto((line + "\n").encode("utf-8"), target)
        except Exception as e:
            if running:
                print(f"[Serial->UDP] 讀取錯誤: {e}")
                time.sleep(0.2)


def udp_to_serial(ser, sock):
    global quest_addr, running
    while running:
        try:
            data, addr = sock.recvfrom(2048)
            with addr_lock:
                if quest_addr != addr:
                    quest_addr = addr
                    print(f"[Bridge] ✅ 已連上 Quest 3S: {addr[0]}:{addr[1]}")

            text = data.decode("utf-8", errors="ignore")
            for line in text.splitlines():
                line = line.strip()
                if not line or line == "<HELLO>":
                    continue
                ser.write((line + "\n").encode("utf-8"))
        except socket.timeout:
            continue
        except Exception as e:
            if running:
                print(f"[UDP->Serial] 錯誤: {e}")


def main():
    global running
    local_ip = get_local_ip()
    print("==============================================")
    print(f"[Bridge] 電腦 Wi-Fi IP : {local_ip}")
    print(f"[Bridge] 請將此 IP 填入 Unity 的 Pc Bridge Ip")
    print(f"[Bridge] 監聽 UDP Port : {UDP_LISTEN_PORT}")
    print("==============================================")

    ser = serial.Serial(SERIAL_PORT, BAUD_RATE, timeout=0.1)
    time.sleep(2.0)  # 等 Arduino UNO 重開機完成
    print(f"[Bridge] ✅ 已連線 Arduino: {SERIAL_PORT} ({BAUD_RATE} bps)")

    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    sock.bind(("0.0.0.0", UDP_LISTEN_PORT))
    sock.settimeout(0.5)

    t1 = threading.Thread(target=serial_to_udp, args=(ser, sock), daemon=True)
    t2 = threading.Thread(target=udp_to_serial, args=(ser, sock), daemon=True)
    t1.start()
    t2.start()

    print("[Bridge] 轉發啟動中！戴上 Quest 3S 開啟遊戲即可自動連線（按 Ctrl+C 結束）...")
    try:
        while True:
            time.sleep(1)
    except KeyboardInterrupt:
        print("\n[Bridge] 正在關閉...")
    finally:
        running = False
        sock.close()
        ser.close()


if __name__ == "__main__":
    main()