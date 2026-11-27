#pragma once
#include <stdint.h>

namespace Connection {
enum class Command : uint8_t { None, Activate, Reset, SyncActive, SyncReset };
Command parseCommand(const char* input);
void begin(void (*reportInitialBattery)(), bool pairingRequested);
Command takeCommand();
void publishSos(bool active, bool notify = true);
void publishBattery(uint8_t percent);
}
