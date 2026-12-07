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
const int SW = 10;
const int iniX = 520;
const int iniY = 500;

// 用 millis() 控制搖桿輸出頻率，避免使用 delay() 卡住鍵盤掃描
unsigned long lastJoyTime = 0;
const unsigned long joyInterval = 50; // 每 200ms 印出一次搖桿數值

void setup() {
  Serial.begin(9600);
  customKeypad.begin();
  pinMode(SW, INPUT_PULLUP);
}

void loop() {
  // 1. 持續掃描鍵盤（非阻塞）
  customKeypad.tick();

  while (customKeypad.available()) {
    keypadEvent e = customKeypad.read();
    if (e.bit.EVENT == KEY_JUST_PRESSED) {
      Serial.print(">>> 按下按鍵: ");
      Serial.println((char)e.bit.KEY);
    }
  }

  // 2. 定時讀取並輸出搖桿狀態
  if (millis() - lastJoyTime >= joyInterval) {
    lastJoyTime = millis();

    float xVal = analogRead(VRx);
    float yVal = analogRead(VRy);
    int btnState = digitalRead(SW);

    Serial.print("X: ");
    Serial.print((xVal-iniX)/500);
    Serial.print(" | Y: ");
    Serial.print((yVal-iniY)/500);
    Serial.print(" | 搖桿按鈕: ");
    Serial.println(btnState == LOW ? "按下" : "放開");
  }
}
