#include <Arduino.h>
#include <WiFi.h>
#include <esp_now.h>
#include <esp_wifi.h>
#include <freertos/FreeRTOS.h>
#include <freertos/queue.h>

struct MacAddress {
  uint8_t bytes[6] = {0};

  bool operator==(const MacAddress &other)
      const { // przeciążenie operatora porównania do porównywania adresów MAC
    return memcmp(bytes, other.bytes, 6) == 0;
  }

  bool operator!=(const MacAddress &other) const { return !(*this == other); }

  String toString()
      const { // funkcja pomocnicza przerabiająca adres MAC z tablicy na string
    String res = "";
    for (int i = 0; i < 6; i++) {
      if (bytes[i] < 16) {
        res += "0";
      }
      res += String(bytes[i], HEX);
      if (i < 5) {
        res += ":";
      }
    }
    res.toUpperCase();
    return res;
  }
};

class EspNowPacket { // struktura pakietu
public:
  char module_id[16] = {0};
  char payload[200] = {0};
};

struct IncomingRadio { // struktura danych z radia
  uint8_t mac[6];
  char moduleId[16];
  char payload[200];
};

struct ModuleRecord { // struktura przechowująca dane na temat konkretnego
                      // modułu
  String id;
  MacAddress mac;
  unsigned long lastSeenTime = 0;
  bool isOnline = false;
  int probeAttempts = 0;
  unsigned long lastProbeTime = 0;
};

class Gateway {
private:
  static const int MAX_MODULES = 10;
  static const int RADIO_QUEUE_LEN = 32;
  static const int USB_LINE_MAX = 160; // maksymalna długość lini z USB

  ModuleRecord _modules[MAX_MODULES]; // stworzenie pojemników na recordy
                                      // modułów
  int _moduleCount = 0;

  QueueHandle_t _radioQueue = nullptr;
  char _usbLine[USB_LINE_MAX];
  int _usbLineLen = 0;

  static Gateway *_instance; // wskaźnik dla C w ESP-NOW

  static void onDataRecv(const uint8_t *mac_addr, const uint8_t *data,
                         int len); // callback odbioru pakietu

  bool ensurePeerRegistered(
      const MacAddress &mac); // rejestracja modułu w tablicy peerów
  void checkActiveProbing();  // sprawdza live modułów - ping
  void processRadioQueue();   // odbiera pakiety z radia i przekazuje na USB
  void pollUsbRx();           // odbiera bajty z USB i składa na tekst
  void handleUsbLine(
      const char *line); // parsuje komendę z USB razem z moduleId i wysyła
  void writeStatus(
      const char *moduleId,
      const char *payload); // odbiera ramki status, formatuje i wysyła na USB

public:
  Gateway() = default; // konstruktor

  void begin();
  void loop();

  bool sendCommand(const String &targetId, const String &command);
  void broadcastCommand(const String &command);
};

Gateway *Gateway::_instance = nullptr; // inicjalizacja wskaźnika wartością null

void Gateway::writeStatus(const char *moduleId, const char *payload) {
  Serial.print("STATUS|");
  Serial.print(moduleId);
  Serial.print("|");
  Serial.println(payload);
}

void Gateway::begin() {
  _instance = this;
  Serial.begin(115200);
  delay(500);

  _radioQueue = xQueueCreate(
      RADIO_QUEUE_LEN,
      sizeof(IncomingRadio)); // swtorzenie kolejki na pakiety z radia
  _usbLineLen = 0;
  _usbLine[0] = 0;

  Serial.println("[GATEWAY] Inicjalizacja Gateway...");

  if (_radioQueue == nullptr) {
    Serial.println("[GATEWAY] Blad: brak kolejki radia!");
    return;
  }

  WiFi.mode(WIFI_STA);
  WiFi.disconnect();

  esp_wifi_set_protocol(WIFI_IF_STA, WIFI_PROTOCOL_LR);
  esp_wifi_set_promiscuous(true);
  esp_wifi_set_channel(1, WIFI_SECOND_CHAN_NONE);
  esp_wifi_set_promiscuous(false);

  if (esp_now_init() != ESP_OK) {
    Serial.println("[GATEWAY] Blad inicjalizacji ESP-NOW!");
    return;
  }

  esp_now_register_recv_cb(
      onDataRecv); // przypisanie funkcji callback do sprzętowego odbioru ramki

  uint8_t broadcastMac[6] = {0xFF, 0xFF, 0xFF,
                             0xFF, 0xFF, 0xFF}; // konfiguracja broadcast
  esp_now_peer_info_t bcastPeer = {};
  memcpy(bcastPeer.peer_addr, broadcastMac, 6);
  bcastPeer.channel = 1;
  bcastPeer.encrypt = false;
  esp_now_add_peer(&bcastPeer);

  Serial.println("[GATEWAY] Gotowy! MAC: " + WiFi.macAddress());

  broadcastCommand("DISCOVERY"); // rozesłanie komendy ujawniającej moduły
}

void Gateway::onDataRecv(const uint8_t *mac_addr, const uint8_t *data,
                         int len) {
  if (len < sizeof(EspNowPacket) || _instance == nullptr) {
    return;
  }
  if (_instance->_radioQueue == nullptr) {
    return;
  }

  const EspNowPacket *packet = (const EspNowPacket *)data;

  IncomingRadio msg;
  memset(&msg, 0, sizeof(msg));
  memcpy(msg.mac, mac_addr, 6);
  strncpy(msg.moduleId, packet->module_id, sizeof(msg.moduleId) - 1);
  strncpy(msg.payload, packet->payload, sizeof(msg.payload) - 1);

  xQueueSend(_instance->_radioQueue, &msg, 0);
}

void Gateway::processRadioQueue() {
  if (_radioQueue == nullptr) {
    return;
  }
  IncomingRadio msg;
  while (xQueueReceive(_radioQueue, &msg, 0) == pdTRUE) {
    MacAddress senderMac;
    memcpy(senderMac.bytes, msg.mac, 6);

    ensurePeerRegistered(senderMac); // rejestracja modułu z jego MAC

    for (int i = 0; i < _moduleCount; i++) {
      if (_modules[i].mac == senderMac) { // wyszukanie modułu o odpowiednim MAC
        _modules[i].id = String(msg.moduleId); // przypisanie mu odpowiedniego
                                               // ID
        _modules[i].lastSeenTime = millis();
        _modules[i].probeAttempts = 0;

        if (!_modules[i].isOnline) { // wykrycie powrotu modułu do ONLINE
          _modules[i].isOnline = true;
          writeStatus(msg.moduleId, "ONLINE");
        }
        break;
      }
    }

    writeStatus(msg.moduleId, msg.payload);
  }
}

bool Gateway::ensurePeerRegistered(const MacAddress &mac) {
  for (int i = 0; i < _moduleCount; i++) {
    if (_modules[i].mac == mac) {
      return true;
    }
  }

  if (_moduleCount < MAX_MODULES) {
    _modules[_moduleCount].mac = mac;
    _modules[_moduleCount].lastSeenTime = millis();
    _moduleCount++;

    esp_now_peer_info_t peerInfo = {};
    memcpy(peerInfo.peer_addr, mac.bytes, 6);
    peerInfo.channel = 1;
    peerInfo.encrypt = false;
    esp_now_add_peer(&peerInfo);

    Serial.print("[GATEWAY] Auto-Discovery: Zarejestrowano modul MAC: ");
    Serial.println(mac.toString());
    return true;
  }
  return false;
}

bool Gateway::sendCommand(const String &targetId,
                          const String &command) { // wysyłanie komendy unicast
  for (int i = 0; i < _moduleCount; i++) {
    if (_modules[i].id == targetId) {
      EspNowPacket packet;
      strncpy(packet.module_id, "GATEWAY", sizeof(packet.module_id) - 1);
      strncpy(packet.payload, command.c_str(), sizeof(packet.payload) - 1);

      esp_err_t result = esp_now_send(_modules[i].mac.bytes, (uint8_t *)&packet,
                                      sizeof(packet));
      return (result == ESP_OK);
    }
  }

  // jeśli moduł nie jest jeszcze w tablicy peerów, wyślij broadcastem
  uint8_t broadcastMac[6] = {0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF};
  EspNowPacket packet;
  strncpy(packet.module_id, "GATEWAY", sizeof(packet.module_id) - 1);
  strncpy(packet.payload, command.c_str(), sizeof(packet.payload) - 1);
  esp_err_t bcastResult =
      esp_now_send(broadcastMac, (uint8_t *)&packet, sizeof(packet));
  return (bcastResult == ESP_OK);
}

void Gateway::broadcastCommand(
    const String &command) { // wysyłanie komendy broadcast
  bool sentUnicast = false;
  for (int i = 0; i < _moduleCount; i++) {
    if (_modules[i].id.length() == 0) {
      continue;
    }
    if (sendCommand(_modules[i].id, command)) {
      sentUnicast = true;
    }
  }

  if (!sentUnicast) {
    uint8_t broadcastMac[6] = {0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF};
    EspNowPacket packet;
    strncpy(packet.module_id, "GATEWAY", sizeof(packet.module_id) - 1);
    strncpy(packet.payload, command.c_str(), sizeof(packet.payload) - 1);
    esp_now_send(broadcastMac, (uint8_t *)&packet, sizeof(packet));
  }
}

void Gateway::checkActiveProbing() {
  unsigned long now = millis();

  for (int i = 0; i < _moduleCount; i++) {
    if (_modules[i].id.length() == 0) {
      continue;
    }

    if (_modules[i].isOnline &&
        (now - _modules[i].lastSeenTime >=
         16000)) { // warunek aktywnego sondowania: syganł dawniej niż 16s temu

      if (now - _modules[i].lastProbeTime >=
          1000) { // sondowanie modułów pingami
        _modules[i].lastProbeTime = now;
        _modules[i].probeAttempts++;

        sendCommand(_modules[i].id, "PING");

        if (_modules[i].probeAttempts >=
            3) { // po 3 nieudanych próbach uznajemy za offline
          _modules[i].isOnline = false;
          _modules[i].probeAttempts = 0;
          writeStatus(_modules[i].id.c_str(), "OFFLINE");
        }
      }
    }
  }
}

void Gateway::handleUsbLine(
    const char *line) { // zamienia otrzymanego stringa na sformatowaną komendę
  String input = String(line);
  input.trim();
  if (input.length() == 0) {
    return;
  }

  int colonIndex = input.indexOf(':');
  if (colonIndex == -1) {
    return;
  }

  String target = input.substring(0, colonIndex);
  String cmd = input.substring(colonIndex + 1);

  if (target == "ALL") {
    broadcastCommand(cmd);
  } else {
    sendCommand(target, cmd);
  }
}

void Gateway::pollUsbRx() {
  while (Serial.available() > 0) {
    char c = (char)Serial.read();
    if (c == '\n' || c == '\r') {
      if (_usbLineLen > 0) {
        _usbLine[_usbLineLen] = 0;
        handleUsbLine(
            _usbLine);   // zamienia otrzymanego stringa na sformatowaną komendę
        _usbLineLen = 0; // reset bufora
      }
      continue;
    }
    if (_usbLineLen < USB_LINE_MAX - 1) {
      _usbLine[_usbLineLen++] = c;
    }
  }
}

void Gateway::loop() { // pętla gateway
  processRadioQueue();
  checkActiveProbing();
  pollUsbRx();
}

Gateway gateway; // wywołanie konstruktora

void setup() { gateway.begin(); }

void loop() { gateway.loop(); }
