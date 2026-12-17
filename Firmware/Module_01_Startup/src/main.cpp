#include <Arduino.h>
#include <ShardModule.h>

const int KEY_PIN = 4;         // stacyjka z kluczykiem
const int BUTTON_PIN = 5;      // duży czerwony przycisk
const int BUTTON_LED_PIN = 42; // led przycisku
const int SSR_PIN = 20;        // sterowanie kogutami

const uint8_t GATEWAY_MAC[6] = {0x44, 0x1B, 0xF6, 0xCE, 0xFB, 0x84};

class StartupModule : public ShardModule {
private:
  bool _lastButtonState = false;
  unsigned long _lastButtonDebounce = 0;
  const unsigned long DEBOUNCE_DELAY = 50;

  bool _alarmActive = false;
  bool _missionStarted = false;
  bool _lastKeyActive = true;
  bool _rawKeyActive = true;
  unsigned long _lastKeyDebounce = 0;

  bool isKeyTurned() const { return digitalRead(KEY_PIN) == LOW; }

  void writeButtonLed(uint8_t brightness) {
    analogWrite(BUTTON_LED_PIN,
                255 - brightness); // odwrócona logika bo włączamy stanem LOW
  }
  // zachowanie led na przycisku
  void updateButtonLed(bool keyActive, bool buttonPressed, unsigned long now) {
    if (_missionStarted) {
      if (!keyActive) {
        bool blink = ((now / 500) % 2) == 0; // pulsowanie w trybie pauzy
        writeButtonLed(blink ? 255 : 0);
        return;
      }
      writeButtonLed(0); // ciągłe światło po wystartowaniu gry
      return;
    }

    if (!keyActive) {
      const unsigned long periodMs = 4000;
      unsigned long t = now % periodMs;
      unsigned long half = periodMs / 2;
      unsigned long rise = (t < half) ? t : (periodMs - t);
      uint8_t brightness = (uint8_t)((rise * 255) / half);
      writeButtonLed(brightness);
      return;
    }

    if (buttonPressed) {
      writeButtonLed(255);
      return;
    }

    bool blinkOn = ((now / 125) % 2) == 0;
    writeButtonLed(blinkOn ? 255 : 0);
  }

  void checkStartCondition(
      bool keyActive,
      bool buttonPressed) { // sprawdzanie warunków do startu gry
    if (keyActive && buttonPressed) {
      bool isEdge = !_lastButtonState && (millis() - _lastButtonDebounce >
                                          DEBOUNCE_DELAY); // wykrywanie zboczem
      if (isEdge) {
        _lastButtonDebounce = millis();
        Serial.println(
            "[STARTUP] Start gry"); // pisanie na serialu (tylko do debugu)
        _missionStarted = true;
        sendEvent("START"); // wysłanie do herald
        _state = ModuleState::PLAYING; // przejście w stan gry: od teraz
        onEnterPlaying();              // monitorowanie kluczyka (pauza)
      }
    }
    _lastButtonState = buttonPressed;
  }

  void checkKeyPlaying(unsigned long now) { // sprawdzanie czy kluczyk nie zostal wyjety
    bool raw = isKeyTurned();
    if (raw != _rawKeyActive) {
      _rawKeyActive = raw;
      _lastKeyDebounce = now;
    }
    if ((now - _lastKeyDebounce >= DEBOUNCE_DELAY) && (raw != _lastKeyActive)) {
      _lastKeyActive = raw;
      if (!_lastKeyActive) {
        Serial.println("[STARTUP] Kluczyk wyciagniety - PAUZA");
        sendEvent("KEY:OFF");
      } else {
        Serial.println("[STARTUP] Kluczyk wlozony - WZNOWIENIE");
        sendEvent("KEY:ON");
      }
    }
  }

  void updatePlayingAlarm() { // włączanie kogutów na alarm
    if (!_lastKeyActive) {
      digitalWrite(SSR_PIN, LOW); // koguty wyciszone w trakcie pauzy
    } else {
      digitalWrite(SSR_PIN, _alarmActive ? HIGH : LOW);
    }
  }
  // sprawdzanie wciśnięcia przycisku - możliwe wykorzystanie w scenariuszach,
  // gdzie można zatwierdzać za pomocą tego przycisku
  void checkPlayingButton(unsigned long now) {
    bool buttonPressed = (digitalRead(BUTTON_PIN) == LOW);
    if (buttonPressed && !_lastButtonState &&
        (now - _lastButtonDebounce > DEBOUNCE_DELAY)) {
      _lastButtonDebounce = now;
      Serial.println("[STARTUP] Przycisk wcisniety");
      sendEvent("BUTTON_PRESSED");
    }
    _lastButtonState = buttonPressed;
  }

protected:
  void onInit() override { // inicjalizacja pinów
    pinMode(KEY_PIN, INPUT_PULLUP);
    pinMode(BUTTON_PIN, INPUT_PULLUP);
    pinMode(BUTTON_LED_PIN, OUTPUT);
    pinMode(SSR_PIN, OUTPUT);

    delay(10);
    _lastButtonState = (digitalRead(BUTTON_PIN) == LOW);

    analogWrite(BUTTON_LED_PIN, 0);
    digitalWrite(SSR_PIN, LOW);

    _cmdMgr.registerCommand(
        "ALARM_ON", [this](const String &args) { // rejestracja komend
          _alarmActive = true;
          digitalWrite(SSR_PIN, HIGH);
          _comms.sendEvent("ACK:ALARM_ON");
          Serial.println("[STARTUP] Koguty alarmowe 12V: WLACZONE");
        });

    _cmdMgr.registerCommand("ALARM_OFF", [this](const String &args) {
      _alarmActive = false;
      digitalWrite(SSR_PIN, LOW);
      _comms.sendEvent("ACK:ALARM_OFF");
      Serial.println("[STARTUP] Koguty alarmowe 12V: WYLACZONE");
    });
  }

  void onReset() override { // reset do stanu początkowego
    _alarmActive = false;
    _missionStarted = false;
    _lastKeyActive = true;
    _rawKeyActive = true;
    digitalWrite(SSR_PIN, LOW);
  }

  void onEnterPlaying() override {
    _lastKeyActive = isKeyTurned();
    _rawKeyActive = _lastKeyActive;
  }

  void
  onUpdateLobby() override { // pętla w trakcie trwania stanu LOBBY: alarm
                             // wyłączony, świecenie led przycisku, sprawdzanie
                             // czy warunki rozpoczęcia gry spełnione
    unsigned long now = millis();
    bool keyActive = isKeyTurned();
    bool buttonPressed = (digitalRead(BUTTON_PIN) == LOW);

    if (_alarmActive) {
      digitalWrite(SSR_PIN, HIGH);
    } else {
      digitalWrite(SSR_PIN, LOW);
    }

    updateButtonLed(keyActive, buttonPressed, now);
    checkStartCondition(keyActive, buttonPressed);
  }

  void
  onUpdatePlaying() override { // pętla w trakcie trwania stanu PLAYING
    unsigned long now = millis();

    checkKeyPlaying(now);
    updatePlayingAlarm();
    updateButtonLed(_lastKeyActive, (digitalRead(BUTTON_PIN) == LOW), now);
    checkPlayingButton(now);
  }

  void onEnterSolved() override { // wyłączenie alarmu po rozwiązaniu zagadki
    _alarmActive = false;
    digitalWrite(SSR_PIN, LOW);
  }

  void onUpdateSolved() override {
    bool keyActive = isKeyTurned();
    bool buttonPressed = (digitalRead(BUTTON_PIN) == LOW);
    updateButtonLed(keyActive, buttonPressed, millis());
  }

public:
  StartupModule()
      : ShardModule("MODULE_01_START", GATEWAY_MAC) {} // definicja konstruktora
};

StartupModule module;

void setup() { module.begin(); }

void loop() { module.loop(); }