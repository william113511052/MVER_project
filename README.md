# 石來運轉小遊戲 (MEVR Project)

> 一款結合 **Meta Quest 3S 沉浸式 VR** 與 **Arduino UNO 實體機電控制台** 的不對稱雙人即時對戰小遊戲。

![Physical Console & UDP Bridge](videos%20pics/53240a2a-70ab-4c22-be75-ab81ce9b0cda.jpg)

---

## 🎬 展示影片與報告資料 (Demo & Slides)

- **報告簡報（Presentation Slides）**：[MEVR_Presentation.pptx](MEVR_Presentation.pptx)
- **展示影片（玩家二獲勝 / 成功擊敗玩家一）**：[videos pics/success.mp4](videos%20pics/success.mp4)
- **展示影片（玩家一存活獲勝 / 玩家二挑戰失敗）**：[videos pics/fail.mp4](videos%20pics/fail.mp4)
- **實體硬體與轉發連線實拍**：[videos pics/53240a2a-70ab-4c22-be75-ab81ce9b0cda.jpg](videos%20pics/53240a2a-70ab-4c22-be75-ab81ce9b0cda.jpg)

---

## 📌 專案動機與特色 (Motivation & Highlights)

傳統 VR 遊戲多半是單人沉浸體驗，身邊的夥伴難以即時參與互動。本專題透過自製 **無螢幕化實體機電控制台**，打造「**VR 沉浸式閃避（玩家 1）** vs. **實體上帝視角干擾（玩家 2）**」的雙人對戰體驗：

1. **打破 VR 單人隔閡**：未配戴頭盔的玩家 2 可即時操作實體按鍵與搖桿投放巨石、施放強風干擾對手，讓每一場對戰充滿心理博弈與即時互動。
2. **無螢幕化實體戰術儀表板**：玩家 2 不必盯著電腦螢幕，直接透過 **8×8 WS2812B RGB LED 戰術盤** 掌握玩家位置、滾石與動態預警軌跡，並以 **SG90 伺服馬達指針** 監控魔力消耗與回復。
3. **無線獨立 VR 雙向連動**：Unity 遊戲直接建置為 Android APK 運行於 Meta Quest 3S，透過 PC 端 Python UDP 橋接程式與 Arduino UNO 進行低延遲雙向即時通訊。

---

## 👥 成員分工職責 (Tasks & Responsibilities)

| 學號 | 姓名 | GitHub 分支 | 主要負責項目 |
| :--- | :--- | :--- | :--- |
| **113511052** | **黃威霖** | `William` | 硬體電路整合與實體控制台組裝、Arduino UNO 韌體開發（`KCv3.ino`：4×4 矩陣鍵盤掃描、HW-504 搖桿讀取與中心校正、8×8 WS2812B LED 戰術盤渲染、SG90 硬體 PWM 魔力指針控制）、PC ↔ Arduino 雙向通訊整合、實機展示影片錄製與除錯。 |
| **113511101** | **耿同德** | `113511101` | Unity 3D 無圍牆高空競技場建置、VR 玩家移動／衝刺／滑步與墜落出局邏輯、3D 世界座標 ↔ 8×8 網格座標轉換演算法、滾石落地滾動與動態縮短預警條、風場推力與粒子系統、VR HUD 介面、背景音樂與音效、以及 Meta Quest 3S Android Build 與數值平衡調校。 |

---

## 🌿 GitHub 分支說明 (Branches)

| 分支名稱 | 用途說明 |
| :--- | :--- |
| **`main`** | 最終整合主分支，透過 Pull Request 合併兩位組員完成並驗證後的 Unity VR 專案、Arduino 最終韌體（`KCv3.ino`）、Wi-Fi UDP 轉發程式與展示影音。 |
| **`113511101`** | 耿同德的個人開發分支，負責 Unity 場景建置、VR 控制與物理碰撞、LED／SG90 軟體端封包編碼、UI／音效／材質整合與遊戲數值調校。 |
| **`William`** | 黃威霖的個人開發分支，負責硬體模組獨立測試程式（`keypad.ino`、`LED_test.ino`）、Arduino 整合韌體迭代（`KCv2.ino` → `KCv3.ino`）、UDP 轉發橋接與展示影片上傳。 |

---

## 🏗️ 系統架構 (System Architecture)

```mermaid
flowchart LR
    subgraph P1["玩家 1：Meta Quest 3S (Unity Android APK)"]
        VR["XR Origin / OpenXR<br/>移動・衝刺・滑步・碰撞"]
        HUD["VR World-Space HUD<br/>計時器・血條・體力・風場警示"]
        Bridge["LegacyArduinoBridge.cs<br/>3D↔8x8 座標映射・魔力・狀態機"]
    end

    subgraph PC["PC 主機（轉發橋接）"]
        PY["arduino_udp_bridge.py<br/>UDP 9000/9001 ⇄ Serial COM3"]
    end

    subgraph P2["玩家 2：Arduino UNO 實體控制台 (KCv3.ino)"]
        IN["輸入：4x4 鍵盤 (D2-D9)<br/>HW-504 搖桿 (A0, A1, A2)"]
        OUT["輸出：8x8 WS2812B LED (D11)<br/>SG90 魔力指針 (D10, PWMServo)"]
    end

    Bridge <-->|"Wi-Fi UDP (9000 / 9001)"| PY
    PY <-->|"USB Serial (115200 bps)"| IN
    PY <-->|"USB Serial (115200 bps)"| OUT
```

---

## 🎮 遊戲玩法與操作說明 (Gameplay & Controls)

### 勝負規則
- 競技場為 **`16m × 16m` 無圍牆懸空石板平台**（對應 `8×8` 格線與 `4×4` 投放區塊）。
- **玩家 1（VR）獲勝條件**：在 **90 秒** 倒數內躲避滾石與強風並存活下來。
- **玩家 2（實體台）獲勝條件**：使玩家 1 **生命值歸零**（初始 100 HP，被滾石擊中扣 20 HP 並擊退），或利用滾石擊退／風場推力**將玩家 1 推落場外（`Y ≤ -5m`）**。

### 玩家 1 操作（Meta Quest 3S 控制器）
| 操作按鍵 | 功能 | 數值設定 |
| :--- | :--- | :--- |
| **右手 `A` 鍵（Primary Button）** | 待機／結束畫面：開始或重新遊戲（觸發 3-2-1 倒數）<br/>對戰進行中：朝視角前方 **瞬間滑步（Dash）** | 滑步距離 `5m`、耗體力 `25`、冷卻 `0.8s` |
| **左手搖桿** | 場地內平面移動（倒數結束 `GO!` 後解鎖） | 一般速度 `3.0 m/s` |
| **左手食指板機（Left Trigger）** | 按住 **加速衝刺（Sprint）** | 衝刺速度 `4.5 m/s`、耗體力 `20/s` |
| **右手搖桿** | **平滑旋轉視角（Smooth Turn）** | 體力停止消耗 `0.4s` 後以 `10/s` 回復 |

### 玩家 2 操作（Arduino 實體控制台）
| 硬體模組 | 功能 | 數值與視覺回饋 |
| :--- | :--- | :--- |
| **4×4 矩陣鍵盤** | 選擇對應的 `2×2` 區塊，於空中生成巨石落下並沿搖桿方向滾出 | 消耗魔力 `30`（滿魔力 `100`，回復 `15/s`） |
| **HW-504 類比搖桿** | 控制滾石滾動方向與風場吹拂方向；**按下搖桿中鍵** 施放全場強風 | 風場消耗魔力 `40`，蓄力 `0.8s` 後吹襲全場 |
| **8×8 WS2812B LED 矩陣** | **對戰中**：🟢 綠＝玩家 1、🔴 紅＝滾石、🟠 橘＝滾石剩餘預警路徑<br/>**倒數中**：同步顯示 `3` → `2` → `1`<br/>**結算時**：玩家 2 勝顯示 🟢 笑臉、落敗顯示 🔴 哭臉 | 亮度限流 `25/255`，20 Hz 即時刷新 |
| **SG90 伺服馬達指針** | 實體魔力量表（`5°–175°` 映射 `0–100` 魔力值） | 使用 `PWMServo` 硬體 Timer1 避免與 LED 刷新衝突抖動 |

---

## 🔧 系統核心技術細節 (Technical Details)

### 1. 3D 空間 ↔ 8×8 網格座標映射 (`GridCoordinateMapper.cs`)
- 將 `16m × 16m` 世界座標 `(x, z)` 線性正規化至 `0–7` 的 `8×8` 網格，並反轉 Z 軸方向，確保玩家 2 俯視實體 LED 盤面時，上方即對應 VR 世界的前方（`+Z`）。
- 4×4 鍵盤的 16 個按鍵（`1 2 3 A / 4 5 6 B / 7 8 9 C / * 0 # D`）一對一對應至 16 個 `2×2` 投放區塊中心。

### 2. 雙向通訊協定（PC Serial / Wi-Fi UDP）
- **序列埠參數**：`115200 bps`，非阻塞逐字元狀態機封包解析，背景執行緒接收以避免 VR 畫面掉幀。
- **Arduino → Unity（輸入指令）**：
  - `<KEY,k>`：4×4 鍵盤按下事件（`k` 為按鍵字元）。
  - `<JOY,x,y,btn>`：以 20 Hz 回傳經開機自動校正中心點後的正規化搖桿向量（`-1.00 ~ 1.00`）與去彈跳中鍵狀態（`0/1`）。
- **Unity → Arduino（狀態與戰術盤幀資料，20 Hz）**：
  - `<F,32HexChars,MANA,STATE>`：
    - `32HexChars`：64 顆 LED 以每顆 2-bit 編碼（`0`=滅、`1`=橘、`2`=紅、`3`=綠）壓縮為 32 個十六進位字元，大幅縮短傳輸時間並支援多顆滾石同時顯示與動態縮短預警路徑。
    - `MANA`：目前魔力值（`0–100`），驅動 SG90 指針。
    - `STATE`：賽局狀態（`0`=待機／倒數、`1`=進行中、`2`=結束）。
- **無線轉發機制 (`arduino_udp_bridge.py`)**：
  - Quest 3S 透過 UDP `9000 / 9001` 埠與電腦端 Python 腳本連線，支援自動學習雙邊 IP 並雙向即時轉發至 `COM3`，同時保留 PC 編輯器直接連線 `COM3` 的模式。

---

## 🔩 硬體元件清單與接線表 (Component List & Wiring)

### 元件清單 (BOM)
- **VR 頭戴裝置**：Meta Quest 3S（含左右 Touch Plus 控制器）
- **微控制器**：Arduino UNO R3
- **輸入模組**：4×4 薄膜矩陣鍵盤 × 1、HW-504 雙軸類比搖桿（含中鍵）× 1
- **輸出模組**：8×8 WS2812B RGB LED 矩陣（64-bit）× 1、SG90 9g 微型伺服馬達 × 1
- **供電與連接**：外部 5V 電源（與 Arduino UNO 共地 GND）、杜邦線、USB 傳輸線

### Arduino UNO 腳位接線表（對應 `arduino/KCv3.ino`）

| 元件模組 | 模組腳位 | Arduino UNO 腳位 | 備註 |
| :--- | :--- | :--- | :--- |
| **4×4 鍵盤** | Row 1 ~ Row 4 | `D9`, `D8`, `D7`, `D6` | `Adafruit_Keypad` |
| **4×4 鍵盤** | Col 1 ~ Col 4 | `D5`, `D4`, `D3`, `D2` | `Adafruit_Keypad` |
| **HW-504 搖桿** | `VRx` / `VRy` / `SW` | `A0` / `A1` / `A2` | `SW` 啟用 `INPUT_PULLUP`；`+5V`、`GND` 接 UNO |
| **SG90 伺服馬達** | 訊號線（橘／黃） | `D10` | `PWMServo` 硬體 PWM（僅限 `D9`/`D10`）；電源外接 5V 並共地 |
| **8×8 WS2812B LED** | `DIN`（資料線） | `D11` | `Adafruit_NeoPixel`；電源外接 5V 並與 UNO 共地 |

### 電路接線架構圖 (Wiring Schematic Diagram)

```mermaid
flowchart LR
    PSU["外部 5V 直流電源 (External 5V PSU)"]
    UNO["Arduino UNO R3 (USB 5V 供電 & 115200 bps Serial)"]

    KP["4x4 矩陣鍵盤 (Keypad)"]
    JOY["HW-504 雙軸搖桿 + 中鍵"]
    SERVO["SG90 魔力指針伺服馬達"]
    LED["8x8 WS2812B RGB LED 矩陣"]

    KP -->|"Row: D9, D8, D7, D6 / Col: D5, D4, D3, D2"| UNO
    JOY -->|"VRx: A0 / VRy: A1 / SW: A2 (+5V, GND)"| UNO
    UNO -->|"D10 (Timer1 PWM 訊號)"| SERVO
    UNO -->|"D11 (DIN 資料線)"| LED

    PSU -->|"+5V 獨立供電"| SERVO
    PSU -->|"+5V 獨立供電"| LED
    PSU -.->|"GND 共地 (Common Ground)"| UNO
    PSU -.->|"GND"| SERVO
    PSU -.->|"GND"| LED
```

---

## 📊 系統測試與參數調校數據 (Experimental & Tuning Data)

### 1. 硬體訊號與電源穩定度實測對照

| 測試項目 | 初版配置與觀測問題 | 改良方案（最終版 `KCv3.ino`） | 實測改善結果 |
| :--- | :--- | :--- | :--- |
| **SG90 魔力指針穩定度** | 使用 `<Servo.h>` 並映射到 `0°–180°`，在 115200 bps 接收與刷 LED 時頻繁抽搐、亂跳與端點堵轉 | 改用硬體 Timer1 的 `PWMServo`（`D10`）、收窄行程至 `5°–175°`、`2°` 死區濾波、嚴格封包長度與字元校驗 | 指針隨魔力消耗與回復即時平滑擺動，待機時零抽搐 |
| **8×8 WS2812B 供電與功耗** | 全亮白光理論峰值約 `3.84 A`（`64 × 60 mA`），直接接 UNO 5V 易造成電壓驟降重啟 | 採外部獨立 5V 供電並共地，韌體將亮度限流於 `LED_BRIGHTNESS = 25 / 255`（約 `10%`） | 室內清晰不刺眼、單色峰值電流降至 `< 0.2 A`，長時間運行穩定無閃爍 |
| **HW-504 搖桿中心漂移與誤觸** | 硬體電位器中心值偏離 `512`、按鍵機械彈跳導致單次按下重複觸發風場 | 開機自動取樣 `16` 次計算真實中心點 (`iniX`, `iniY`)、Unity 端 `0.12` 死區、按鈕 `30 ms` 去彈跳與邊緣觸發 | 靜止無漂移，X 軸反轉校正後與 VR 方向完全一致，無連點誤觸 |

### 2. 通訊協定頻寬與傳輸效率比較

| 比較項目 | 初期提案封包 (`<OUT,PX,PY,BX,BY,MANA,STATE>`) | 最終幀緩衝封包 (`<F,32HexChars,MANA,STATE>`) |
| :--- | :--- | :--- |
| **單封包大小** | ~28 bytes（僅能表示 1 顆滾石） | **~45 bytes**（完整 64 格 × 4 色 + 魔力 + 狀態） |
| **更新頻率與頻寬佔用** | 15–20 Hz（~560 B/s） | **20 Hz（~900 B/s）**，僅佔 `115200 bps`（約 `11,520 B/s`）之 **7.8%** |
| **同時顯示能力** | 僅單一滾石點位，無法顯示動態預警路徑 | 支援**任意多顆滾石**、**動態縮短預警線**、`3-2-1` 倒數與笑臉／哭臉 |
| **防阻塞與省流機制** | 固定週期重複傳送 | 內容未變動時略過重複寫入，僅每 `0.5 s` 發送一次心跳包；背景執行緒非阻塞讀寫 |

### 3. 遊戲平衡參數實測調校紀錄（Unity `SampleScene.unity`）

經過多輪實機雙人配戴 Meta Quest 3S 測試後，調整以下核心參數以平衡雙方勝率與體感節奏：

| 參數項目 | 初版設定 | 最終調校值 | 實測調校原因 |
| :--- | :---: | :---: | :--- |
| **玩家 1 一般／衝刺移速** | `4.5 / 9.0 m/s` | **`3.0 / 4.5 m/s`** | 初版移速過快導致玩家 2 幾乎無法命中；降速後閃躲更有策略感且大幅降低 VR 暈眩 |
| **滑步 (Dash) 距離／耗體力** | `3.5 m` / `35` | **`5.0 m` / `25`** | 強化緊急閃避與脫離懸崖邊緣的操作爽快度（冷卻 `0.8 s`） |
| **體力回復速率** | `20 /s` | **`10 /s`** | 避免玩家 1 無限連按衝刺與滑步，提升資源管理張力 |
| **滾石單次傷害** | `25 HP` | **`20 HP`** | 讓玩家 1 可承受 5 次撞擊，延長對戰回合並凸顯地形擊落機制 |
| **滾石／風場魔力消耗** | `15` / `70` | **`30` / `40`** | 抑制滾石海洗版、鼓勵玩家 2 更頻繁使用「風場＋滾石」連段把對手推下懸崖 |
| **魔力回復速率 / 風場推力** | `20 /s` / `7.0` | **`15 /s` / `2.0`** | 避免風場過強直接一鍵秒殺，改為需要配合走位與滾石封路 |
| **砸地聲與 Dash 音效時序** | 落地／觸發當下 | **提前 `0.1 s`** | 補償音檔前導靜音與聽覺延遲，讓打擊聲與視覺撞擊完全同步 |

---

## 📂 專案檔案結構 (Repository Structure)

```text
MVER_project/
├── README.md                              # 本專題說明文件
├── MEVR_Presentation.pptx                 # 期末成果發表簡報（約 7 分鐘）
├── .gitignore                             # 排除 Unity 快取與暫存檔
├── videos pics/                           # 實機展示影片與硬體照片
│   ├── success.mp4                        # 玩家二獲勝（擊敗玩家一）展示影片
│   ├── fail.mp4                           # 玩家一存活獲勝展示影片
│   └── 53240a2a-70ab-4c22-be75-ab81ce9b0cda.jpg
├── arduino/                               # Arduino 韌體與 PC UDP 轉發程式
│   ├── KCv3.ino                           # 最終整合版 Arduino UNO 韌體
│   ├── arduino_udp_bridge.py              # PC 端 Serial (COM3) ⇄ Wi-Fi UDP 轉發程式
│   ├── Start_Bridge.bat                   # Windows 跨電腦一鍵啟動轉發腳本
│   └── test/                              # 開發期模組測試與前版韌體
│       ├── KCv2.ino                       # 前版整合測試韌體
│       ├── keypad/keypad.ino              # 4x4 鍵盤獨立測試程式
│       └── LED_test/LED_test.ino          # 8x8 LED 獨立測試程式
└── Unity/                                 # Unity 6 (URP + OpenXR + XRI 3.3.2) 專案
    ├── Assets/
    │   ├── Scenes/SampleScene.unity       # 主遊戲場景
    │   ├── Prefabs/                       # 滾石、風場、預警條 Prefab
    │   ├── Audio/                         # 大廳/戰鬥 BGM、倒數、滾石、風聲、滑步與勝負音效
    │   ├── Textures/ & Materials/         # 360° 天空盒、石板地板與巨石材質
    │   └── _Scripts/
    │       ├── Serial/
    │       │   └── LegacyArduinoBridge.cs # 賽局狀態機、魔力、LED 幀編碼、Serial/UDP 雙模通訊
    │       ├── Gameplay/
    │       │   ├── BoulderController.cs   # 滾石三段式狀態（空中落下→滾動→墜落）與音效控制
    │       │   ├── WarningIndicatorVisual.cs # 落地光圈與動態縮短滾動預警條
    │       │   └── WindZoneController.cs  # 全場方向風場推力與風聲淡出
    │       ├── VR/
    │       │   ├── PlayerStatusAndCollision.cs # 玩家血量、體力、重力、擊退、墜落出局判定
    │       │   ├── VRSprintAndDash.cs     # 左板機衝刺、右手 A 滑步與倒數移動鎖定
    │       │   ├── VRHeadPoseFix.cs       # OpenXR 原生頭盔姿態讀取輔助
    │       │   ├── VRStatusUIController.cs # 待機/倒數/戰鬥/結算 HUD 排版與文字管理
    │       │   └── VRCornerHudFollower.cs # World-Space HUD 平滑視野跟隨
    │       ├── Grid/
    │       │   ├── GridCoordinateMapper.cs # 3D 世界座標 ↔ 8x8 網格與 4x4 區塊轉換
    │       │   └── ArenaGridRenderer.cs   # 地板 8x8 與 4x4 格線 Mesh 繪製
    │       └── Audio/
    │           └── GameAudioManager.cs    # 音樂切換、延遲播放與音效集中管理
    ├── Packages/                          # Unity 套件相依清單
    └── ProjectSettings/                   # OpenXR、Android Build 與輸入設定
```

---

## ▶️ 系統快速啟動流程 (Quick Overview)

1. **Arduino UNO 端**：使用 Arduino IDE 燒錄 `arduino/KCv3.ino`（需安裝 `Adafruit Keypad`、`Adafruit NeoPixel`、`PWMServo`），將 UNO 透過 USB 連接至電腦（預設 `COM3`）。
2. **PC 轉發端**：確保電腦與 Meta Quest 3S 連至同一 Wi-Fi，執行 `arduino/Start_Bridge.bat`（或 `python arduino/arduino_udp_bridge.py`，需 `pyserial`），確認顯示已連上 `COM3` 與 `Quest 3S`。
3. **Meta Quest 3S 端**：於頭盔「應用程式庫 → 未知來源（Unknown Sources）」開啟建置好的遊戲 App，按下右手 **`A`** 鍵開始 3-2-1 倒數即可開始雙人對戰！
