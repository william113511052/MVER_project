#include "Adafruit_Keypad.h"
#include <Adafruit_NeoPixel.h>

// 使用硬體 Timer1 PWM（需安裝 PWMServo），確保 WS2812B 刷新時魔力指針不抖動
#define USE_PWM_SERVO 1

#if USE_PWM_SERVO
  #include <PWMServo.h>
  PWMServo manaServo;
#else
  #include <Servo.h>
  Servo manaServo;
#endif

// === 4x4 鍵盤設定 ===
const byte ROWS = 4;
const byte COLS = 4;
char keys[ROWS][COLS] = {
  {'1','2','3','A'},
  {'4','5','6','B'},
  {'7','8','9','C'},
  {'*','0','#','D'}
};
byte rowPins[ROWS] = {9, 8, 7, 6};
byte colPins[COLS] = {5, 4, 3, 2};

Adafruit_Keypad customKeypad = Adafruit_Keypad(makeKeymap(keys), rowPins, colPins, ROWS, COLS);

// === 搖桿設定 ===
const int VRx = A0;
const int VRy = A1;
const int SW  = A2;
const bool INVERT_X = true;
const bool INVERT_Y = false;
float iniX = 512.0f;
float iniY = 512.0f;

// === SG90 魔力指針設定 ===
const int SERVO_PIN = 10;
const int SERVO_MIN_ANGLE = 5;
const int SERVO_MAX_ANGLE = 175;
const bool INVERT_SERVO = true;
int lastServoAngle = -1;

// === 8x8 WS2812B LED 矩陣設定 ===
const int LED_PIN = 11;
const int LED_COUNT = 64;
const uint8_t LED_BRIGHTNESS = 25; // 亮度 0~255（20~40 最清晰且省電）

// LED 面板方向校正（若顯示方向與 VR 不符，直接切換以下開關）
const bool LED_SERPENTINE = false; // 奇數排左右顛倒（蛇形走線）時改 true
const bool LED_FLIP_X     = false; // 整個畫面左右相反時改 true
const bool LED_FLIP_Y     = false; // 整個畫面上下相反時改 true
const bool LED_SWAP_XY    = false; // 面板轉了 90 度（行列互換）時改 true

Adafruit_NeoPixel strip(LED_COUNT, LED_PIN, NEO_GRB + NEO_KHZ800);

// 8x8 畫面快取（0=滅, 1=橘色預警, 2=紅色石頭, 3=綠色玩家）
uint8_t ledGrid[64];
bool ledDirty = true;

// === 遊戲狀態 ===
int currentMana = 100;
int gameState = 0;

// === 非阻塞序列埠接收緩衝 ===
char rxBuf[64];
byte rxIndex = 0;
bool receivingPacket = false;

// === 非阻塞計時（20 Hz = 每 50ms 輸出一次搖桿）===
unsigned long lastJoyTime = 0;
const unsigned long joyInterval = 50;

// === 搖桿中鍵去彈跳 ===
int lastRawBtn = HIGH;
int stableBtn = HIGH;
unsigned long lastDebounceTime = 0;
const unsigned long debounceDelay = 30;

void calibrateJoystickCenter() {
  long sumX = 0;
  long sumY = 0;
  const int samples = 16;
  for (int i = 0; i < samples; i++) {
    sumX += analogRead(VRx);
    sumY += analogRead(VRy);
    delay(5);
  }
  iniX = sumX / (float)samples;
  iniY = sumY / (float)samples;
}

void updateManaServo(int mana) {
  mana = constrain(mana, 0, 100);
  int targetAngle = INVERT_SERVO
    ? map(mana, 0, 100, SERVO_MAX_ANGLE, SERVO_MIN_ANGLE)
    : map(mana, 0, 100, SERVO_MIN_ANGLE, SERVO_MAX_ANGLE);

  if (lastServoAngle < 0 ||
      abs(targetAngle - lastServoAngle) >= 2 ||
      mana == 0 || mana == 100) {
    if (targetAngle != lastServoAngle) {
      manaServo.write(targetAngle);
      lastServoAngle = targetAngle;
    }
  }
}

int hexVal(char c) {
  if (c >= '0' && c <= '9') return c - '0';
  if (c >= 'A' && c <= 'F') return c - 'A' + 10;
  if (c >= 'a' && c <= 'f') return c - 'a' + 10;
  return -1;
}

int gridToLedIndex(int gx, int gy) {
  int x = LED_FLIP_X ? (7 - gx) : gx;
  int y = LED_FLIP_Y ? (7 - gy) : gy;
  if (LED_SWAP_XY) {
    int tmp = x;
    x = y;
    y = tmp;
  }
  if (LED_SERPENTINE && (y % 2 == 1)) {
    x = 7 - x;
  }
  return y * 8 + x;
}

uint32_t codeToColor(uint8_t code) {
  switch (code) {
    case 1:  return strip.Color(255, 80, 0);  // 橘色：預警路徑
    case 2:  return strip.Color(255, 0, 0);   // 紅色：滾石位置
    case 3:  return strip.Color(0, 255, 0);   // 綠色：玩家位置
    default: return strip.Color(0, 0, 0);     // 熄滅
  }
}

void flushLedMatrix() {
  if (!ledDirty) return;
  ledDirty = false;

  for (int gy = 0; gy < 8; gy++) {
    for (int gx = 0; gx < 8; gx++) {
      uint8_t code = ledGrid[gy * 8 + gx];
      strip.setPixelColor(gridToLedIndex(gx, gy), codeToColor(code));
    }
  }
  strip.show();
}

void parseUnityPacket(const char* packet) {
  // === 新版 8x8 畫面封包：F,<32個HEX字元>,MANA,STATE ===
  if (packet[0] == 'F' && packet[1] == ',' && strlen(packet) >= 38 && packet[34] == ',') {
    uint8_t tempGrid[64];
    for (int i = 0; i < 32; i++) {
      int v = hexVal(packet[2 + i]);
      if (v < 0) return; // 非法字元直接丟棄
      tempGrid[i * 2]     = (v >> 2) & 0x03;
      tempGrid[i * 2 + 1] = v & 0x03;
    }

    int mana, state, consumed = 0;
    if (sscanf(packet + 35, "%d,%d%n", &mana, &state, &consumed) == 2 &&
        packet[35 + consumed] == '\0' &&
        mana >= 0 && mana <= 100 && state >= 0 && state <= 2) {

      currentMana = mana;
      gameState = state;
      updateManaServo(currentMana);

      for (int i = 0; i < 64; i++) {
        if (ledGrid[i] != tempGrid[i]) {
          ledGrid[i] = tempGrid[i];
          ledDirty = true;
        }
      }
    }
    return;
  }

  // === 相容舊版單點封包：OUT,PX,PY,BX,BY,MANA,STATE（方便手動測試）===
  int px, py, bx, by, mana, state, consumed = 0;
  if (sscanf(packet, "OUT,%d,%d,%d,%d,%d,%d%n",
             &px, &py, &bx, &by, &mana, &state, &consumed) == 6 &&
      packet[consumed] == '\0') {
    if (px < -1 || px > 7 || py < -1 || py > 7) return;
    if (bx < -1 || bx > 7 || by < -1 || by > 7) return;
    if (mana < 0 || mana > 100 || state < 0 || state > 2) return;

    currentMana = mana;
    gameState = state;
    updateManaServo(currentMana);

    uint8_t tempGrid[64];
    memset(tempGrid, 0, sizeof(tempGrid));
    if (bx >= 0 && by >= 0) tempGrid[by * 8 + bx] = 2;
    if (px >= 0 && py >= 0) tempGrid[py * 8 + px] = 3;

    for (int i = 0; i < 64; i++) {
      if (ledGrid[i] != tempGrid[i]) {
        ledGrid[i] = tempGrid[i];
        ledDirty = true;
      }
    }
  }
}

void readSerialFromUnity() {
  while (Serial.available() > 0) {
    char c = (char)Serial.read();

    if (c == '<') {
      receivingPacket = true;
      rxIndex = 0;
    } else if (c == '>' && receivingPacket) {
      rxBuf[rxIndex] = '\0';
      receivingPacket = false;
      parseUnityPacket(rxBuf);
    } else if (receivingPacket) {
      if (rxIndex < sizeof(rxBuf) - 1) {
        rxBuf[rxIndex++] = c;
      } else {
        receivingPacket = false;
        rxIndex = 0;
      }
    }
  }
}

void setup() {
  Serial.begin(115200);
  customKeypad.begin();
  pinMode(SW, INPUT_PULLUP);

  manaServo.attach(SERVO_PIN);
  updateManaServo(currentMana);

  memset(ledGrid, 0, sizeof(ledGrid));
  strip.begin();
  strip.setBrightness(LED_BRIGHTNESS);
  strip.clear();
  strip.show();

  calibrateJoystickCenter();
}

void loop() {
  // 1. 先讀完 Unity 傳來的封包，再於畫面真的變動時更新 LED
  readSerialFromUnity();
  flushLedMatrix();

  // 2. 持續掃描鍵盤（非阻塞）
  customKeypad.tick();
  while (customKeypad.available()) {
    keypadEvent e = customKeypad.read();
    if (e.bit.EVENT == KEY_JUST_PRESSED) {
      Serial.print("<KEY,");
      Serial.print((char)e.bit.KEY);
      Serial.println(">");
    }
  }

  // 3. 搖桿中鍵去彈跳
  int rawBtn = digitalRead(SW);
  if (rawBtn != lastRawBtn) {
    lastDebounceTime = millis();
    lastRawBtn = rawBtn;
  }
  if (millis() - lastDebounceTime >= debounceDelay) {
    stableBtn = rawBtn;
  }

  // 4. 定時輸出純 ASCII 搖桿封包：<JOY,X,Y,BTN>
  if (millis() - lastJoyTime >= joyInterval) {
    lastJoyTime = millis();

    float nx = constrain((analogRead(VRx) - iniX) / 512.0f, -1.0f, 1.0f);
    float ny = constrain((analogRead(VRy) - iniY) / 512.0f, -1.0f, 1.0f);
    if (INVERT_X) nx = -nx;
    if (INVERT_Y) ny = -ny;

    int pressed = (stableBtn == LOW) ? 1 : 0;

    Serial.print("<JOY,");
    Serial.print(nx, 2);
    Serial.print(",");
    Serial.print(ny, 2);
    Serial.print(",");
    Serial.print(pressed);
    Serial.println(">");
  }
}
