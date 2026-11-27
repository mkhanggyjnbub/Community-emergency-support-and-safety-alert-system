#include <NimBLEDevice.h>

#define DEVICE_NAME "ESP32-SUPER-MINI"
#define SERVICE_UUID "4fafc201-1fb5-459e-8fcc-c5c9c331914b"
#define CHARACTERISTIC_UUID "4fafc202-1fb5-459e-8fcc-c5c9c331914b"

// External button between GPIO1 and GND, matching the last shared screenshot.
// Use 0 instead only if the board's BOOT button is wired to GPIO0.
#define TRIGGER_PIN 1

// Preserved from the original sketch. Set to -1 to disable LED control.
// Check the board pinout: an addressable RGB LED needs its own driver.
#define LED_PIN 8

NimBLECharacteristic* signalCharacteristic = nullptr;
bool activated = false;
bool lastRawButtonState = HIGH;
bool stableButtonState = HIGH;
unsigned long lastButtonChange = 0;
constexpr unsigned long DEBOUNCE_MS = 60;
String serialCommand;

// This is the device's requested state, not an acknowledgement from the app.
void sendSignal(bool state) {
  activated = state;
  if (LED_PIN >= 0) {
    digitalWrite(LED_PIN, activated ? LOW : HIGH);
  }

  const char* value = activated ? "ACTIVE" : "RESET";
  if (signalCharacteristic != nullptr) {
    signalCharacteristic->setValue(value);
    signalCharacteristic->notify();
  }
  Serial.print("BLE signal: ");
  Serial.println(value);
}

void processCommand(String command) {
  command.trim();
  command.toUpperCase();
  if (command == "TRIGGER" || command == "ACTIVE" || command == "1") {
    sendSignal(true);
  } else if (command == "RESET" || command == "0") {
    sendSignal(false);
  } else if (command == "TOGGLE") {
    sendSignal(!activated);
  }
}

class CommandCallback : public NimBLECharacteristicCallbacks {
  void onWrite(NimBLECharacteristic* characteristic,
               NimBLEConnInfo& connInfo) override {
    processCommand(String(characteristic->getValue().c_str()));
  }
};

class ServerCallback : public NimBLEServerCallbacks {
  void onConnect(NimBLEServer* server, NimBLEConnInfo& connInfo) override {
    Serial.println("Phone connected");
  }

  void onDisconnect(NimBLEServer* server, NimBLEConnInfo& connInfo,
                    int reason) override {
    Serial.println("Phone disconnected; advertising again");
    NimBLEDevice::startAdvertising();
  }
};

void setup() {
  Serial.begin(115200);
  pinMode(TRIGGER_PIN, INPUT_PULLUP);
  if (LED_PIN >= 0) {
    pinMode(LED_PIN, OUTPUT);
    digitalWrite(LED_PIN, HIGH);
  }

  NimBLEDevice::init(DEVICE_NAME);
  NimBLEServer* server = NimBLEDevice::createServer();
  server->setCallbacks(new ServerCallback());

  NimBLEService* service = server->createService(SERVICE_UUID);
  signalCharacteristic = service->createCharacteristic(
      CHARACTERISTIC_UUID,
      NIMBLE_PROPERTY::READ | NIMBLE_PROPERTY::WRITE | NIMBLE_PROPERTY::NOTIFY);
  signalCharacteristic->setCallbacks(new CommandCallback());
  signalCharacteristic->setValue("RESET");
  service->start();

  NimBLEAdvertising* advertising = NimBLEDevice::getAdvertising();
  // Keep the original advertising layout: the app scans without a UUID filter.
  advertising->setName(DEVICE_NAME);
  advertising->enableScanResponse(true);
  advertising->start();

  Serial.println("ESP32-SUPER-MINI ready");
  Serial.println("Button: GPIO1 -> GND. Each press toggles ACTIVE / RESET.");
  Serial.println("Serial commands: TRIGGER, RESET, TOGGLE (newline ending).");
}

void loop() {
  // Read commands without blocking the physical button while waiting for newline.
  while (Serial.available()) {
    const char character = static_cast<char>(Serial.read());
    if (character == '\n') {
      processCommand(serialCommand);
      serialCommand = "";
    } else if (character != '\r') {
      if (serialCommand.length() < 64) {
        serialCommand += character;
      } else {
        serialCommand = "";
      }
    }
  }

  const bool rawState = digitalRead(TRIGGER_PIN);
  if (rawState != lastRawButtonState) {
    lastRawButtonState = rawState;
    lastButtonChange = millis();
  }

  if (millis() - lastButtonChange >= DEBOUNCE_MS &&
      rawState != stableButtonState) {
    stableButtonState = rawState;
    if (stableButtonState == LOW) {
      sendSignal(!activated);
    }
  }

  delay(5);
}
