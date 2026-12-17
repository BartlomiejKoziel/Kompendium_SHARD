#pragma once
#include "Arduino.h"
#include <functional>

typedef std::function<void(const String &args)>
    CommandHandler; // definicja funkcji callback dla komendy - odpowiednik
                    // Action

struct CommandEntry { // definicja jak ma wyglądać komenda
  String name;
  CommandHandler handler;
};

class CommandManager {
private:
  static const int MAX_COMMANDS =
      10; // maksymalna ilośc komend - tablica żeby nie było problemów ze stertą
  CommandEntry _commands[MAX_COMMANDS]; // stworzenie slotów na komendy
  int _commandCount = 0;

public:
  CommandManager() = default; // konstruktor

  bool
  registerCommand(const String &name,
                  CommandHandler handler); // rejestruje nową komendę w systemie
                                           // i przypisuje jej funkcję callback

  bool executeCommand(
      const String &rawCommand); // wykonuje funkcję przypisaną do komendy

  int getCommandCount() const { return _commandCount; } // getter ilości komend
};
