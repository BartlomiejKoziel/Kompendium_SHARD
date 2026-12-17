#include "CommandManager.h"

// implementacja registerCommand
bool CommandManager::registerCommand(const String &name,
                                     CommandHandler handler) {

  if (_commandCount >= MAX_COMMANDS) {
    Serial.println("[CMD] Błąd: Przekroczono maksymalną liczbę komend!");
    return false;
  }

  _commands[_commandCount].name = name;
  _commands[_commandCount].handler = handler;
  _commandCount++;
  return true;
}

bool CommandManager::executeCommand(const String &rawCommand) {
  String trimmed = rawCommand;
  trimmed.trim();
  if (trimmed.length() == 0) {
    return false;
  }
  String cmdName = trimmed; // nazwa komendy
  String cmdArgs = "";      // wartosć przekazywana do callback

  int colonIndex = trimmed.indexOf(':'); // separacja tekstu i przycinanie
  if (colonIndex != -1) {
    cmdName = trimmed.substring(0, colonIndex);
    cmdArgs = trimmed.substring(colonIndex + 1);
    cmdName.trim();
    cmdArgs.trim();
  }

  for (int i = 0; i < _commandCount; i++) {
    if (_commands[i].name == cmdName) { // znajdujemy odpowiadającą komendę

      if (_commands[i].handler) {
        _commands[i].handler(cmdArgs); // uruchamia odpowiednią funkcję i
                                       // przekazuje jej argumenty
        return true;
      }
    }
  }

  Serial.printf("[CMD] Ostrzeżenie: Nieznana komenda '%s'\n", cmdName.c_str());
  return false;
}