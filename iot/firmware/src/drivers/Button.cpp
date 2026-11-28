#include "Button.h"
#include <Arduino.h>
#include "../config.h"

void Button::begin(int pin, uint8_t inputMode, bool activeHigh, uint32_t now) {
    pin_ = pin;
    activeHigh_ = activeHigh;
    pinMode(pin_, inputMode);
    stablePressed_ = false;
    rawPressed_ = (digitalRead(pin_) == HIGH) == activeHigh_;
    waitForRelease_ = rawPressed_; // A boot-time pairing gesture is not an SOS press.
    changedAt_ = now;
}

void Button::update(uint32_t now) {
    if (pin_ < 0) return;

    const bool pressed = (digitalRead(pin_) == HIGH) == activeHigh_;
    if (pressed != rawPressed_) {
        rawPressed_ = pressed;
        changedAt_ = now;
    }
    if (now - changedAt_ >= config::BUTTON_DEBOUNCE_MS) {
        if (!rawPressed_) waitForRelease_ = false;
        stablePressed_ = rawPressed_ && !waitForRelease_;
    }
}

bool Button::isPressed() const {
    return stablePressed_;
}
