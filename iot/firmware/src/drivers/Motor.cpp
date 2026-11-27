#include "Motor.h"
#include <Arduino.h>

void Motor::begin(int pin, bool activeHigh) {
    pin_ = pin;
    activeHigh_ = activeHigh;
    pinMode(pin_, OUTPUT);
    setRunning(false);
}

void Motor::setRunning(bool running) {
    if (pin_ >= 0) {
        digitalWrite(pin_, running == activeHigh_ ? HIGH : LOW);
    }
}
