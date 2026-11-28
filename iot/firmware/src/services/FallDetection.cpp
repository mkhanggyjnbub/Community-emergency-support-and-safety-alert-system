#include "FallDetection.h"
#include <Arduino.h>
#include <cstring>
#include <khangkieuhoang-project-1_inferencing.h>
#include "../drivers/IMU.h"

namespace FallDetection {
namespace {
bool ready = false;
constexpr size_t kAxes = EI_CLASSIFIER_RAW_SAMPLES_PER_FRAME;
constexpr size_t kWindowSamples = EI_CLASSIFIER_RAW_SAMPLE_COUNT;
constexpr size_t kStrideSamples = 10; // Chạy mô hình mỗi 500 ms sau cửa sổ đầu.
constexpr uint32_t kIntervalMs = EI_CLASSIFIER_INTERVAL_MS;
constexpr float kThreshold = EI_CLASSIFIER_THRESHOLD;
static_assert(EI_CLASSIFIER_SENSOR == EI_CLASSIFIER_SENSOR_ACCELEROMETER &&
              kAxes == IMU::AXES && kWindowSamples >= kStrideSamples,
              "Expected an XYZ accelerometer model");
uint32_t lastSampleMs = 0;
size_t sampleCount = 0;
bool fallInProgress = false;
float samples[EI_CLASSIFIER_DSP_INPUT_FRAME_SIZE];
}

void begin() {
    ready = IMU::begin();
    lastSampleMs = millis();
}

bool update() {
  const uint32_t now = millis();
  const uint32_t elapsed = now - lastSampleMs;
  if (!ready || elapsed < kIntervalMs) {
    return false;
  }
  if (elapsed > kIntervalMs + 10) {
    // Bỏ cửa sổ bị gián đoạn thay vì lấy nhiều mẫu cùng lúc.
    sampleCount = 0;
    lastSampleMs = now;
  } else {
    lastSampleMs += kIntervalMs;
  }

  float xyz[IMU::AXES];
  if (!IMU::readAcceleration(xyz)) {
    sampleCount = 0;
    return false;
  }
  std::memcpy(samples + sampleCount * kAxes, xyz, sizeof(xyz));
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
}
