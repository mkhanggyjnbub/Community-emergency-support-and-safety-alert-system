#include "AlertService.h"
#include <Arduino.h>
#include <driver/gpio.h>
#include <esp_timer.h>
#include "../config.h"
#include "../drivers/Motor.h"

namespace AlertService {
using namespace config;

struct ActivationPulsePattern {
  static constexpr bool complete(uint64_t elapsedUs, uint8_t pulseCount = VIBRATION_PULSES) {
    return elapsedUs >= (pulseCount - 1) * (VIBRATION_ON_US + VIBRATION_GAP_US) + VIBRATION_ON_US;
  }
  static constexpr bool motorOn(uint64_t elapsedUs, uint8_t pulseCount = VIBRATION_PULSES) {
    return !complete(elapsedUs, pulseCount) && elapsedUs % (VIBRATION_ON_US + VIBRATION_GAP_US) < VIBRATION_ON_US;
  }
};
// Three 100 ms pulses with two complete 1 s gaps: total 2.3 seconds.
static_assert(ActivationPulsePattern::motorOn(0) && ActivationPulsePattern::motorOn(99999) &&
              !ActivationPulsePattern::motorOn(100000) && !ActivationPulsePattern::motorOn(1099999) &&
              ActivationPulsePattern::motorOn(1100000) && ActivationPulsePattern::motorOn(1199999) &&
              !ActivationPulsePattern::motorOn(1200000) && !ActivationPulsePattern::motorOn(2199999) &&
              ActivationPulsePattern::motorOn(2200000) && ActivationPulsePattern::motorOn(2299999) &&
              !ActivationPulsePattern::motorOn(2300000), "Expected three 100 ms pulses with 1 s gaps");
static_assert(!ActivationPulsePattern::complete(2299999) && ActivationPulsePattern::complete(2300000),
              "ACTIVE must wait until all three motor pulses finish");

// Fall feedback must continue past the third pulse and finish after the tenth.
static_assert(ActivationPulsePattern::motorOn(3300000, FALL_VIBRATION_PULSES) &&
              ActivationPulsePattern::motorOn(9900000, FALL_VIBRATION_PULSES) &&
              ActivationPulsePattern::motorOn(9999999, FALL_VIBRATION_PULSES) &&
              !ActivationPulsePattern::motorOn(10000000, FALL_VIBRATION_PULSES),
              "Expected ten 100 ms pulses with 1 s gaps for falls");
static_assert(!ActivationPulsePattern::complete(9999999, FALL_VIBRATION_PULSES) &&
              ActivationPulsePattern::complete(10000000, FALL_VIBRATION_PULSES),
              "Fall ACTIVE must wait until all ten motor pulses finish");

namespace {
Motor motor;
esp_timer_handle_t activationTimer = nullptr;
portMUX_TYPE activationMux = portMUX_INITIALIZER_UNLOCKED;
bool activationPending = false;
bool activationFeedbackDone = false;
int64_t activationStartedUs = 0;
uint8_t activationPulseCount = VIBRATION_PULSES;

}

bool isPending() {
  portENTER_CRITICAL(&activationMux);
  const bool pending = activationPending;
  portEXIT_CRITICAL(&activationMux);
  return pending;
}

namespace {
void onActivationTimer(void*) {
  // Timer task handles motor edges even while the loop runs model inference.
  // BLE notifications remain on the loop task, after the last motor pulse.
  portENTER_CRITICAL(&activationMux);
  if (activationPending && !activationFeedbackDone) {
    const uint64_t elapsed = esp_timer_get_time() - activationStartedUs;
    gpio_set_level(static_cast<gpio_num_t>(MOTOR_PIN), ActivationPulsePattern::motorOn(elapsed, activationPulseCount));
    activationFeedbackDone = ActivationPulsePattern::complete(elapsed, activationPulseCount);
  }
  portEXIT_CRITICAL(&activationMux);
}

void stopActivationTimer() {
  if (activationTimer == nullptr) return;
  const esp_err_t result = esp_timer_stop(activationTimer);
  if (result != ESP_OK && result != ESP_ERR_INVALID_STATE) {
    Serial.printf("Khong dung duoc timer rung: %d\n", static_cast<int>(result));
  }
}

}

void cancel() {
  stopActivationTimer();
  portENTER_CRITICAL(&activationMux);
  activationPending = false;
  activationFeedbackDone = false;
  gpio_set_level(static_cast<gpio_num_t>(MOTOR_PIN), LOW);
  portEXIT_CRITICAL(&activationMux);
}

bool start(uint8_t pulseCount) {
  if (activationTimer == nullptr) {
    Serial.println("Khong the kich hoat: timer rung chua san sang.");
    return false;
  }
  stopActivationTimer();
  portENTER_CRITICAL(&activationMux);
  activationPending = true;
  activationFeedbackDone = false;
  activationPulseCount = pulseCount;
  activationStartedUs = esp_timer_get_time();
  gpio_set_level(static_cast<gpio_num_t>(MOTOR_PIN), HIGH);
  portEXIT_CRITICAL(&activationMux);
  const esp_err_t result = esp_timer_start_periodic(activationTimer, VIBRATION_STEP_US);
  if (result != ESP_OK) {
    cancel();
    Serial.printf("Khong bat duoc timer rung: %d\n", static_cast<int>(result));
    return false;
  }
  Serial.printf("Rung %u nhip 100 ms, nghi 1 giay giua cac nhip, sau do gui ACTIVE.\n",
                static_cast<unsigned int>(pulseCount));
  return true;
}

bool takeCompleted() {
  portENTER_CRITICAL(&activationMux);
  const bool done = activationPending && activationFeedbackDone;
  if (done) {
    activationPending = false;
    activationFeedbackDone = false;
  }
  portEXIT_CRITICAL(&activationMux);
  if (done) stopActivationTimer();
  return done;
}

void begin() {
  motor.begin(MOTOR_PIN, true);
  esp_timer_create_args_t timerArgs{};
  timerArgs.callback = onActivationTimer;
  timerArgs.dispatch_method = ESP_TIMER_TASK;
  timerArgs.name = "sos-vibration";
  timerArgs.skip_unhandled_events = true;
  const esp_err_t timerResult = esp_timer_create(&timerArgs, &activationTimer);
  if (timerResult != ESP_OK) {
    Serial.printf("Khong tao duoc timer rung: %d\n", static_cast<int>(timerResult));
  }
}
}
