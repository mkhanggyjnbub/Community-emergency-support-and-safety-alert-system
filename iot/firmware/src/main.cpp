#include <Arduino.h>
#include "services/DeviceService.h"

void setup() {
    DeviceService::begin();
}

void loop() {
    DeviceService::update();
    delay(1); // Yield to the ESP32 scheduler.
}
