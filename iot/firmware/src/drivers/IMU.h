#pragma once

namespace IMU {
constexpr int AXES = 3;
bool begin();
bool readAcceleration(float (&xyz)[AXES]);
}
