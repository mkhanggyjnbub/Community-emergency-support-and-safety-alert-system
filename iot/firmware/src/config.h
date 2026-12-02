#pragma once
#include <stdint.h>

namespace config {
constexpr char DEVICE_NAME[] = "ESP32-SUPER-MINI";
constexpr char SERVICE_UUID[] = "4fafc201-1fb5-459e-8fcc-c5c9c331914b";
constexpr char CHARACTERISTIC_UUID[] = "4fafc202-1fb5-459e-8fcc-c5c9c331914b";
constexpr int TRIGGER_PIN = 1;
constexpr int MOTOR_PIN = 8;
constexpr int BATTERY_PIN = 9;
constexpr int IMU_SDA_PIN = 4;
constexpr int IMU_SCL_PIN = 6;
constexpr float BATTERY_R1 = 100000.0f;
constexpr float BATTERY_R2 = 100000.0f;
constexpr float BATTERY_CALIBRATION = 1.0f;
constexpr uint32_t BUTTON_DEBOUNCE_MS = 60;
constexpr uint32_t SERIAL_BAUD = 115200;
constexpr uint32_t STARTUP_SETTLE_MS = 2000;
constexpr uint32_t PAIRING_WINDOW_MS = 60000;
constexpr uint64_t VIBRATION_STEP_US = 100000; // Timer tick: 100 ms.
constexpr uint64_t VIBRATION_ON_US = 100000;
constexpr uint64_t VIBRATION_GAP_US = 1000000; // One full second between pulses.
constexpr uint8_t VIBRATION_PULSES = 3;
constexpr uint8_t FALL_VIBRATION_PULSES = 10;
constexpr uint32_t BATTERY_SAMPLE_INTERVAL_MS = 5;
constexpr uint32_t BATTERY_REPORT_INTERVAL_MS = 5000;
constexpr uint8_t BATTERY_SAMPLE_COUNT = 30;
static_assert(TRIGGER_PIN != MOTOR_PIN && TRIGGER_PIN != BATTERY_PIN &&
              MOTOR_PIN != BATTERY_PIN, "GPIO functions must not overlap");
}
