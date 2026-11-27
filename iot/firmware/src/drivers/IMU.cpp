#include "IMU.h"
#include <Arduino.h>
#include <Wire.h>
#include "../config.h"

namespace IMU {
namespace {
constexpr uint8_t kWhoAmI = 0x0F;
constexpr uint8_t kCtrl1Xl = 0x10;
constexpr uint8_t kCtrl3C = 0x12;
constexpr uint8_t kOutXL = 0x28;
constexpr float kMs2PerLsb = 0.000061f * 9.80665f; // ±2 g
uint8_t address = 0;

bool readRegisters(uint8_t device, uint8_t reg, uint8_t* bytes, size_t count) {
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

bool writeRegister(uint8_t device, uint8_t reg, uint8_t value) {
  Wire.beginTransmission(device);
  Wire.write(reg);
  Wire.write(value);
  return Wire.endTransmission() == 0;
}

}

bool begin() {
  address = 0;
  if (Wire.begin(config::IMU_SDA_PIN, config::IMU_SCL_PIN, 100000)) {
    Wire.setTimeOut(10);
    const uint8_t addresses[] = {0x6A, 0x6B};
    for (uint8_t device : addresses) {
      Wire.beginTransmission(device);
      if (Wire.endTransmission() != 0) continue;
      uint8_t id = 0;
      if (!readRegisters(device, kWhoAmI, &id, 1) || (id != 0x69 && id != 0x6A)) {
        continue;
      }
      // BDU + tự tăng địa chỉ. Gia tốc ở 104 Hz, thang ±2 g.
      if (writeRegister(device, kCtrl3C, 0x44) && writeRegister(device, kCtrl1Xl, 0x40)) {
        address = device;
        Serial.printf("LSM6DS3 OK: SDA=%d SCL=%d I2C=0x%02X\n", config::IMU_SDA_PIN, config::IMU_SCL_PIN, address);
        return true;
      }
    }
  }
  Serial.println("Khong khoi tao duoc LSM6DS3. Nut nhan va BLE van hoat dong.");
  return false;
}

bool readAcceleration(float (&xyz)[AXES]) {
  if (address == 0) return false;
  uint8_t raw[2 * AXES];
  if (!readRegisters(address, kOutXL, raw, sizeof(raw))) return false;
  for (int axis = 0; axis < AXES; ++axis) {
    const int offset = 2 * axis;
    const int16_t counts = static_cast<int16_t>(raw[offset] | (raw[offset + 1] << 8));
    xyz[axis] = counts * kMs2PerLsb;
  }
  return true;
}
}
