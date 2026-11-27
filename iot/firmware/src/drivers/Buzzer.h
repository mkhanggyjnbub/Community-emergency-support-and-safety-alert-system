#pragma once

// GPIO enable control for an active buzzer or a board-level buzzer driver.
class Buzzer {
public:
    void begin(int pin, bool activeHigh);
    void setEnabled(bool enabled);

private:
    int pin_ = -1;
    bool activeHigh_ = false;
};
