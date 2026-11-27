#pragma once

#include <stdint.h>

class Button {
public:
    void begin(int pin, uint8_t inputMode, bool activeHigh, uint32_t now);
    void update(uint32_t now);
    bool isPressed() const;

private:
    int pin_ = -1;
    bool activeHigh_ = false;
    bool stablePressed_ = false;
    
    bool rawPressed_ = false;
    bool waitForRelease_ = false;
    uint32_t changedAt_ = 0;
};
