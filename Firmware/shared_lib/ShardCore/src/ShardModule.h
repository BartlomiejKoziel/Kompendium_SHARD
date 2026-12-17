#pragma once
#include "Arduino.h"
#include "CommandManager.h"
#include "CommsManager.h"

enum class ModuleState { // lista stanów w których może się znajdować moduł
  LOBBY,
  PLAYING,
  SOLVED
};

class ShardModule { // deklaracja klasy po której będą dziedzyczyć
                    // moduły-zagadki
protected:
  const char *_moduleId;  // Id modułu
  ModuleState _state;     // stan w jakim się znajduje
  CommandManager _cmdMgr; // podpięcie menagera komend
  CommsManager _comms;    // podpięcie managera komunikacji

  unsigned long _lastActivityTime;  // kiedy ostatnio był aktywny
  unsigned long _lastTelemetryTime; // kiedy ostatnio wysłał telemtrię
  unsigned long _solvedTime; // znacznik czasu kiedy rozwiązano zagadkę, służy
                             // do odliczania do powrotu do lobby

  virtual void onInit() = 0;       // co robi na starcie
  virtual void onReset() {}        // jak wygląda reset po rozwiązaniu zagadki
  virtual void onEnterPlaying() {} // co ma zrobić gdy zaczyna się zagadka
  virtual void onEnterSolved() {}  // co ma zrobić gdy zagadka ukończona

  virtual void onUpdateLobby() {}     // co ma robić w pętli w lobby
  virtual void onUpdatePlaying() = 0; // co ma robić w trakcie zagadki
  virtual void onUpdateSolved() {}    // co ma robić w stanie solved

  void recordActivity(); // metoda do rejestrowania aktywnosći(naciskanie
                         // przycisków itd)

  void sendEvent(const String &payload); //

public:
  ShardModule(const char *moduleId, const uint8_t *gatewayMac); // konstruktor

  virtual ~ShardModule() = default; // destruktor zapeniający że zostaną
                                    // zniszczone też obiekty pochodne

  void begin(); // co ma zrobić moduł na starcie

  void loop(); // co ma robić moduł w pętli

  void solve(const String &payload =
                 "SOLVED"); // metoda wywoływana przy rozwiązaniu zagadki

  ModuleState getState() const { return _state; } // getter stanu modułu
};
