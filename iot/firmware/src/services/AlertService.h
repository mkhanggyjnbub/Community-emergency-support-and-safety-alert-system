#pragma once
#include <stdint.h>

namespace AlertService {
void begin();
bool isPending();
bool start(uint8_t pulseCount);
void cancel();
bool takeCompleted();
}
