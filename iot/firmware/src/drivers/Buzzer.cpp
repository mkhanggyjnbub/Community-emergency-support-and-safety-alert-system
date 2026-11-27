#include "Buzzer.h"
#include <Arduino.h>

void Buzzer::begin(int pin, bool activeHigh) {
    pin_ = pin;
    activeHigh_ = activeHigh;
    pinMode(pin_, OUTPUT);
    setEnabled(false);
}

void Buzzer::setEnabled(bool enabled) {
    if (pin_ >= 0) {
        digitalWrite(pin_, enabled == activeHigh_ ? HIGH : LOW);
    }
}
