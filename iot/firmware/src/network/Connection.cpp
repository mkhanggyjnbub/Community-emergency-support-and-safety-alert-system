#include "Connection.h"
#include <Arduino.h>
#include <NimBLEDevice.h>
#include <atomic>
#include "../config.h"

namespace Connection {
using namespace config;
namespace {
NimBLECharacteristic* signalCharacteristic = nullptr;
NimBLECharacteristic* batteryCharacteristic = nullptr;
std::atomic<Command> pendingCommand{Command::None};
bool pairingEnabled = false;
uint32_t pairingStartedMs = 0;

class CommandCallback : public NimBLECharacteristicCallbacks {
    void onWrite(NimBLECharacteristic* characteristic, NimBLEConnInfo& peer) override {
        if (!peer.isEncrypted() || !peer.isBonded()) return;
        const Command command = parseCommand(characteristic->getValue().c_str());
        if (command != Command::None) pendingCommand.store(command);
    }
};

class ServerCallback : public NimBLEServerCallbacks {
    void onConnect(NimBLEServer* server, NimBLEConnInfo& peer) override {
        // A new phone requires physical access; known phones reuse their bond.
        if (!NimBLEDevice::isBonded(peer.getIdAddress()) &&
            (!pairingEnabled || millis() - pairingStartedMs >= PAIRING_WINDOW_MS)) {
            Serial.println("BLE rejected: phone is not bonded and pairing window is closed.");
            server->disconnect(peer.getConnHandle());
            return;
        }
        int securityResult = 0;
        if (!NimBLEDevice::startSecurity(peer.getConnHandle(), &securityResult)) {
            Serial.printf("BLE rejected: cannot start security, rc=%d\n", securityResult);
            server->disconnect(peer.getConnHandle());
            return;
        }
        Serial.println("Dien thoai DA KET NOI");
    }

    void onAuthenticationComplete(NimBLEConnInfo& peer) override {
        Serial.printf("BLE authentication: encrypted=%d bonded=%d\n",
                      peer.isEncrypted(), peer.isBonded());
        if (!peer.isEncrypted() || !peer.isBonded()) {
            NimBLEDevice::getServer()->disconnect(peer.getConnHandle());
        }
    }

    void onDisconnect(NimBLEServer*, NimBLEConnInfo&, int reason) override {
        Serial.printf("Dien thoai DA NGAT KET NOI: reason=%d\n", reason);
        NimBLEDevice::startAdvertising();
    }
};
}

Command parseCommand(const char* input) {
    String command(input);
    command.trim();
    command.toUpperCase();
    if (command == "SYNC_ACTIVE") return Command::SyncActive;
    if (command == "SYNC_RESET") return Command::SyncReset;
    if (command == "TRIGGER" || command == "ACTIVE" || command == "1") return Command::Activate;
    if (command == "RESET" || command == "0") return Command::Reset;
    return Command::None;
}

void begin(void (*reportInitialBattery)(), bool pairingRequested) {
    // Hold the button through boot, then release and pair within one minute.
    pairingEnabled = pairingRequested;
    if (!NimBLEDevice::init(DEVICE_NAME)) {
        Serial.println("BLE initialization failed. Local button and motor remain available.");
        return;
    }
    NimBLEDevice::setSecurityAuth(true, false, true);
    NimBLEDevice::setSecurityIOCap(BLE_HS_IO_NO_INPUT_OUTPUT);
    auto* server = NimBLEDevice::createServer();
    server->setCallbacks(new ServerCallback());

    auto* service = server->createService(SERVICE_UUID);
    signalCharacteristic = service->createCharacteristic(
        CHARACTERISTIC_UUID, NIMBLE_PROPERTY::READ | NIMBLE_PROPERTY::WRITE | NIMBLE_PROPERTY::NOTIFY |
                             NIMBLE_PROPERTY::READ_ENC | NIMBLE_PROPERTY::WRITE_ENC);
    signalCharacteristic->setCallbacks(new CommandCallback());
    signalCharacteristic->setValue("RESET");
    service->start();

    auto* batteryService = server->createService(NimBLEUUID(static_cast<uint16_t>(0x180F)));
    batteryCharacteristic = batteryService->createCharacteristic(
        NimBLEUUID(static_cast<uint16_t>(0x2A19)), NIMBLE_PROPERTY::READ | NIMBLE_PROPERTY::NOTIFY);
    reportInitialBattery();
    batteryService->start();

    // Keep the full device name in the advertising payload.
    auto* advertising = NimBLEDevice::getAdvertising();
    advertising->setName(DEVICE_NAME);
    advertising->enableScanResponse(true);
    pairingStartedMs = millis();
    advertising->start();
    Serial.println(pairingEnabled ? "PAIRING OPEN: connect within 60 seconds."
                                  : "PAIRING CLOSED: only bonded phones can connect.");
    Serial.printf("BLE dang quang ba: %s\n", DEVICE_NAME);
}

Command takeCommand() {
    return pendingCommand.exchange(Command::None);
}

void publishSos(bool active, bool notify) {
    if (signalCharacteristic == nullptr) return;
    if (active) {
        signalCharacteristic->setValue("ACTIVE");
    } else {
        signalCharacteristic->setValue("RESET");
    }
    if (notify) signalCharacteristic->notify();
    Serial.println(active ? "Da gui ACTIVE" : "Da gui RESET");
}

void publishBattery(uint8_t percent) {
    if (batteryCharacteristic == nullptr) return;
    batteryCharacteristic->setValue(&percent, sizeof(percent));
    batteryCharacteristic->notify();
}
}
