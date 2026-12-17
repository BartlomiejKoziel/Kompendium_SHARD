#include <Adafruit_NeoPixel.h>
#include <Arduino.h>
#include <ShardModule.h>
#include <math.h>

const int ENC1_A = 4; // definicja pinów enkoderów
const int ENC1_B = 5;
const int ENC2_A = 15;
const int ENC2_B = 16;
const int POT_SLIDE_PIN = 8;  // pin potencjometru suwakowego
const int LED_STRIP_PIN = 19; // pin paska led
const int NUM_LEDS = 17;      // liczba diod w pasku

const uint8_t GATEWAY_MAC[6] = {0x44, 0x1B, 0xF6, 0xCE, 0xFB, 0x84};
Adafruit_NeoPixel strip(NUM_LEDS, LED_STRIP_PIN, NEO_GRB + NEO_KHZ800);

volatile int32_t enc1_value = 50;
volatile int32_t enc2_value = 50;
volatile int8_t enc1_substeps = 0;
volatile int8_t enc2_substeps = 0;
volatile uint8_t enc1_old_state = 3;
volatile uint8_t enc2_old_state = 3;

void IRAM_ATTR handleEnc1() { // obsługa enkodera 1 z pomocą przerwania
  int A = digitalRead(ENC1_A);
  int B = digitalRead(ENC1_B);
  uint8_t state = A * 2 + B;

  // złożenie 4-bitowej liczby z poprzedniego i aktualnego stanu pinów A i B
  uint8_t transition = (enc1_old_state << 2) | state;
  enc1_old_state = state;
  // tablica przejść
  static const int8_t DIR[] = {0, 1, -1, 0,  -1, 0,  0, 1,
                               1, 0, 0,  -1, 0,  -1, 1, 0};
  // określenie kierunku ruchu enkodera na podstawie tablicy (+1 w prawo; -1 w
  // lewo; 0 brak ruchu)
  int8_t diff = DIR[transition];
  if (diff != 0) {
    enc1_substeps += diff;
    if (enc1_substeps >=
        4) { // 4 podkroki czyli jeden fizyczny klik zmieniają wartość o 1
      int32_t v = enc1_value + 1;
      if (v > 100)
        v = 100;
      enc1_value = v;
      enc1_substeps = 0;
    } else if (enc1_substeps <= -4) {
      int32_t v = enc1_value - 1;
      if (v < 0)
        v = 0;
      enc1_value = v;
      enc1_substeps = 0;
    }
  }
}

void IRAM_ATTR handleEnc2() {
  int A = digitalRead(ENC2_A);
  int B = digitalRead(ENC2_B);
  uint8_t state = A * 2 + B;

  uint8_t transition = (enc2_old_state << 2) | state;
  enc2_old_state = state;

  static const int8_t DIR[] = {0, 1, -1, 0,  -1, 0,  0, 1,
                               1, 0, 0,  -1, 0,  -1, 1, 0};

  int8_t diff = DIR[transition];
  if (diff != 0) {
    enc2_substeps += diff;
    if (enc2_substeps >= 4) {
      int32_t v = enc2_value + 1;
      if (v > 100)
        v = 100;
      enc2_value = v;
      enc2_substeps = 0;
    } else if (enc2_substeps <= -4) {
      int32_t v = enc2_value - 1;
      if (v < 0)
        v = 0;
      enc2_value = v;
      enc2_substeps = 0;
    }
  }
}

enum class PotenMode { // dostepne tryby pracy modułu. Obecnie wdrożony tylko
                       // PUZZLE_RADAR
  PUZZLE_RADAR,
  JOYSTICK_HMI,
  DIRECT_LED
};

class PotenModule : public ShardModule {
private:
  volatile PotenMode _mode = PotenMode::PUZZLE_RADAR;

  float _targetX = 35.0f;
  float _targetY = 70.0f;
  float _targetZ = 50.0f;

  float _playerX = 50.0f;
  float _playerY = 50.0f;
  float _playerZ = 50.0f;

  int _ledBarPercent = 50;
  uint32_t _ledColor = strip.Color(0, 100, 200);

  int _lastSentX = -1;
  int _lastSentY = -1;
  int _lastSentZ = -1;
  unsigned long _lastSendTime = 0;
  unsigned long _solveStartTime = 0;
  int _lastActiveLeds = -1;
  int _zSpikeCount = 0;

  const float MAX_RADAR_DIST = 70.0f;
  const float WIN_THRESHOLD = 4.0f;

  void generateTarget() {
    readSensors();
    for (int attempts = 0; attempts < 50; attempts++) {
      _targetX = random(15, 86); // bezpieczny zakres bez wartości brzegowych
      _targetY = random(15, 86);
      _targetZ = random(15, 86);
      float dx =
          _playerX - _targetX; // różnica współrzędnych względem obecnej pozycji
      float dy = _playerY - _targetY;
      float dz = _playerZ - _targetZ;
      float dist = sqrt(dx * dx + dy * dy + dz * dz); // obliczenie odległości
      if (dist >= 35.0f) { // cel musi być oddalony o co najmniej 35
        break;             // jak znajdziemy dobry cel przerywamy losowanie
      }
    }
    _lastActiveLeds = -1;
    Serial.printf("[POTEN] Nowy losowy cel 3D: X=%.1f, Y=%.1f, Z=%.1f\n",
                  _targetX, _targetY, _targetZ);
  }

  void readSensors() {
    _playerX = enc1_value;
    _playerY = enc2_value;

    float rawZ = analogRead(
        POT_SLIDE_PIN); // obliczanie położenia potencjometru z napięcia
    float currentZ = (rawZ / 4095.0f) * 100.0f;
    if (fabsf(currentZ - _playerZ) > 25.0f) { // filtr gwałtownych skoków
      _zSpikeCount++;
      if (_zSpikeCount >=
          3) { // gdy zmiana utrzyma się przez 3 pomiady, dopiero ją zapisujemy
        _playerZ = 0.90f * _playerZ + 0.10f * currentZ; // filtr
                                                        // dolnoprzepustowy
        _zSpikeCount = 0;
      }
    } else {
      _zSpikeCount = 0;
      _playerZ = 0.90f * _playerZ + 0.10f * currentZ; // wygładzenie
    }
  }

  void streamPosition(unsigned long now) { // wysyłanie pozycji STATUS
    int sendX = (int)(_playerX + 0.5f);
    int sendY = (int)(_playerY + 0.5f);
    int sendZ = (int)(_playerZ + 0.5f);

    if ((sendX != _lastSentX || sendY != _lastSentY || sendZ != _lastSentZ) &&
        (now - _lastSendTime >= 100)) {
      _lastSentX = sendX;
      _lastSentY = sendY;
      _lastSentZ = sendZ;
      _lastSendTime = now;

      String msg =
          "POS:" + String(sendX) + ":" + String(sendY) + ":" + String(sendZ);
      _comms.sendStatus(msg);
    }
  }

  void updateRadarPuzzle() {
    float dx = _playerX - _targetX;
    float dy = _playerY - _targetY;
    float dz = _playerZ - _targetZ;
    float dist = sqrt(dx * dx + dy * dy + dz * dz); // obliczenie odległości
    // im bliżej tym większa wartość remainingDist
    int remainingDist =
        constrain(MAX_RADAR_DIST - dist, 0, (int)MAX_RADAR_DIST);
    int activeLeds = map(remainingDist, 0, (int)MAX_RADAR_DIST, 0, NUM_LEDS);

    if (_lastActiveLeds >= 0) { // skalowanie na liczbę zielonych diod (0-17)
      if (activeLeds > _lastActiveLeds + 1) {
        activeLeds = _lastActiveLeds + 1;
      } else if (activeLeds < _lastActiveLeds - 1) {
        activeLeds = _lastActiveLeds - 1;
      }
    }

    if (activeLeds != _lastActiveLeds) { // tłumienie nagłych skoków
      _lastActiveLeds = activeLeds;
      for (int i = 0; i < NUM_LEDS; i++) {
        if (i < activeLeds) {
          strip.setPixelColor(i, strip.Color(0, 100, 0));
        } else {
          strip.setPixelColor(i, strip.Color(10, 0, 0));
        }
      }
      strip.show(); // aktualizacja paska led
    }

    if (dist <= WIN_THRESHOLD) {
      Serial.println(
          "[POTEN] Cel osiagniety (SOLVED)"); // serial na potrzeby debug
      solve("SOLVED");                        // wysyłka do HERLAD
    }
  }

  void updateDirectLed() {
    int litLeds = map(_ledBarPercent, 0, 100, 0, NUM_LEDS);
    for (int i = 0; i < NUM_LEDS; i++) {
      if (i < litLeds) {
        strip.setPixelColor(i, _ledColor);
      } else {
        strip.setPixelColor(i, strip.Color(0, 0, 0));
      }
    }
    strip.show();
  }

protected:
  void onInit() override {
    randomSeed(analogRead(POT_SLIDE_PIN) +
               micros()); // odczyt z pinu analogowego do liczb pseudolosowych
    // konfiguracja pinów
    pinMode(ENC1_A, INPUT_PULLUP);
    pinMode(ENC1_B, INPUT_PULLUP);
    pinMode(ENC2_A, INPUT_PULLUP);
    pinMode(ENC2_B, INPUT_PULLUP);
    // przerwania sprzętowe
    attachInterrupt(digitalPinToInterrupt(ENC1_A), handleEnc1, CHANGE);
    attachInterrupt(digitalPinToInterrupt(ENC1_B), handleEnc1, CHANGE);
    attachInterrupt(digitalPinToInterrupt(ENC2_A), handleEnc2, CHANGE);
    attachInterrupt(digitalPinToInterrupt(ENC2_B), handleEnc2, CHANGE);
    // obsługa paska led
    strip.begin();
    strip.setBrightness(150);
    strip.clear();
    strip.show();

    _cmdMgr.registerCommand(
        "MODE", [this](const String &args) { // rejestracja komend
          if (args == "RADAR" || args == "PUZZLE") {
            _mode = PotenMode::PUZZLE_RADAR;
            Serial.println("[POTEN] Tryb: ZAGADKA RADAROWA");
          } else if (args == "JOYSTICK" || args == "HMI") {
            _mode = PotenMode::JOYSTICK_HMI;
            Serial.println("[POTEN] Tryb: JOYSTICK");
          } else if (args == "DIRECT") {
            _mode = PotenMode::DIRECT_LED;
            Serial.println("[POTEN] Tryb: DIRECT LED");
          }
        });

    _cmdMgr.registerCommand("TARGET", [this](const String &args) {
      int c1 = args.indexOf(':');
      int c2 = args.indexOf(':', c1 + 1);
      if (c1 != -1 && c2 != -1) {
        _targetX = args.substring(0, c1).toFloat();
        _targetY = args.substring(c1 + 1, c2).toFloat();
        _targetZ = args.substring(c2 + 1).toFloat();
      }
    });

    _cmdMgr.registerCommand("LED_BAR", [this](const String &args) {
      _ledBarPercent = constrain(args.toInt(), 0, 100);
    });

    _cmdMgr.registerCommand("LED_COLOR", [this](const String &args) {
      int c1 = args.indexOf(':');
      int c2 = args.indexOf(':', c1 + 1);
      if (c1 != -1 && c2 != -1) {
        int r = args.substring(0, c1).toInt();
        int g = args.substring(c1 + 1, c2).toInt();
        int b = args.substring(c2 + 1).toInt();
        _ledColor = strip.Color(r, g, b);
      }
    });
  }

  void onReset() override { // reset do stanu początkowego
    enc1_value = 50;
    enc2_value = 50;
    _playerX = 50.0f;
    _playerY = 50.0f;
    _playerZ = 50.0f;
    strip.clear();
    strip.show();
  }

  void onUpdateLobby() override {
    strip.clear();
    strip.show();
  }

  void onEnterPlaying() override {
    _lastSentX = -1;
    _lastSentY = -1;
    _lastSentZ = -1;
    _lastActiveLeds = -1;
    _zSpikeCount = 0;
    if (_mode == PotenMode::PUZZLE_RADAR) {
      generateTarget();
    }
  }

  void onUpdatePlaying() override {
    unsigned long now = millis();

    readSensors();
    streamPosition(now);

    if (_mode == PotenMode::PUZZLE_RADAR) {
      updateRadarPuzzle();
    } else {
      updateDirectLed();
    }
  }

  void onEnterSolved() override { _solveStartTime = millis(); }

  void onUpdateSolved() override { // animacja wygranej (cyjanowe napełnienie i rozbłyski)
    unsigned long elapsed = millis() - _solveStartTime;

    if (elapsed < 800) {
      // Faza 1: napełnianie paska kolorem cyjanowym
      int currentLed = elapsed / (800 / NUM_LEDS);
      strip.clear();
      for (int i = 0; i <= currentLed && i < NUM_LEDS; i++) {
        strip.setPixelColor(i, strip.Color(0, 220, 255));
      }
    } else if (elapsed < 2400) {
      // Faza 2: potrójny rozbłysk cyjanem
      bool on = ((elapsed / 250) % 2 == 0);
      for (int i = 0; i < NUM_LEDS; i++) {
        strip.setPixelColor(i, on ? strip.Color(0, 220, 255) : strip.Color(0, 0, 0));
      }
    } else {
      // Faza 3: stałe podświetlenie sukcesu w kolorze chłodnego błękitu
      for (int i = 0; i < NUM_LEDS; i++) {
        strip.setPixelColor(i, strip.Color(0, 100, 200));
      }
    }
    strip.show();
  }

public:
  PotenModule() : ShardModule("MODULE_02_POTEN", GATEWAY_MAC) {}
};

PotenModule module;

void setup() { module.begin(); }

void loop() { module.loop(); }