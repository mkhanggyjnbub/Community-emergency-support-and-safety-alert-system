#include <NimBLEDevice.h>
#include <atomic>
#include <math.h>
#include <esp_timer.h>
#include <driver/gpio.h>
#include "fall_detection.h"

#define DEVICE_NAME "ESP32-SUPER-MINI"

#define SERVICE_UUID "4fafc201-1fb5-459e-8fcc-c5c9c331914b"
#define CHARACTERISTIC_UUID "4fafc202-1fb5-459e-8fcc-c5c9c331914b"

// Nút nhấn nối giữa GPIO 1 và GND
#define TRIGGER_PIN 1

// GPIO8 -> R3 330 ohm -> B cua S8050: HIGH bat motor, LOW tat motor.
#define MOTOR_PIN 8
// Diem giua R1/R2 (100 kohm + 100 kohm), do dien ap pin sau cong tac.
#define BATTERY_PIN 9
#define R1 100000.0f
#define R2 100000.0f
#define CALIBRATION 1.0f

// LSM6DS3: SDA=GPIO4, SCL=GPIO6, configured in fall_detection.h.
static_assert(TRIGGER_PIN != MOTOR_PIN && TRIGGER_PIN != BATTERY_PIN &&
              MOTOR_PIN != BATTERY_PIN, "GPIO functions must not overlap");

NimBLECharacteristic* signalCharacteristic = nullptr;
NimBLECharacteristic* batteryCharacteristic = nullptr;

bool activated = false;
bool lastButtonState = HIGH;
bool lastRawButtonState = HIGH;
unsigned long lastChange = 0;
enum class BleCommand : uint8_t { None, Activate, Reset };
std::atomic<BleCommand> pendingBleCommand{BleCommand::None};

constexpr uint64_t VIBRATION_STEP_US = 100000; // Timer tick: 100 ms.
constexpr uint64_t VIBRATION_ON_US = 100000;
constexpr uint64_t VIBRATION_GAP_US = 1000000; // One full second between pulses.
constexpr uint8_t VIBRATION_PULSES = 3;
struct ActivationPulsePattern {
  static constexpr bool complete(uint64_t elapsedUs) {
    return elapsedUs >= (VIBRATION_PULSES - 1) * (VIBRATION_ON_US + VIBRATION_GAP_US) + VIBRATION_ON_US;
  }
  static constexpr bool motorOn(uint64_t elapsedUs) {
    return !complete(elapsedUs) && elapsedUs % (VIBRATION_ON_US + VIBRATION_GAP_US) < VIBRATION_ON_US;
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
esp_timer_handle_t activationTimer = nullptr;
portMUX_TYPE activationMux = portMUX_INITIALIZER_UNLOCKED;
bool activationPending = false;
bool activationFeedbackDone = false;
int64_t activationStartedUs = 0;

bool isActivationPending() {
  portENTER_CRITICAL(&activationMux);
  const bool pending = activationPending;
  portEXIT_CRITICAL(&activationMux);
  return pending;
}

void onActivationTimer(void*) {
  // Timer task handles motor edges even while the loop runs model inference.
  // BLE notifications remain on the loop task, after the last motor pulse.
  portENTER_CRITICAL(&activationMux);
  if (activationPending && !activationFeedbackDone) {
    const uint64_t elapsed = esp_timer_get_time() - activationStartedUs;
    gpio_set_level(static_cast<gpio_num_t>(MOTOR_PIN), ActivationPulsePattern::motorOn(elapsed));
    activationFeedbackDone = ActivationPulsePattern::complete(elapsed);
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

void cancelActivationFeedback() {
  stopActivationTimer();
  portENTER_CRITICAL(&activationMux);
  activationPending = false;
  activationFeedbackDone = false;
  gpio_set_level(static_cast<gpio_num_t>(MOTOR_PIN), LOW);
  portEXIT_CRITICAL(&activationMux);
}

void startActivationFeedback() {
  if (activationTimer == nullptr) {
    Serial.println("Khong the kich hoat: timer rung chua san sang.");
    return;
  }
  stopActivationTimer();
  portENTER_CRITICAL(&activationMux);
  activationPending = true;
  activationFeedbackDone = false;
  activationStartedUs = esp_timer_get_time();
  gpio_set_level(static_cast<gpio_num_t>(MOTOR_PIN), HIGH);
  portEXIT_CRITICAL(&activationMux);
  const esp_err_t result = esp_timer_start_periodic(activationTimer, VIBRATION_STEP_US);
  if (result != ESP_OK) {
    cancelActivationFeedback();
    Serial.printf("Khong bat duoc timer rung: %d\n", static_cast<int>(result));
    return;
  }
  Serial.println("Rung 3 nhip 100 ms, nghi 1 giay giua cac nhip, sau do gui ACTIVE.");
}

void finishActivationFeedback() {
  portENTER_CRITICAL(&activationMux);
  const bool done = activationPending && activationFeedbackDone;
  if (done) {
    activationPending = false;
    activationFeedbackDone = false;
  }
  portEXIT_CRITICAL(&activationMux);
  if (done) {
    stopActivationTimer();
    publishSosSignal(true);
  }
}

constexpr uint32_t BATTERY_SAMPLE_INTERVAL_MS = 5;
constexpr uint32_t BATTERY_REPORT_INTERVAL_MS = 5000;
constexpr uint8_t BATTERY_SAMPLE_COUNT = 30;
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
  if (batteryCharacteristic != nullptr) {
    batteryCharacteristic->setValue(&percent, sizeof(percent));
    batteryCharacteristic->notify();
  }
}

void updateBattery() {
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
  publishBattery(adcVoltage * (R1 + R2) / R2 * CALIBRATION);
  batterySampling = false;
  lastBatteryReportMs = now;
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
        String command(buffer);
        command.trim();
        command.toUpperCase();
        if (command == "TRIGGER" || command == "ACTIVE" || command == "1") sendSignal(true);
        else if (command == "RESET" || command == "0") sendSignal(false);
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


// ==================================================
// GỬI TRẠNG THÁI
// ==================================================

void publishSosSignal(bool state) {

  activated = state;

  if (signalCharacteristic == nullptr) {
    return;
  }

  if (activated) {

    signalCharacteristic->setValue("ACTIVE");

    Serial.println("Da gui ACTIVE");

  } else {

    signalCharacteristic->setValue("RESET");

    Serial.println("Da gui RESET");
  }

  signalCharacteristic->notify();
}

void sendSignal(bool state) {
  if (state) {
    if (!activated && !isActivationPending()) startActivationFeedback();
  } else {
    // A second button press or RESET cancels a pending activation immediately.
    cancelActivationFeedback();
    publishSosSignal(false);
  }
}


// ==================================================
// NHẬN LỆNH BLUETOOTH
// ==================================================

class CommandCallback :
  public NimBLECharacteristicCallbacks {

  void onWrite(
    NimBLECharacteristic* characteristic,
    NimBLEConnInfo& connInfo
  ) override {

    String command =
      characteristic->getValue().c_str();

    command.trim();
    command.toUpperCase();

    Serial.print("Nhan BLE: ");
    Serial.println(command);

    if (
      command == "TRIGGER" ||
      command == "ACTIVE" ||
      command == "1"
    ) {

      pendingBleCommand.store(BleCommand::Activate);

    } else if (
      command == "RESET" ||
      command == "0"
    ) {

      pendingBleCommand.store(BleCommand::Reset);
    }
  }
};


// ==================================================
// KẾT NỐI / NGẮT KẾT NỐI
// ==================================================

class ServerCallback :
  public NimBLEServerCallbacks {

  void onConnect(
    NimBLEServer* server,
    NimBLEConnInfo& connInfo
  ) override {

    Serial.println("Dien thoai DA KET NOI");
  }


  void onDisconnect(
    NimBLEServer* server,
    NimBLEConnInfo& connInfo,
    int reason
  ) override {

    Serial.println("Dien thoai DA NGAT KET NOI");

    // Quảng bá lại
    NimBLEDevice::startAdvertising();

    Serial.println("Dang quang ba lai...");
  }
};


// ==================================================
// SETUP
// ==================================================

void setup() {

  Serial.begin(115200);

  // Keep the motor off during startup, before the BLE/IMU initialization.
  digitalWrite(MOTOR_PIN, LOW);
  pinMode(MOTOR_PIN, OUTPUT);
  esp_timer_create_args_t timerArgs{};
  timerArgs.callback = onActivationTimer;
  timerArgs.dispatch_method = ESP_TIMER_TASK;
  timerArgs.name = "sos-vibration";
  timerArgs.skip_unhandled_events = true;
  const esp_err_t timerResult = esp_timer_create(&timerArgs, &activationTimer);
  if (timerResult != ESP_OK) {
    Serial.printf("Khong tao duoc timer rung: %d\n", static_cast<int>(timerResult));
  }
  pinMode(BATTERY_PIN, INPUT);
  analogReadResolution(12);
  analogSetPinAttenuation(BATTERY_PIN, ADC_11db);

  delay(2000);

  Serial.println();
  Serial.println("============================");
  Serial.println("BAT DAU ESP32-S3");
  Serial.println("============================");


  // -------------------------
  // GPIO
  // -------------------------

  pinMode(TRIGGER_PIN, INPUT_PULLUP);

  FallDetection::begin();


  // -------------------------
  // Khởi tạo Bluetooth BLE
  // -------------------------

  Serial.println("Dang khoi tao BLE...");

  NimBLEDevice::init(DEVICE_NAME);

  Serial.println("Khoi tao BLE OK");


  // -------------------------
  // Tạo BLE Server
  // -------------------------

  NimBLEServer* server =
    NimBLEDevice::createServer();

  server->setCallbacks(
    new ServerCallback()
  );


  // -------------------------
  // Tạo Service
  // -------------------------

  NimBLEService* service =
    server->createService(
      SERVICE_UUID
    );


  // -------------------------
  // Tạo Characteristic
  // -------------------------

  signalCharacteristic =
    service->createCharacteristic(

      CHARACTERISTIC_UUID,

      NIMBLE_PROPERTY::READ |
      NIMBLE_PROPERTY::WRITE |
      NIMBLE_PROPERTY::NOTIFY

    );


  signalCharacteristic->setCallbacks(
    new CommandCallback()
  );


  signalCharacteristic->setValue(
    "RESET"
  );


  // -------------------------
  // Start Service
  // -------------------------

  service->start();

  // Standard Battery Service, separate from the ACTIVE/RESET characteristic.
  NimBLEService* batteryService = server->createService(NimBLEUUID(static_cast<uint16_t>(0x180F)));
  batteryCharacteristic = batteryService->createCharacteristic(
      NimBLEUUID(static_cast<uint16_t>(0x2A19)), NIMBLE_PROPERTY::READ | NIMBLE_PROPERTY::NOTIFY);
  publishBattery(analogReadMilliVolts(BATTERY_PIN) / 1000.0f * (R1 + R2) / R2 * CALIBRATION);
  batteryService->start();


  // ==================================================
  // ADVERTISING
  // ==================================================

  NimBLEAdvertising* advertising =
    NimBLEDevice::getAdvertising();


  /*
     QUAN TRỌNG:

     Không addServiceUUID() ở đây.

     Mục đích là dành đủ chỗ trong
     advertising packet để tên
     ESP32-SUPER-MINI hiện trên điện thoại.
  */


  advertising->setName(
    DEVICE_NAME
  );


  advertising->enableScanResponse(
    true
  );


  advertising->start();


  // -------------------------
  // Thông báo
  // -------------------------

  Serial.println();
  Serial.println("============================");
  Serial.println("BLE DANG QUANG BA");
  Serial.println("Ten: ESP32-SUPER-MINI");
  Serial.println("============================");

  Serial.println();
  Serial.println("Lenh Serial:");

  Serial.println("TRIGGER -> BAT");
  Serial.println("RESET   -> TAT");

  Serial.println();
}


// ==================================================
// LOOP
// ==================================================

void loop() {
  // Xử lý lệnh BLE cùng luồng với nút nhấn và kết quả mô hình.
  const BleCommand command = pendingBleCommand.exchange(BleCommand::None);
  if (command != BleCommand::None) {
    sendSignal(command == BleCommand::Activate);
  }

  // ==================================================
  // LỆNH TỪ SERIAL MONITOR
  // ==================================================

  updateSerialCommands();


  // ==================================================
  // NÚT NHẤN GPIO 1
  // ==================================================

  bool buttonState =
    digitalRead(TRIGGER_PIN);


  if (buttonState != lastRawButtonState) {
    lastRawButtonState = buttonState;
    lastChange = millis();
  }

  if (buttonState != lastButtonState && millis() - lastChange >= 60) {

    lastButtonState =
      buttonState;


    if (buttonState == LOW) {

      Serial.println(
        "GPIO 1 pressed - toggle!"
      );

      // Mỗi lần nhấn sẽ đảo trạng thái:
      // đang tắt -> bật, đang bật -> tắt
      sendSignal(!(activated || isActivationPending()));
    }
  }


  if (FallDetection::update() && !activated) {
    sendSignal(true);
  }

  finishActivationFeedback();

  updateBattery();

  delay(1);
}
