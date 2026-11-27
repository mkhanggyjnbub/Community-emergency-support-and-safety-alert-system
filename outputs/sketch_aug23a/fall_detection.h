#pragma once

#include <Arduino.h>
#include <Wire.h>
#include <cstring>
#include <khangkieuhoang-project-1_inferencing.h>

namespace FallDetection {

constexpr int kSdaPin = 4;
constexpr int kSclPin = 6;
constexpr uint8_t kWhoAmI = 0x0F;
constexpr uint8_t kCtrl1Xl = 0x10;
constexpr uint8_t kCtrl3C = 0x12;
constexpr uint8_t kOutXL = 0x28;
constexpr float kMs2PerLsb = 0.000061f * 9.80665f; // ±2 g
constexpr size_t kAxes = EI_CLASSIFIER_RAW_SAMPLES_PER_FRAME;
constexpr size_t kWindowSamples = EI_CLASSIFIER_RAW_SAMPLE_COUNT;
constexpr size_t kStrideSamples = 10; // Chạy mô hình mỗi 500 ms sau cửa sổ đầu.
constexpr uint32_t kIntervalMs = EI_CLASSIFIER_INTERVAL_MS;
constexpr float kThreshold = EI_CLASSIFIER_THRESHOLD;
static_assert(EI_CLASSIFIER_SENSOR == EI_CLASSIFIER_SENSOR_ACCELEROMETER &&
              kAxes == 3 && kWindowSamples >= kStrideSamples,
              "Expected an XYZ accelerometer model");

static uint8_t address = 0;
static uint32_t lastSampleMs = 0;
static size_t sampleCount = 0;
static bool fallInProgress = false;
static float samples[EI_CLASSIFIER_DSP_INPUT_FRAME_SIZE];

inline bool readRegisters(uint8_t device, uint8_t reg, uint8_t* bytes, size_t count) {
  Wire.beginTransmission(device);
  Wire.write(reg);
  if (Wire.endTransmission(false) != 0 || Wire.requestFrom(device, count) != count) {
    return false;
  }
  for (size_t i = 0; i < count; ++i) {
    bytes[i] = Wire.read();
  }
  return true;
}

inline bool writeRegister(uint8_t device, uint8_t reg, uint8_t value) {
  Wire.beginTransmission(device);
  Wire.write(reg);
  Wire.write(value);
  return Wire.endTransmission() == 0;
}

inline void begin() {
  if (Wire.begin(kSdaPin, kSclPin, 100000)) {
    Wire.setTimeOut(10);
    const uint8_t addresses[] = {0x6A, 0x6B};
    for (uint8_t device : addresses) {
      uint8_t id = 0;
      if (!readRegisters(device, kWhoAmI, &id, 1) || (id != 0x69 && id != 0x6A)) {
        continue;
      }
      // BDU + tự tăng địa chỉ. Gia tốc ở 104 Hz, thang ±2 g.
      if (writeRegister(device, kCtrl3C, 0x44) && writeRegister(device, kCtrl1Xl, 0x40)) {
        address = device;
        lastSampleMs = millis();
        Serial.printf("LSM6DS3 OK: SDA=%d SCL=%d I2C=0x%02X\n", kSdaPin, kSclPin, address);
        return;
      }
    }
  }
  Serial.println("Khong khoi tao duoc LSM6DS3. Nut nhan va BLE van hoat dong.");
}

inline bool update() {
  const uint32_t now = millis();
  const uint32_t elapsed = now - lastSampleMs;
  if (address == 0 || elapsed < kIntervalMs) {
    return false;
  }
  if (elapsed > kIntervalMs + 10) {
    // Bỏ cửa sổ bị gián đoạn thay vì lấy nhiều mẫu cùng lúc.
    sampleCount = 0;
    lastSampleMs = now;
  } else {
    lastSampleMs += kIntervalMs;
  }

  uint8_t raw[2 * kAxes];
  if (!readRegisters(address, kOutXL, raw, sizeof(raw))) {
    sampleCount = 0;
    return false;
  }
  for (size_t axis = 0; axis < kAxes; ++axis) {
    const size_t offset = 2 * axis;
    const int16_t counts = static_cast<int16_t>(raw[offset] | (raw[offset + 1] << 8));
    samples[sampleCount * kAxes + axis] = counts * kMs2PerLsb;
  }
  if (++sampleCount < kWindowSamples) {
    return false;
  }

  signal_t signal{};
  ei_impulse_result_t result{};
  EI_IMPULSE_ERROR status = EI_IMPULSE_ERROR_SHAPES_DONT_MATCH;
  if (numpy::signal_from_buffer(samples, EI_CLASSIFIER_DSP_INPUT_FRAME_SIZE, &signal) == 0) {
    status = run_classifier(&signal, &result, false);
  }
  sampleCount = kWindowSamples - kStrideSamples;
  std::memmove(samples, samples + kStrideSamples * kAxes,
               sampleCount * kAxes * sizeof(samples[0]));
  if (status != EI_IMPULSE_OK) {
    Serial.printf("Edge Impulse error: %d\n", static_cast<int>(status));
    return false;
  }

  float fall = 0.0f;
  float normal = 0.0f;
  for (const auto& classification : result.classification) {
    if (std::strcmp(classification.label, "fall") == 0) {
      fall = classification.value;
    } else if (std::strcmp(classification.label, "normal") == 0) {
      normal = classification.value;
    }
  }
  Serial.printf("Edge Impulse: fall=%.2f normal=%.2f\n", fall, normal);
  if (normal >= kThreshold) {
    fallInProgress = false;
  }
  if (fall < kThreshold || fallInProgress) {
    return false;
  }
  fallInProgress = true;
  return true;
}

} // namespace FallDetection
