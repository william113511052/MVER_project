#include "Adafruit_Keypad.h"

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
const int SW = 10; // 後續若要接 PWMServo (D9/D10)，建議將 SW 移至 A2
const bool INVERT_X = true;   // 反轉左右方向
const bool INVERT_Y = false;  // 若未來裝機箱上下相反可改為 true
float iniX = 512.0f;
float iniY = 512.0f;

// 非阻塞計時（20 Hz = 每 50ms 輸出一次）
unsigned long lastJoyTime = 0;
const unsigned long joyInterval = 50;

// 搖桿中鍵軟體去彈跳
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

void setup() {
  Serial.begin(115200);
  customKeypad.begin();
  pinMode(SW, INPUT_PULLUP);
  calibrateJoystickCenter();
}

void loop() {
  // 1. 持續掃描鍵盤（非阻塞）
  customKeypad.tick();
  while (customKeypad.available()) {
    keypadEvent e = customKeypad.read();
    if (e.bit.EVENT == KEY_JUST_PRESSED) {
      Serial.print("<KEY,");
      Serial.print((char)e.bit.KEY);
      Serial.println(">");
    }
  }

  // 2. 搖桿中鍵去彈跳
  int rawBtn = digitalRead(SW);
  if (rawBtn != lastRawBtn) {
    lastDebounceTime = millis();
    lastRawBtn = rawBtn;
  }
  if (millis() - lastDebounceTime >= debounceDelay) {
    stableBtn = rawBtn;
  }

  // 3. 定時輸出純 ASCII 搖桿封包：<JOY,X,Y,BTN>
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
