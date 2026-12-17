#pragma once
#include "Arduino.h"

class ITransmissionStrategy { // interfejs strategii
public:
  virtual bool shouldRetry(int attempt, unsigned long lastErrorTime) = 0;

  virtual unsigned long getNextDelay(int attempt) = 0;

  virtual ~ITransmissionStrategy() = default;
};

class StatusRetryStrategy : public ITransmissionStrategy {
public:
  bool shouldRetry(int attempt, unsigned long lastErrorTime) override {
    (void)attempt;
    (void)lastErrorTime;
    return false;
  }

  unsigned long getNextDelay(int attempt) override {
    (void)attempt;
    return 50;
  }
};

class CriticalRetryStrategy : public ITransmissionStrategy {
public:
  bool shouldRetry(int attempt, unsigned long lastErrorTime) override {
    (void)lastErrorTime;
    return (attempt < 5);
  }

  unsigned long getNextDelay(int attempt) override {
    (void)attempt;
    return 50;
  }
};
