#include "Battery.h"
#include <Arduino.h>
#include <math.h>
#include "../config.h"

namespace Battery {
using namespace config;
namespace {
LevelSink levelSink = nullptr;
uint32_t lastBatterySampleMs = 0;
uint32_t lastBatteryReportMs = 0;
uint32_t batteryMillivoltSum = 0;
uint8_t batterySamples = 0;
bool batterySampling = true;

int getBatteryPercentage(float voltage) {
  const float volts[] = {3.30f, 3.50f, 3.60f, 3.70f, 3.80f,
                         3.90f, 4.00f, 4.10f, 4.20f};
  const int percents[] = {0, 5, 10, 20, 40, 60, 80, 90, 100};
  if (voltage <= volts[0]) return 0;
  if (voltage >= volts[8]) return 100;
  for (int i = 0; i < 8; ++i) {
    if (voltage < volts[i + 1]) {
      const float ratio = (voltage - volts[i]) / (volts[i + 1] - volts[i]);
      return static_cast<int>(roundf(percents[i] + ratio * (percents[i + 1] - percents[i])));
    }
  }
  return 0;
}

void publishBattery(float voltage) {
  if (!isfinite(voltage) || voltage < 2.5f || voltage > 4.4f) {
    Serial.printf("Battery: %.3f V | KIEM TRA PIN VA DAY NOI\n", voltage);
    return; // Do not publish a misleading percentage for an invalid ADC reading.
  }
  const uint8_t percent = static_cast<uint8_t>(getBatteryPercentage(voltage));
  Serial.printf("Battery: %.3f V | %u%% | %s\n", voltage, percent,
                percent <= 10 ? "PIN RAT YEU" : percent <= 20 ? "PIN YEU" : "NORMAL");
  if (levelSink != nullptr) levelSink(percent);
}

}

void update() {
  const uint32_t now = millis();
  if (!batterySampling) {
    if (now - lastBatteryReportMs < BATTERY_REPORT_INTERVAL_MS) return;
    batterySampling = true;
    batterySamples = 0;
    batteryMillivoltSum = 0;
  }
  if (now - lastBatterySampleMs < BATTERY_SAMPLE_INTERVAL_MS) return;
  lastBatterySampleMs = now;
  // One ADC sample per loop; no 30-sample delay that would interrupt the IMU.
  batteryMillivoltSum += analogReadMilliVolts(BATTERY_PIN);
  if (++batterySamples < BATTERY_SAMPLE_COUNT) return;
  const float adcVoltage = batteryMillivoltSum / (BATTERY_SAMPLE_COUNT * 1000.0f);
  publishBattery(adcVoltage * (BATTERY_R1 + BATTERY_R2) / BATTERY_R2 * BATTERY_CALIBRATION);
  batterySampling = false;
  lastBatteryReportMs = now;
}

void begin(LevelSink sink) {
  levelSink = sink;
  pinMode(BATTERY_PIN, INPUT);
  analogReadResolution(12);
  // The first read registers the pin with the ADC peripheral manager.
  analogRead(BATTERY_PIN);
  analogSetPinAttenuation(BATTERY_PIN, ADC_11db);
}

void reportInitial() {
  const float adcVoltage = analogReadMilliVolts(BATTERY_PIN) / 1000.0f;
  publishBattery(adcVoltage * (BATTERY_R1 + BATTERY_R2) / BATTERY_R2 * BATTERY_CALIBRATION);
}
}
