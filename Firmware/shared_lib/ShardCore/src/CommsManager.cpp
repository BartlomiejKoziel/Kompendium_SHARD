#include "CommsManager.h"

CommsManager *CommsManager::_instance = nullptr;

CommsManager::CommsManager(const char *moduleId, CommandManager &cmdMgr,
                           const uint8_t *gatewayMac)
    : _moduleId(moduleId), _commandManager(cmdMgr), _eventQueue(nullptr),
      _statusMailbox(nullptr), _rxQueue(nullptr), _espNowReady(false),
      _ackResult(-1), _ackForEvt(false) {

  memcpy(_gatewayMac, gatewayMac, 6); // kopiuje bajty MAC do wewnętrznej
                                      // tablicy

  _statusStrategy = new StatusRetryStrategy(); // konstruktory strategii
  _eventStrategy = new CriticalRetryStrategy();
}

CommsManager::~CommsManager() {
  if (_statusStrategy)
    delete _statusStrategy; // destruktory
  if (_eventStrategy)
    delete _eventStrategy;
}

void CommsManager::begin() {
  _instance = this; // wskaźnik dla C w ESP-NOW

  _eventQueue =
      xQueueCreate(8, sizeof(QueueMessage)); // tworzenie kolejki na eventy
  _statusMailbox =
      xQueueCreate(1, sizeof(QueueMessage)); // tworzenia mailbox na statusy
  _rxQueue =
      xQueueCreate(8, sizeof(IncomingCommand)); // tworzenie bufora odbiorczego
  if (_eventQueue == nullptr || _statusMailbox == nullptr ||
      _rxQueue == nullptr) {
    Serial.println("[COMMS] BŁĄD: Nie udało się utworzyć kolejki wiadomości!");
    return;
  }

  WiFi.mode(WIFI_STA); // włączenie modułu wifi w trybie stacji
  WiFi.disconnect();   // rozłączenie wifi z wszelkimi sieciami

  esp_wifi_set_protocol(WIFI_IF_STA,
                        WIFI_PROTOCOL_LR); // ustawienie ESP-NOW long range
  esp_wifi_set_promiscuous(true);
  esp_wifi_set_channel(1, WIFI_SECOND_CHAN_NONE); // kanał 1
  esp_wifi_set_promiscuous(false);

  if (esp_now_init() != ESP_OK) {
    Serial.println("[COMMS] BŁĄD: Inicjalizacja ESP-NOW nie powiodła się!");
    return;
  }

  esp_now_register_send_cb(
      onDataSent); // rejestrujemy napisane przez nas funkcje callback w ESP
  esp_now_register_recv_cb(onDataRecv);

  esp_now_peer_info_t peerInfo = {}; // struktura na nowego peera
  memcpy(peerInfo.peer_addr, _gatewayMac, 6);
  peerInfo.channel = 1;
  peerInfo.encrypt = false;

  if (esp_now_add_peer(&peerInfo) != ESP_OK) {
    Serial.println("[COMMS] Ostrzeżenie: Nie udało się zarejestrować peera!");
  } else {
    _espNowReady = true;
    Serial.println("[COMMS] ESP-NOW Long Range zainicjalizowane pomyślnie.");
  }

  xTaskCreatePinnedToCore( // niezależny wątek do komunikacji radiowej
      commTask,            // funkcja którą ma wykonywać
      "CommTask",          // nazwa wątku
      4096,                // rozmiar pamieci ram
      this,                // adres tego obiektu
      1,                   // priorytet
      nullptr,             // uchwyt do wątku - niepotrzebny
      0                    // rdzeń procesora
  );
}

void CommsManager::sendStatus(const String &statusPayload) {
  if (_statusMailbox == nullptr)
    return;

  QueueMessage msg;
  msg.type = MsgType::STATUS;
  memset(msg.payload, 0, sizeof(msg.payload)); // czyszczenie bufora pamięci ram
  statusPayload.toCharArray(msg.payload,
                            sizeof(msg.payload)); // napis->tablica znaków

  xQueueOverwrite(_statusMailbox, &msg); // wrzucenie do mailbox
}

void CommsManager::sendEvent(const String &eventPayload) {
  if (_eventQueue == nullptr)
    return;

  QueueMessage msg;
  msg.type = MsgType::EVENT;
  memset(msg.payload, 0, sizeof(msg.payload));
  eventPayload.toCharArray(msg.payload, sizeof(msg.payload));

  xQueueSend(_eventQueue, &msg,
             pdMS_TO_TICKS(200)); // 200ms - maksymalny czas oczekiwania na
                                  // wolne miejsce w kolejce
}
// potwierdzenia ack
void CommsManager::onDataSent(const uint8_t *mac_addr,
                              esp_now_send_status_t status) {
  if (_instance) {
    if (status == ESP_NOW_SEND_SUCCESS) {
      _instance->_ackResult = 1;
    } else {
      _instance->_ackResult = 0;
    }
  }
}

void CommsManager::onDataRecv(const uint8_t *mac_addr, const uint8_t *data,
                              int len) {
  if (len < sizeof(EspNowMessage) || _instance == nullptr)
    return;
  if (_instance->_rxQueue == nullptr)
    return;

  const EspNowMessage *msg = (const EspNowMessage *)
      data; // konwersja surowych danych na strukturę ramki

  IncomingCommand cmd; // zmienna-pudełko na komendę
  memset(&cmd, 0, sizeof(cmd));
  strncpy(cmd.payload, msg->payload,
          sizeof(cmd.payload) - 1); // kopiuje treść rozkazu do wewnątrz klasy
  xQueueSend(_instance->_rxQueue, &cmd, 0); // wrzuca do kolejki odbiorczej
}

void CommsManager::processIncomingCommands() {
  if (_rxQueue == nullptr)
    return;

  IncomingCommand cmd;
  while (xQueueReceive(_rxQueue, &cmd, 0) == pdTRUE) {
    _commandManager.executeCommand(
        String(cmd.payload)); // dopóki są komendy, wyciąga wszystkie z kolejki
  }
}

void CommsManager::commTask(void *param) {
  CommsManager *self =
      (CommsManager *)param; // rzutowanie parametru do wewnątrz klasy
  QueueMessage msg;          // bufor na wiadomości

  while (true) {

    if (xQueueReceive(self->_eventQueue, &msg, 0) ==
        pdTRUE) { // priorytet dla zdarzeń
      self->sendWithStrategy(msg.payload, self->_eventStrategy, true);
      continue;
    }
    if (xQueueReceive(self->_statusMailbox, &msg, 0) ==
        pdTRUE) { // później statusy
      self->sendWithStrategy(msg.payload, self->_statusStrategy, false);
      continue;
    }

    if (xQueueReceive(self->_eventQueue, &msg, pdMS_TO_TICKS(20)) ==
        pdTRUE) { // jeśli pusto -> uśpienie dla oszczedzania energii
      self->sendWithStrategy(msg.payload, self->_eventStrategy, true);
    }
  }
}

bool CommsManager::sendWithStrategy(const char *payload,
                                    ITransmissionStrategy *strategy,
                                    bool isCritical) {
  if (!_espNowReady || strategy == nullptr)
    return false;

  EspNowMessage packet;
  memset(&packet, 0, sizeof(packet));
  strncpy(packet.module_id, _moduleId, sizeof(packet.module_id) - 1);
  strncpy(packet.payload, payload, sizeof(packet.payload) - 1);

  int attempt = 0;
  unsigned long lastAttemptTime = millis();

  while (true) {
    _ackResult = -1;

    esp_err_t result =
        esp_now_send(_gatewayMac, (uint8_t *)&packet, sizeof(packet));

    if (result == ESP_OK) {

      unsigned long waitStart = millis();
      while (millis() - waitStart < 50) {
        if (_ackResult == 1) {
          return true;
        }
        if (_ackResult == 0) {
          break;
        }
        vTaskDelay(pdMS_TO_TICKS(1));
      }
    }

    lastAttemptTime = millis();
    if (!strategy->shouldRetry(attempt, lastAttemptTime)) {
      return false;
    }

    unsigned long delayMs = strategy->getNextDelay(attempt);
    vTaskDelay(pdMS_TO_TICKS(delayMs));

    attempt++;
  }
}
