import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "[UT092-01] SearchLocation_TrimmedQuery_ReturnsApiPlaces": "[UT092-01] SearchPlaces_TrimmedQuery_ReturnsApiPlaces",
  "[UT092-02] SearchLocation_WhitespaceQuery_SkipsApi": "[UT092-02] SearchPlaces_WhitespaceQuery_SkipsApi",
  "[UT092-03] SearchLocation_NonArrayPayload_ReturnsEmptyList": "[UT092-03] SearchPlaces_NonArrayPayload_ReturnsEmptyList",
  "[UT092-04] SearchLocation_ApiFailure_PropagatesError": "[UT092-04] SearchPlaces_ApiFailure_PropagatesError",
  "[UT092-05] SearchLocation_NullQuery_RejectsBeforeApi": "[UT092-05] SearchPlaces_NullQuery_RejectsBeforeApi",
  "[UT092-06] ViewDirections_ValidCoordinates_RequestsRoute": "[UT553-01] GetDirections_ValidCoordinates_RequestsRoute",
  "[UT092-07] ViewDirections_InvalidLatitude_RejectsBeforeApi": "[UT553-02] GetDirections_InvalidLatitude_RejectsBeforeApi",
  "[UT092-08] ViewLocation_ValidCoordinates_ReturnsAddress": "[UT555-01] ReverseGeocode_ValidCoordinates_ReturnsAddress",
  "[UT092-09] ViewLocation_InvalidLatitude_RejectsBeforeApi": "[UT555-02] ReverseGeocode_InvalidLatitude_RejectsBeforeApi",
  "loads an AI moderation result for a supported map target": "[UT552-01] MapHazardAnalysisRequest_LoadsAnAIModerationResultForASupportedMapTarget_LoadsAnAIModerationResultForASupportedMapTarget",
  "rejects unsupported targets without calling the API": "[UT552-02] MapHazardAnalysisRequest_UnsupportedTargetsWithoutCallingTheAPI_RejectsUnsupportedTargetsWithoutCallingTheAPI",
  "[UT092-12] ViewDirections_ValidCoordinates_RequestsSafeRoute": "[UT554-01] GetSafeDirections_ValidCoordinates_RequestsSafeRoute",
  "[UT092-13] ViewDirections_InvalidLongitude_RejectsSafeRoute": "[UT554-02] GetSafeDirections_InvalidLongitude_RejectsSafeRoute"
};

import { afterEach, describe, expect, test, vi } from "vitest";
import { mapApi } from "../js/api/mapApi.js?v=20261111.3";
import { mapService } from "../js/services/mapService.js";

describe("UT092 mapService.searchPlaces", () => {
  afterEach(() => vi.restoreAllMocks());

  // Mục đích: tìm địa điểm bằng truy vấn đã loại khoảng trắng thừa.
  test(reportCaseTitle("[UT092-01] SearchLocation_TrimmedQuery_ReturnsApiPlaces", reportTitles), async () => {
    // Arrange: API giả lập trả một địa điểm.
    const places = [{ refId: "place-1", name: "Central Hospital" }];
    const search = vi.spyOn(mapApi, "searchPlaces").mockResolvedValue(places);

    // Act: tìm kiếm với truy vấn có khoảng trắng.
    // Assert: API nhận truy vấn đã trim và trả danh sách địa điểm.
    await expect(mapService.searchPlaces("  Central Hospital  ")).resolves.toEqual(places);
    expect(search).toHaveBeenCalledOnce();
    expect(search).toHaveBeenCalledWith("Central Hospital");
  });

  // Mục đích: không gửi tìm kiếm khi truy vấn chỉ có khoảng trắng.
  test(reportCaseTitle("[UT092-02] SearchLocation_WhitespaceQuery_SkipsApi", reportTitles), async () => {
    // Arrange: theo dõi số lần gọi API tìm kiếm.
    const search = vi.spyOn(mapApi, "searchPlaces");

    // Act: tìm kiếm với chuỗi trắng.
    // Assert: trả danh sách rỗng và không gọi API.
    await expect(mapService.searchPlaces(" \t ")).resolves.toEqual([]);
    expect(search).not.toHaveBeenCalled();
  });

  // Mục đích: xử lý payload tìm kiếm sai kiểu.
  test(reportCaseTitle("[UT092-03] SearchLocation_NonArrayPayload_ReturnsEmptyList", reportTitles), async () => {
    // Arrange: API giả lập trả object thay vì mảng.
    vi.spyOn(mapApi, "searchPlaces").mockResolvedValue({ items: [] });

    // Act: tìm kiếm một địa điểm.
    // Assert: trả danh sách rỗng.
    await expect(mapService.searchPlaces("hospital")).resolves.toEqual([]);
  });

  // Mục đích: giữ nguyên lỗi API tìm kiếm để giao diện xử lý.
  test(reportCaseTitle("[UT092-04] SearchLocation_ApiFailure_PropagatesError", reportTitles), async () => {
    // Arrange: API giả lập lỗi 503.
    const failure = Object.assign(new Error("Map service unavailable."), { status: 503 });
    vi.spyOn(mapApi, "searchPlaces").mockRejectedValue(failure);

    // Act: tìm kiếm địa điểm.
    // Assert: lỗi gốc được truyền lên nguyên vẹn.
    await expect(mapService.searchPlaces("hospital")).rejects.toBe(failure);
  });

  // Mục đích: chặn truy vấn null trước khi gọi API.
  test(reportCaseTitle("[UT092-05] SearchLocation_NullQuery_RejectsBeforeApi", reportTitles), async () => {
    // Arrange: theo dõi API tìm kiếm.
    const search = vi.spyOn(mapApi, "searchPlaces");

    // Act: gửi truy vấn null.
    // Assert: báo TypeError và không gọi API.
    await expect(mapService.searchPlaces(null)).rejects.toBeInstanceOf(TypeError);
    expect(search).not.toHaveBeenCalled();
  });
});

describe("mapService.getDirections", () => {
  afterEach(() => vi.restoreAllMocks());

  // Mục đích: lấy chỉ đường với tọa độ đã chuẩn hóa.
  test(reportCaseTitle("[UT092-06] ViewDirections_ValidCoordinates_RequestsRoute", reportTitles), async () => {
    // Arrange: API giả lập trả quãng đường và thời gian.
    const route = { distanceMeters: 1200, durationSeconds: 300 };
    const request = vi.spyOn(mapApi, "getDirections").mockResolvedValue(route);

    // Act: gửi điểm đầu và cuối hợp lệ.
    // Assert: API nhận tọa độ số và profile driving.
    await expect(mapService.getDirections(
      { latitude: "10.1", longitude: "106.1" },
      { latitude: 10.2, longitude: 106.2 },
    )).resolves.toBe(route);
    expect(request).toHaveBeenCalledWith({
      originLatitude: 10.1,
      originLongitude: 106.1,
      destinationLatitude: 10.2,
      destinationLongitude: 106.2,
      profile: "driving",
    });
  });

  // Mục đích: chặn vĩ độ ngoài giới hạn trước khi gọi API chỉ đường.
  test(reportCaseTitle("[UT092-07] ViewDirections_InvalidLatitude_RejectsBeforeApi", reportTitles), () => {
    // Arrange: điểm đầu có vĩ độ 100.
    const request = vi.spyOn(mapApi, "getDirections");
    // Act: yêu cầu chỉ đường.
    // Assert: báo TypeError và không gọi API.
    expect(() => mapService.getDirections(
      { latitude: 100, longitude: 106.1 },
      { latitude: 10.2, longitude: 106.2 },
    )).toThrow(TypeError);
    expect(request).not.toHaveBeenCalled();
  });
});

describe("mapService.reverseGeocode", () => {
  afterEach(() => vi.restoreAllMocks());

  // Mục đích: hiển thị địa chỉ từ vị trí đã chọn.
  test(reportCaseTitle("[UT092-08] ViewLocation_ValidCoordinates_ReturnsAddress", reportTitles), async () => {
    // Arrange: API geocode giả lập trả địa chỉ.
    const request = vi.spyOn(mapApi, "reverseGeocode")
      .mockResolvedValue({ address: "Can Tho, Vietnam" });
    const controller = new AbortController();

    // Act: đổi tọa độ thành địa chỉ.
    // Assert: trả đúng địa chỉ và chuyển signal cho API.
    await expect(mapService.reverseGeocode(10.03, 105.78, controller.signal))
      .resolves.toBe("Can Tho, Vietnam");
    expect(request).toHaveBeenCalledWith(10.03, 105.78, {
      signal: controller.signal,
    });
  });

  // Mục đích: chặn vĩ độ sai trước khi geocode.
  test(reportCaseTitle("[UT092-09] ViewLocation_InvalidLatitude_RejectsBeforeApi", reportTitles), async () => {
    // Arrange: vĩ độ 91 và theo dõi API.
    const request = vi.spyOn(mapApi, "reverseGeocode");

    // Act: đổi tọa độ thành địa chỉ.
    // Assert: báo TypeError và không gọi API.
    await expect(mapService.reverseGeocode(91, 105.78)).rejects.toBeInstanceOf(TypeError);
    expect(request).not.toHaveBeenCalled();
  });
});

describe("mapService.loadMapAiAnalysis", () => {
  afterEach(() => vi.restoreAllMocks());

  test(reportCaseTitle("loads an AI moderation result for a supported map target", reportTitles), async () => {
    const analysis = { status: "completed", recommendation: "review" };
    const request = vi.spyOn(mapApi, "getMapAiAnalysis").mockResolvedValue(analysis);

    await expect(mapService.loadMapAiAnalysis("checkpoint", "checkpoint-1"))
      .resolves.toBe(analysis);
    expect(request).toHaveBeenCalledWith("checkpoint", "checkpoint-1");
  });

  test(reportCaseTitle("rejects unsupported targets without calling the API", reportTitles), () => {
    const request = vi.spyOn(mapApi, "getMapAiAnalysis");

    expect(() => mapService.loadMapAiAnalysis("danger_zone", "zone-1")).toThrow(TypeError);
    expect(request).not.toHaveBeenCalled();
  });
});

describe("mapService.getSafeDirections", () => {
  afterEach(() => vi.restoreAllMocks());

  // Mục đích: lấy chỉ đường an toàn với tọa độ hợp lệ.
  test(reportCaseTitle("[UT092-12] ViewDirections_ValidCoordinates_RequestsSafeRoute", reportTitles), async () => {
    // Arrange: API giả lập trả tuyến có đánh giá rủi ro.
    const response = {
      recommendedRouteId: "route-1",
      recommendationReason: "One route was available.",
      routes: [{
        routeId: "route-1",
        route: { distanceMeters: 1200, durationSeconds: 300 },
        riskAssessment: { riskScore: 8, riskLevel: "low", warnings: [] },
      }],
    };
    const request = vi.spyOn(mapApi, "getSafeDirections").mockResolvedValue(response);

    // Act: gửi hai tọa độ hợp lệ.
    // Assert: API nhận tọa độ chuẩn hóa và trả tuyến an toàn.
    await expect(mapService.getSafeDirections(
      { latitude: "10.1", longitude: "106.1" },
      { latitude: 10.2, longitude: 106.2 },
    )).resolves.toBe(response);
    expect(request).toHaveBeenCalledWith({
      originLatitude: 10.1,
      originLongitude: 106.1,
      destinationLatitude: 10.2,
      destinationLongitude: 106.2,
      profile: "driving",
    });
  });

  // Mục đích: chặn kinh độ sai trước khi gọi chỉ đường an toàn.
  test(reportCaseTitle("[UT092-13] ViewDirections_InvalidLongitude_RejectsSafeRoute", reportTitles), () => {
    // Arrange: điểm đầu có kinh độ 206.1.
    const request = vi.spyOn(mapApi, "getSafeDirections");
    // Act: yêu cầu chỉ đường an toàn.
    // Assert: báo TypeError và không gọi API.
    expect(() => mapService.getSafeDirections(
      { latitude: 10.1, longitude: 206.1 },
      { latitude: 10.2, longitude: 106.2 },
    )).toThrow(TypeError);
    expect(request).not.toHaveBeenCalled();
  });
});
