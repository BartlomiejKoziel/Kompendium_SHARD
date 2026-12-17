#include "ShardModule.h"

ShardModule::ShardModule(const char* moduleId, const uint8_t* gatewayMac)
    : _moduleId(moduleId),
      _state(ModuleState::LOBBY),
      _comms(moduleId, _cmdMgr, gatewayMac),
      _lastActivityTime(0),
      _lastTelemetryTime(0),
      _solvedTime(0) {
}

void ShardModule::begin() {
    Serial.printf("[SHARD] Inicjalizacja modułu '%s'...\n", _moduleId);

    _cmdMgr.registerCommand("START", [this](const String& args) {
        
        if (_state != ModuleState::PLAYING) {
            _state = ModuleState::PLAYING;
            onEnterPlaying();
        }
        recordActivity();
        _comms.sendEvent("ACK:START");
        Serial.println("[SHARD] Gra wystartowała (Stan: PLAYING) - wysłano ACK:START");
    });

    _cmdMgr.registerCommand("RESET", [this](const String& args) {
        _state = ModuleState::LOBBY;
        onReset(); 
        recordActivity();
        _comms.sendEvent("ACK:RESET");
        Serial.println("[SHARD] Zresetowano moduł do stanu LOBBY - wysłano ACK:RESET");
    });

    _cmdMgr.registerCommand("SOLVE", [this](const String& args) {
        _state = ModuleState::SOLVED;
        _solvedTime = millis(); 
        onEnterSolved();
        recordActivity();
        _comms.sendEvent("ACK:SOLVE");
        Serial.println("[SHARD] Przywrócono stan SOLVED z centrali - wysłano ACK:SOLVE");
    });

    _cmdMgr.registerCommand("DISCOVERY", [this](const String& args) {
        _comms.sendEvent("ONLINE");
        Serial.println("[SHARD] Odebrano DISCOVERY - wysłano ONLINE");
    });

    _cmdMgr.registerCommand("PING", [this](const String& args) {
        _comms.sendEvent("PONG");
    });

    _comms.begin();

    onInit();

    _lastActivityTime = millis();
    _lastTelemetryTime = millis();

    _comms.sendEvent("BOOT");
}

void ShardModule::loop() {
    
    _comms.processIncomingCommands();

    switch (_state) {
        case ModuleState::LOBBY:
            onUpdateLobby();
            vTaskDelay(pdMS_TO_TICKS(30)); 
            break;
        case ModuleState::PLAYING:
            onUpdatePlaying();
            break;
        case ModuleState::SOLVED:
            onUpdateSolved();
            if (millis() - _solvedTime >= 12000) {
                _state = ModuleState::LOBBY;
                onReset();
                _comms.sendStatus("LOBBY");
                Serial.println("[SHARD] Auto-Reset po 12s: powrot do stanu LOBBY");
            }
            break;
    }

    if (_state != ModuleState::SOLVED && millis() - _lastTelemetryTime >= 15000) {
        String statusStr = (_state == ModuleState::PLAYING) ? "PLAYING" : "LOBBY";
        _comms.sendStatus(statusStr);
        _lastTelemetryTime = millis();
    }
}

void ShardModule::solve(const String& payload) {
    if (_state == ModuleState::PLAYING) {
        _state = ModuleState::SOLVED;
        _solvedTime = millis();
        onEnterSolved();
        Serial.printf("[SHARD] Zagadka ROZWIĄZANA! Wysyłanie zdarzenia: %s\n", payload.c_str());
        
        _comms.sendEvent(payload);
        _comms.sendStatus(payload);
        _lastTelemetryTime = millis();
    }
}

void ShardModule::sendEvent(const String& payload) {
    recordActivity();
    _comms.sendEvent(payload);
}

void ShardModule::recordActivity() {
    _lastActivityTime = millis();
}
