#include "DeviceService.h"
#include <Arduino.h>
#include "AlertService.h"
#include "FallDetection.h"
#include "../config.h"
#include "../drivers/Battery.h"
#include "../drivers/Button.h"
#include "../network/Connection.h"

namespace DeviceService {
namespace {
Button button;
bool activated = false;
bool buttonWasPressed = false;

void publishSos(bool active) {
    activated = active;
    Connection::publishSos(active);
}

void sendSignal(bool active, uint8_t pulseCount = config::VIBRATION_PULSES) {
    if (active) {
        if (!activated && !AlertService::isPending() && !AlertService::start(pulseCount)) {
            // Feedback failure must not prevent the emergency request.
            publishSos(true);
        }
    } else {
        AlertService::cancel();
        publishSos(false);
    }
}

void handleCommand(Connection::Command command) {
    if (command == Connection::Command::SyncActive || command == Connection::Command::SyncReset) {
        AlertService::cancel();
        activated = command == Connection::Command::SyncActive;
        Connection::publishSos(activated, false); // State acknowledgement must not echo a user command.
        return;
    }
    if (command != Connection::Command::None) {
        sendSignal(command == Connection::Command::Activate);
    }
}

void updateSerialCommands() {
  static char buffer[32];
  static uint8_t length = 0;
  static bool overflow = false;
  // Bounded work: an incomplete Serial command must not stop IMU sampling.
  for (uint8_t count = 0; count < sizeof(buffer) && Serial.available(); ++count) {
    const char character = static_cast<char>(Serial.read());
    if (character == '\r') continue;
    if (character == '\n') {
      if (!overflow) {
        buffer[length] = '\0';
        handleCommand(Connection::parseCommand(buffer));
      }
      length = 0;
      overflow = false;
    } else if (length < sizeof(buffer) - 1) {
      buffer[length++] = character;
    } else {
      overflow = true;
    }
  }
}
}

void begin() {
    Serial.begin(config::SERIAL_BAUD);
    AlertService::begin();
    Battery::begin(Connection::publishBattery);
    delay(config::STARTUP_SETTLE_MS);
    button.begin(config::TRIGGER_PIN, INPUT_PULLUP, false, millis());
    const bool pairingRequested = digitalRead(config::TRIGGER_PIN) == LOW;
    Serial.printf("Pairing: GPIO%d=%s at startup\n", config::TRIGGER_PIN,
                  pairingRequested ? "LOW (pressed)" : "HIGH (released)");
    FallDetection::begin();
    Connection::begin(Battery::reportInitial, pairingRequested);
}

void update() {
    handleCommand(Connection::takeCommand());
    updateSerialCommands();

    button.update(millis());
    const bool pressed = button.isPressed();
    if (pressed && !buttonWasPressed) {
        const bool pending = AlertService::isPending();
        const bool shouldActivate = !activated && !pending;
        const char* action = activated ? "RESET" : (pending ? "CANCEL" : "ACTIVATE");
        Serial.printf("SOS button pressed (GPIO%d): %s\n", config::TRIGGER_PIN, action);
        sendSignal(shouldActivate);
    }
    buttonWasPressed = pressed;

    if (FallDetection::update() && !activated) sendSignal(true, config::FALL_VIBRATION_PULSES);
    if (AlertService::takeCompleted()) publishSos(true);
    Battery::update();
}
}
