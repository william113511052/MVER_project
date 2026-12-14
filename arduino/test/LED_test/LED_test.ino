#include <Adafruit_NeoPixel.h>

#define LED_PIN    11   // 接在 D11，避開鍵盤 (D2~D9) 與搖桿 (D10)
#define LED_COUNT  64   // 8x8 = 64 顆燈珠

// WS2812B 預設色彩順序為 NEO_GRB、800 KHz
Adafruit_NeoPixel strip(LED_COUNT, LED_PIN, NEO_GRB + NEO_KHZ800);

void setup() {
  strip.begin();
  strip.setBrightness(25); // 測試時壓低亮度 (0~255)，省電且不刺眼
  strip.show();            // 開機先全部熄滅
}

void fillAll(uint8_t r, uint8_t g, uint8_t b, int waitMs) {
  for (int i = 0; i < LED_COUNT; i++) {
    strip.setPixelColor(i, strip.Color(r, g, b));
  }
  strip.show();
  delay(waitMs);
}

void loop() {
  // 1. 逐顆點亮：檢查每一顆訊號是否暢通，並記下排列方向（逐行或蛇形）
  strip.clear();
  for (int i = 0; i < LED_COUNT; i++) {
    strip.setPixelColor(i, strip.Color(0, 150, 255)); // 淺藍色逐顆推進
    strip.show();
    delay(40);
  }
  delay(500);

  // 2. 全板純色切換：檢查 R / G / B 子像素有沒有壞點
  fillAll(255, 0, 0, 1000);     // 全紅
  fillAll(0, 255, 0, 1000);     // 全綠
  fillAll(0, 0, 255, 1000);     // 全藍
  fillAll(255, 255, 255, 1000); // 全白

  // 3. 全滅 0.5 秒後重複
  strip.clear();
  strip.show();
  delay(500);
}
