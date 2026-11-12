import Flutter
import UIKit
import CoreLocation
import NetworkExtension

@main
@objc class AppDelegate: FlutterAppDelegate, FlutterImplicitEngineDelegate {
  private let geocoder = CLGeocoder()
  override func application(
    _ application: UIApplication,
    didFinishLaunchingWithOptions launchOptions: [UIApplication.LaunchOptionsKey: Any]?
  ) -> Bool {
    return super.application(application, didFinishLaunchingWithOptions: launchOptions)
  }

  func didInitializeImplicitFlutterEngine(_ engineBridge: FlutterImplicitEngineBridge) {
    GeneratedPluginRegistrant.register(with: engineBridge.pluginRegistry)
    guard let registrar = engineBridge.pluginRegistry.registrar(forPlugin: "LiveLocationStatus") else { return }
    let channel = FlutterMethodChannel(name: "community_emergency_sos/live_location",
                                      binaryMessenger: registrar.messenger())
    channel.setMethodCallHandler { [weak self] call, result in
      let arguments = call.arguments as? [String: Any] ?? [:]
      switch call.method {
      case "deviceStatus":
        UIDevice.current.isBatteryMonitoringEnabled = true
        let level = UIDevice.current.batteryLevel
        let state = UIDevice.current.batteryState
        var values: [String: Any] = ["wifiSsidStatus": "notShared"]
        if level >= 0 { values["batteryPercentage"] = Int((level * 100).rounded()) }
        if state != .unknown { values["isCharging"] = state == .charging || state == .full }
        guard arguments["shareWifiSsid"] as? Bool == true else { result(values); return }
        let manager = CLLocationManager()
        let authorization = manager.authorizationStatus
        guard authorization == .authorizedAlways || authorization == .authorizedWhenInUse,
              manager.accuracyAuthorization == .fullAccuracy else {
          values["wifiSsidStatus"] = "permissionDenied"
          result(values)
          return
        }
        NEHotspotNetwork.fetchCurrent { network in
          DispatchQueue.main.async {
            values["wifiSsidStatus"] = network == nil ? "unavailable" : "available"
            if let network { values["wifiSsid"] = network.ssid }
            result(values)
          }
        }
      case "reverseGeocode":
        guard let self, let latitude = arguments["latitude"] as? Double,
              let longitude = arguments["longitude"] as? Double else { result(nil); return }
        self.geocoder.reverseGeocodeLocation(CLLocation(latitude: latitude, longitude: longitude)) { places, error in
          DispatchQueue.main.async {
            if error != nil {
              result(FlutterError(code: "geocoding_unavailable", message: "Address unavailable.", details: nil))
              return
            }
            guard let place = places?.first else { result(nil); return }
            let parts = [place.name, place.thoroughfare, place.subLocality, place.locality, place.administrativeArea]
            var seen = Set<String>()
            result(parts.compactMap { $0 }.filter { !$0.isEmpty && seen.insert($0).inserted }.joined(separator: ", "))
          }
        }
      default: result(FlutterMethodNotImplemented)
      }
    }
  }
}
