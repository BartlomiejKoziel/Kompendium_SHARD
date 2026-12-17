#pragma once
#include "Arduino.h"
#include "CommandManager.h"
#include "TransmissionStrategy.h"
#include <WiFi.h>
#include <esp_now.h>
#include <esp_wifi.h>

class EspNowMessage { // definicja struktury wiadomości ESP-NOW
public:
  char module_id[16];
  char payload[200];
};

enum class MsgType { // typ wiadomości -> jaka strategia zostanie użyta
  STATUS,
  EVENT
};

struct QueueMessage { // struktura pakietu w kolejce
  MsgType type;
  char payload[200];
};

struct IncomingCommand { // kontener na odebraną komendę o stałym rozmiarze
                         // 200bajtów
  char payload[200];
};

class CommsManager { // definicja klasy CommsManager
private:
  const char *_moduleId;
  CommandManager &_commandManager; // referencja do CommandManager
  uint8_t _gatewayMac[6] = {0};    // tabela do przechowywania MAC gateway

  QueueHandle_t _eventQueue =
      nullptr; // kolejka na wydarzenia krytyczne. Ma rozmmiar 8.
  QueueHandle_t _statusMailbox =
      nullptr; // skrzynka na statusy. Ma rozmiar 1. Stare wpisy są nadpisywane
               // żeby mieć najnowszy status
  QueueHandle_t _rxQueue = nullptr; // bufor odbiorczy, żeby onDataRecv nie
                                    // traciło czasu na wykonywanie kodu tylko
                                    // było gotowe do odbioru kolejnych pakietów
  bool _espNowReady = false;        // flaga gotowości nadawania
  volatile int _ackResult = -1;     // flaga odbioru ack
  volatile bool _ackForEvt = false; // zapasowa flaga potwierdzenia dla zdarzeń

  ITransmissionStrategy *_statusStrategy = nullptr; // wskaźniki na strategie
  ITransmissionStrategy *_eventStrategy = nullptr;
  // funkcje static bo potrzebuje tego C w ESP-NOW
  static CommsManager
      *_instance; // wskaźnik na obiekt tej klasy (potrzebny dla C w ESP-NOW)

  static void onDataSent(
      const uint8_t *mac_addr,
      esp_now_send_status_t status); // wywoływana po zakończeniu nadawania.
                                     // Zwraca potwierdzenie ack
  static void onDataRecv(const uint8_t *mac_addr, const uint8_t *data,
                         int len); // wywoływana żeby przerzucić pakiet z
                                   // powietrza do kolejki _rxQueue

  static void
  commTask(void *param); // wątek asynchroniczny, obsługuje transmisję radiową

  bool sendWithStrategy(const char *payload, ITransmissionStrategy *strategy,
                        bool isCritical); // wysyłka konkretną strategią

public:
  CommsManager(const char *moduleId, CommandManager &cmdMgr,
               const uint8_t *gatewayMac); // konstruktor

  ~CommsManager(); // destruktor

  void begin();

  void sendStatus(const String &statusPayload); // wysyłka statusu

  void sendEvent(const String &eventPayload); // wysyłka event

  void processIncomingCommands(); // wyciąga odebrane rozkazy z kolejki _rxQueue
                                  // i prezkazuje do wykonania w _commandManager

  bool isReady() const {
    return _espNowReady;
  } // sprawdza czy radio jest gotowe do odbioru pakietów
};
