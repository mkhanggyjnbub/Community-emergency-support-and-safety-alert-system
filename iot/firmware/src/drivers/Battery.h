#pragma once
#include <stdint.h>

namespace Battery {
using LevelSink = void (*)(uint8_t);
void begin(LevelSink sink);
void reportInitial();
void update();
}
