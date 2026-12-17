#include <Adafruit_NeoPixel.h>
#include <Arduino.h>
#include <ShardModule.h>

const int NUM_SWITCHES = 6;                                 // liczba hebelków
const int SWITCH_PINS[NUM_SWITCHES] = {16, 15, 7, 6, 5, 4}; // piny hebelków
const int LED_STRIP_PIN = 19;                               // pin paska led
const int NUM_LEDS = 15; // liczba ledów w pasku
const int SWITCH_LED_IDX[NUM_SWITCHES] = {
    2, 4, 6, 8, 10, 12}; // numery ledów nad hebelkami (nieużywane)
const uint8_t GATEWAY_MAC[6] = {0x44, 0x1B, 0xF6, 0xCE, 0xFB, 0x84};

Adafruit_NeoPixel strip(NUM_LEDS, LED_STRIP_PIN, NEO_GRB + NEO_KHZ800);

enum class SwitchMode { // tryby pracy modułu
  PUZZLE_XOR,
  CONTROL_PANEL,
  DIRECT_LED
};

class SwitchModule : public ShardModule {
private:
  volatile SwitchMode _mode = SwitchMode::PUZZLE_XOR;
  bool _swState[NUM_SWITCHES] = {false, false, false, false,
                                 false, false}; // zatwierdzony stan switcha
  bool _rawSwState[NUM_SWITCHES] = {
      false, false, false,
      false, false, false}; // stan switcha przed debouncingiem
  unsigned long _lastDebounce[NUM_SWITCHES] = {0, 0, 0, 0, 0, 0};
  const unsigned long DEBOUNCE_DELAY = 80;

  int _ledBarPercent = 50;
  uint32_t _ledBarColor = strip.Color(0, 100, 200);
  unsigned long _solveStartTime = 0;
  uint16_t _puzzleOffset = 0;
  bool _targetSwState[NUM_SWITCHES] = {false};
  unsigned long _lastSwBroadcast = 0;
  uint16_t _lastShownBits = 0xFFFF;
  unsigned long _lastStripShow = 0;

  const uint16_t SWITCH_MASKS[NUM_SWITCHES] = {
      // maski bitów które zmieniają hebelki
      0b000000000001111, 0b000000001111100, 0b000000111110000,
      0b000011111000000, 0b001111100000000, 0b111110000000000};

  const uint16_t ALL_LEDS_ON = 0b111111111111111;

  String switchBits() { // zmiana stanu bitów
    String bits = "";
    for (int i = 0; i < NUM_SWITCHES; i++) {
      bits += _swState[i] ? "1" : "0";
    }
    return bits;
  }

  void generatePuzzle() { // generowanie zagadki
    for (int i = 0; i < NUM_SWITCHES; i++) {
      _swState[i] = (digitalRead(SWITCH_PINS[i]) == LOW);
      _rawSwState[i] = _swState[i];
      _targetSwState[i] = _swState[i]; // domyslnie stan bez zmian
    }

    int flipsNeeded = random(3, 5); // losujemy liczbe hebelkow do przelaczenia (3 lub 4)
    int flippedCount = 0;
    while (flippedCount < flipsNeeded) {
      int idx = random(0, NUM_SWITCHES);
      if (_targetSwState[idx] == _swState[idx]) {
        _targetSwState[idx] = !_swState[idx];
        flippedCount++;
      }
    }

    uint16_t targetMask = 0;
    for (int i = 0; i < NUM_SWITCHES; i++) {
      if (_targetSwState[i]) {
        targetMask = targetMask ^ SWITCH_MASKS[i];
      }
    }

    _puzzleOffset = ALL_LEDS_ON ^ targetMask; // unikalne rozwiazanie dla wybranych grup
    Serial.println("[SWITCH] Wygenerowano nowa zagadke XOR");
  }

  void readSwitches(unsigned long now) { // odczytywanie stanu switchy
    for (int i = 0; i < NUM_SWITCHES; i++) {
      bool raw = (digitalRead(SWITCH_PINS[i]) == LOW);
      if (raw != _rawSwState[i]) {
        _rawSwState[i] = raw;
        _lastDebounce[i] = now;
      }
      if ((now - _lastDebounce[i] >= DEBOUNCE_DELAY) &&
          raw != _swState[i]) { // debouncing
        _swState[i] = raw;

        String msg = "SW:" + switchBits();
        Serial.println("[SWITCH] " + msg);
        _comms.sendEvent(msg);
      }
    }
  }

  void updateXorPuzzle() {
    uint16_t activeBits = _puzzleOffset;

    for (int i = 0; i < NUM_SWITCHES; i++) {
      if (_swState[i]) {
        activeBits =
            activeBits ^
            SWITCH_MASKS[i]; // nakładanie maski XOR odpowiedniego hebelka
      }
    }

    if (activeBits != _lastShownBits) { // zapalanie diod
      _lastShownBits = activeBits;
      for (int i = 0; i < NUM_LEDS; i++) {
        bool bitOn = (activeBits & (1 << i));
        if (bitOn) {
          strip.setPixelColor(i, strip.Color(0, 100, 0));
        } else {
          strip.setPixelColor(i, strip.Color(10, 0, 0));
        }
      }
      strip.show();
    }

    if (activeBits == ALL_LEDS_ON) {               // wykrycie wygranej
      Serial.println("[SWITCH] Moduł rozwiązany"); // serial tylko do debugu
      _comms.sendEvent("SW:" + switchBits());
      solve("SOLVED");
    }
  }

  void updateDirectLed() { // wyświetlanie ledów w trybie DIRECT
    int litLeds = map(_ledBarPercent, 0, 100, 0, NUM_LEDS);
    for (int i = 0; i < NUM_LEDS; i++) {
      if (i < litLeds) {
        strip.setPixelColor(i, _ledBarColor);
      } else {
        strip.setPixelColor(i, strip.Color(0, 0, 0));
      }
    }
    strip.show();
  }

protected:
  void onInit() override {
    for (int i = 0; i < NUM_SWITCHES; i++) {
      pinMode(SWITCH_PINS[i], INPUT_PULLUP);
      _swState[i] = (digitalRead(SWITCH_PINS[i]) == LOW);
      _rawSwState[i] = _swState[i];
    }

    strip.begin(); // obsługa paska led
    strip.setBrightness(150);
    strip.clear();
    strip.show();
    _comms.sendStatus("SW:" + switchBits());

    _cmdMgr.registerCommand(
        "MODE", [this](const String &args) { // rejestracja komend
          if (args == "XOR" || args == "PUZZLE") {
            _mode = SwitchMode::PUZZLE_XOR;
            Serial.println("[SWITCH] Tryb: ZAGADKA XOR");
          } else if (args == "PANEL" || args == "HMI") {
            _mode = SwitchMode::CONTROL_PANEL;
            Serial.println("[SWITCH] Tryb: PANEL KONTROLNY");
          } else if (args == "DIRECT") {
            _mode = SwitchMode::DIRECT_LED;
            Serial.println("[SWITCH] Tryb: DIRECT LED");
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
        _ledBarColor = strip.Color(r, g, b);
      }
    });
  }

  void onReset() override { // reset do stanu początkowego
    strip.clear();
    strip.show();
  }

  void onUpdateLobby() override { // wysyłanie stanu switchy w lobby
    unsigned long now = millis();
    if (now - _lastSwBroadcast >= 2000) {
      _lastSwBroadcast = now;
      _comms.sendStatus("SW:" + switchBits());
    }
  }

  void onEnterPlaying() override {
    _lastShownBits = 0xFFFF;
    if (_mode == SwitchMode::PUZZLE_XOR) {
      generatePuzzle();
    }
    _comms.sendEvent("SW:" + switchBits());
    _comms.sendStatus("SW:" + switchBits());
    _lastSwBroadcast = millis();
  }

  void onUpdatePlaying() override {
    unsigned long now = millis();

    readSwitches(now);

    if (now - _lastSwBroadcast >= 1000) {
      _lastSwBroadcast = now;
      _comms.sendStatus("SW:" + switchBits());
    }

    if (_mode == SwitchMode::PUZZLE_XOR) {
      updateXorPuzzle();
    } else {
      updateDirectLed();
    }
  }

  void onEnterSolved() override { _solveStartTime = millis(); }

  void onUpdateSolved() override { // animacja wygranej (cyjanowe napełnienie i rozbłyski)
    unsigned long now = millis();
    if (now - _lastStripShow < 40) {
      return;
    }
    _lastStripShow = now;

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
  SwitchModule() : ShardModule("MODULE_03_SW", GATEWAY_MAC) {}
};

SwitchModule module;

void setup() { module.begin(); }

void loop() { module.loop(); }
