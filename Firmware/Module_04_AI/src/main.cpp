#include "ShardModule.h"
#include <Adafruit_NeoPixel.h>
#include <Arduino.h>
#include <TM1637Display.h>

const int NUM_DISPLAYS = 3;

const int CLK_PINS[NUM_DISPLAYS] = {9, 11, 13};
const int DIO_PINS[NUM_DISPLAYS] = {10, 12, 14};
const int BUTTON_PINS[NUM_DISPLAYS] = {4, 5, 6};
const int BTN_LED_PINS[NUM_DISPLAYS] = {35, 36, 37};
const int STRIP_PINS[NUM_DISPLAYS] = {15, 16, 17};
const int STRIP_LEDS = 11;

const uint8_t GATEWAY_MAC[6] = {0x44, 0x1B, 0xF6, 0xCE, 0xFB, 0x84};

const uint8_t SEG_ERR[] = {SEG_A | SEG_D | SEG_E | SEG_F | SEG_G, SEG_E | SEG_G,
                           SEG_E | SEG_G, 0x00};

const uint8_t SEG_GOOD[] = { // maska napisu good
    SEG_A | SEG_C | SEG_D | SEG_E | SEG_F, SEG_C | SEG_D | SEG_E | SEG_G,
    SEG_C | SEG_D | SEG_E | SEG_G, SEG_B | SEG_C | SEG_D | SEG_E | SEG_G};

const uint8_t SEG_SUCC[] = {
    SEG_A | SEG_C | SEG_D | SEG_F | SEG_G, // maska napisu succ
    SEG_B | SEG_C | SEG_D | SEG_E | SEG_F, SEG_A | SEG_D | SEG_E | SEG_F,
    SEG_A | SEG_D | SEG_E | SEG_F};

TM1637Display displays[NUM_DISPLAYS] = {
    TM1637Display(CLK_PINS[0], DIO_PINS[0]),
    TM1637Display(CLK_PINS[1], DIO_PINS[1]),
    TM1637Display(CLK_PINS[2], DIO_PINS[2])};

Adafruit_NeoPixel strips[NUM_DISPLAYS] = {
    Adafruit_NeoPixel(STRIP_LEDS, STRIP_PINS[0], NEO_GRB + NEO_KHZ800),
    Adafruit_NeoPixel(STRIP_LEDS, STRIP_PINS[1], NEO_GRB + NEO_KHZ800),
    Adafruit_NeoPixel(STRIP_LEDS, STRIP_PINS[2], NEO_GRB + NEO_KHZ800)};

enum class AiMode {
  PUZZLE_AI,
  TELEMETRY_DISPLAY,
  MANUAL_TERMINAL
}; // tryby działania modułu

enum class FeedbackState { NONE, SHOWING_ERR, SHOWING_GOOD };

class AiModule : public ShardModule {
private:
  volatile AiMode _mode = AiMode::PUZZLE_AI;
  FeedbackState _feedback = FeedbackState::NONE;
  unsigned long _feedbackStartTime = 0;

  bool _lastBtnState[NUM_DISPLAYS] = {HIGH, HIGH, HIGH};
  unsigned long _lastBtnDebounce[NUM_DISPLAYS] = {0, 0, 0};
  const unsigned long DEBOUNCE_DELAY = 50;

  int _numbers[NUM_DISPLAYS] = {0, 0, 0};
  int _correctIndex = 0;
  int _streak = 0;
  int _activeRule = 0;
  String _currentRule = "NAJWIEKSZA";

  const int STREAK_TARGET = 6;
  unsigned long _solveStartTime = 0;
  int _telemetryValues[NUM_DISPLAYS] = {0, 0, 0};

  bool _waitingForRelease = false;
  unsigned long _lastAnswerTime = 0;
  const unsigned long ANSWER_COOLDOWN = 300;

  void generateEvenOdd() {
    _correctIndex = random(0, NUM_DISPLAYS);
    for (int i = 0; i < NUM_DISPLAYS; i++) {
      if (i == _correctIndex) {
        _numbers[i] = random(500, 5000) * 2; // poprawna = parzysta
      } else {
        _numbers[i] = random(500, 5000) * 2 + 1; // niepoprawne = nieparzyste
      }
    }
  }

  void generateDivisibleBy5() {
    _correctIndex = random(0, NUM_DISPLAYS);
    for (int i = 0; i < NUM_DISPLAYS; i++) {
      if (i == _correctIndex) {
        _numbers[i] = random(200, 2000) * 5; // poprawna = podzielna przez 5
      } else {
        _numbers[i] = random(200, 2000) * 5 + random(1, 5); // niepoprawne = niepodzielne
      }
    }
  }

  void generateThousands() {
    _correctIndex = random(0, NUM_DISPLAYS);
    int baseThousand = random(1, 10);
    int anomalyThousand = random(1, 10);
    while (anomalyThousand == baseThousand) {
      anomalyThousand = random(1, 10);
    }

    for (int i = 0; i < NUM_DISPLAYS; i++) {
      if (i == _correctIndex) {
        _numbers[i] = anomalyThousand * 1000 + random(0, 1000);
      } else {
        _numbers[i] = baseThousand * 1000 + random(0, 1000);
      }
    }
  }

  void generateLargest() {
    _numbers[0] = random(100, 9000);
    _numbers[1] = random(100, 9000);
    _numbers[2] = random(100, 9000);

    _correctIndex = 0;
    for (int i = 1; i < NUM_DISPLAYS; i++) {
      if (_numbers[i] > _numbers[_correctIndex]) {
        _correctIndex = i;
      }
    }

    for (int i = 0; i < NUM_DISPLAYS; i++) {
      if (i != _correctIndex && _numbers[i] >= _numbers[_correctIndex]) {
        _numbers[_correctIndex] = _numbers[i] + 1;
      }
    }
  }

  void generatePuzzle() {
    if (_activeRule == 0) {
      _currentRule = "PARZYSTOSC";
      generateEvenOdd();
    } else if (_activeRule == 1) {
      _currentRule = "PODZIELNE_5";
      generateDivisibleBy5();
    } else if (_activeRule == 2) {
      _currentRule = "TYSIACE";
      generateThousands();
    } else {
      _currentRule = "NAJWIEKSZA";
      generateLargest();
    }

    for (int i = 0; i < NUM_DISPLAYS; i++) {
      displays[i].showNumberDec(_numbers[i]);
    }

    // Wysłanie telemetrii zagadki do mostka HERALD i panelu MG (kody ASCII odporne na błędy)
    String payload = "PUZ:" + _currentRule + ":" + String(_numbers[0]) + "," + String(_numbers[1]) + "," + String(_numbers[2]) + ":" + String(_correctIndex + 1);
    _comms.sendStatus(payload);
  }

  void updateProgressStrips() {
    for (int i = 0; i < NUM_DISPLAYS; i++) {
      int threshold = (i + 1) * 2;
      int greenLeds = 0;
      if (_streak >= threshold) {
        greenLeds = 10;
      } else if (_streak == threshold - 1) {
        greenLeds = 5;
      }

      for (int p = 0; p < STRIP_LEDS; p++) {
        if (p < 10) {
          if (p < greenLeds) {
            strips[i].setPixelColor(p, strips[i].Color(0, 100, 0));
          } else {
            strips[i].setPixelColor(p, strips[i].Color(10, 0, 0)); // przyciemnione czerwone tło paska postępu
          }
        } else {
          strips[i].setPixelColor(p, 0);
        }
      }
      strips[i].show();
    }
  }

  void handleAnswer(int buttonIndex) {
    if (buttonIndex == _correctIndex) {
      _streak++;
      _comms.sendStatus("STREAK:" + String(_streak));
      updateProgressStrips();

      _feedback = FeedbackState::SHOWING_GOOD;
      _feedbackStartTime = millis();
      for (int i = 0; i < NUM_DISPLAYS; i++) {
        displays[i].setSegments(SEG_GOOD);
      }
    } else {
      _streak = 0;
      _comms.sendEvent("WRONG");
      _comms.sendStatus("WRONG");
      updateProgressStrips();

      _feedback = FeedbackState::SHOWING_ERR;
      _feedbackStartTime = millis();
      for (int i = 0; i < NUM_DISPLAYS; i++) {
        displays[i].setSegments(SEG_ERR);
      }
    }
  }

  void checkButtons(unsigned long now) {
    if (_waitingForRelease) {
      bool allReleased = true;
      for (int i = 0; i < NUM_DISPLAYS; i++) {
        if (digitalRead(BUTTON_PINS[i]) == LOW) {
          allReleased = false;
          break;
        }
      }
      if (allReleased) {
        _waitingForRelease = false;
      } else {
        return;
      }
    }

    if (now - _lastAnswerTime < ANSWER_COOLDOWN) {
      return;
    }

    for (int i = 0; i < NUM_DISPLAYS; i++) {
      bool reading = (digitalRead(BUTTON_PINS[i]) == LOW);

      if (reading && !_lastBtnState[i] &&
          (now - _lastBtnDebounce[i] > DEBOUNCE_DELAY)) {
        _lastBtnDebounce[i] = now;
        _lastAnswerTime = now;
        _waitingForRelease = true;

        if (_mode == AiMode::PUZZLE_AI) {
          handleAnswer(i);
        } else {
          sendEvent("BTN:" + String(i + 1));
        }
      }
      _lastBtnState[i] = reading;
    }
  }

protected:
  void onInit() override {
    randomSeed(analogRead(9) + micros());

    for (int i = 0; i < NUM_DISPLAYS; i++) {
      pinMode(BUTTON_PINS[i], INPUT_PULLUP);
      pinMode(BTN_LED_PINS[i], OUTPUT);
      digitalWrite(BTN_LED_PINS[i], LOW);

      displays[i].setBrightness(7);
      displays[i].clear();

      strips[i].begin();
      strips[i].setBrightness(150);
      strips[i].clear();
      strips[i].show();
    }

    _cmdMgr.registerCommand("MODE", [this](const String &args) {
      if (args == "AI" || args == "PUZZLE") {
        _mode = AiMode::PUZZLE_AI;
      } else if (args == "DISPLAY" || args == "TELEMETRY") {
        _mode = AiMode::TELEMETRY_DISPLAY;
      } else if (args == "TERMINAL") {
        _mode = AiMode::MANUAL_TERMINAL;
      }
    });

    _cmdMgr.registerCommand("DISP", [this](const String &args) {
      int colon = args.indexOf(':');
      if (colon != -1) {
        int dispIdx = args.substring(0, colon).toInt() - 1;
        int val = args.substring(colon + 1).toInt();
        if (dispIdx >= 0 && dispIdx < NUM_DISPLAYS) {
          _telemetryValues[dispIdx] = val;
          displays[dispIdx].showNumberDec(val);
        }
      }
    });
  }

  void onReset() override {
    _streak = 0;
    _feedback = FeedbackState::NONE;
    _waitingForRelease = true;
    _lastAnswerTime = millis();
    _activeRule = random(0, 4); // nowa reguła przy resecie
    for (int i = 0; i < NUM_DISPLAYS; i++) {
      displays[i].clear();
      digitalWrite(BTN_LED_PINS[i], LOW);
      strips[i].clear();
      strips[i].show();
    }
  }

  void onEnterPlaying() override {
    _streak = 0;
    _feedback = FeedbackState::NONE;
    _waitingForRelease = true;
    _lastAnswerTime = millis();
    _activeRule = random(0, 4); // jedna stała reguła na całą sesję awarii
    for (int i = 0; i < NUM_DISPLAYS; i++) {
      digitalWrite(BTN_LED_PINS[i], HIGH);
    }
    if (_mode == AiMode::PUZZLE_AI) {
      generatePuzzle();
      updateProgressStrips();
    }
  }

  void onUpdateLobby() override {}

  void onUpdatePlaying() override {
    unsigned long now = millis();

    if (_feedback == FeedbackState::SHOWING_ERR) {
      if (now - _feedbackStartTime >= 1500) {
        _feedback = FeedbackState::NONE;
        generatePuzzle();
        updateProgressStrips();
      }
      return;
    }

    if (_feedback == FeedbackState::SHOWING_GOOD) {
      if (now - _feedbackStartTime >= 1000) {
        _feedback = FeedbackState::NONE;
        if (_streak >= STREAK_TARGET) {
          Serial.println("[AI] Zagadka ROZWIĄZANA! (6/6 -> SOLVED)");
          solve("SOLVED");
        } else {
          generatePuzzle();
          updateProgressStrips();
        }
      }
      return;
    }

    checkButtons(now);
  }

  void onEnterSolved() override {
    _solveStartTime = millis();
    _feedback = FeedbackState::NONE;
    for (int i = 0; i < NUM_DISPLAYS; i++) {
      digitalWrite(BTN_LED_PINS[i], LOW);
    }
  }

  void onUpdateSolved() override { // animacja wygranej (cyjanowe napełnienie, rozbłyski i napis SUCC)
    unsigned long elapsed = millis() - _solveStartTime;

    if (elapsed < 800) {
      // Faza 1: napełnianie małych pasków kolorem cyjanowym
      int currentLed = elapsed / (800 / STRIP_LEDS);
      for (int i = 0; i < NUM_DISPLAYS; i++) {
        displays[i].setSegments(SEG_SUCC);
        strips[i].clear();
        for (int p = 0; p <= currentLed && p < STRIP_LEDS; p++) {
          strips[i].setPixelColor(p, strips[i].Color(0, 220, 255));
        }
        strips[i].show();
      }
    } else if (elapsed < 2400) {
      // Faza 2: potrójny rozbłysk cyjanem i miganie napisu SUCC
      bool on = ((elapsed / 250) % 2 == 0);
      for (int i = 0; i < NUM_DISPLAYS; i++) {
        if (on) {
          displays[i].setSegments(SEG_SUCC);
          for (int p = 0; p < STRIP_LEDS; p++) {
            strips[i].setPixelColor(p, strips[i].Color(0, 220, 255));
          }
        } else {
          displays[i].clear();
          strips[i].clear();
        }
        strips[i].show();
      }
    } else {
      // Faza 3: stały napis SUCC i stałe podświetlenie chłodnym błękitem
      for (int i = 0; i < NUM_DISPLAYS; i++) {
        displays[i].setSegments(SEG_SUCC);
        for (int p = 0; p < STRIP_LEDS; p++) {
          strips[i].setPixelColor(p, strips[i].Color(0, 100, 200));
        }
        strips[i].show();
      }
    }
  }

public:
  AiModule() : ShardModule("MODULE_04_AI", GATEWAY_MAC) {}
};

AiModule module;

void setup() { module.begin(); }

void loop() { module.loop(); }
