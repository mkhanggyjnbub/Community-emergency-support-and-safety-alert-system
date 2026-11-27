#pragma once

class Motor {
public:
    void begin(int pin, bool activeHigh);
    void setRunning(bool running);

private:
    int pin_ = -1;
    bool activeHigh_ = false;
};
