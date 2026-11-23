import { penaltyService } from "./penaltyService.js";
import { reportApi } from "../api/reportApi.js?v=20261119.2";
import { violationBehaviorService } from "./violationBehaviorService.js";
import { authService } from "./authService.js";
function data(response) {
  if (response?.success !== true || !response.data) throw new Error(response?.message || "Report data is unavailable.");
  return response.data;
}
function page(response) {
  const result = data(response);
  if (!Array.isArray(result.items) || !Number.isInteger(result.totalCount)) throw new Error("Invalid report list response.");
  return result;
}
export const reportService = {
  async getSubmissionAccess() {
    const result = data(await reportApi.getSubmissionAccess());
    if (!Number.isFinite(result.score) || !Number.isInteger(result.limit)
        || !Number.isInteger(result.used) || !Number.isInteger(result.remaining)
        || !Number.isInteger(result.windowMinutes)) {
      throw new Error("The report submission access response is invalid.");
    }
    return result;
  },
  async getBehaviors() {
    const items = [];
    let pageNumber = 1, totalPages;
    do {
      const result = await violationBehaviorService.list({ isActive: true, pageNumber, pageSize: 100 });
      if (!Array.isArray(result.items) || !Number.isInteger(result.totalPages) || result.totalPages < 0) throw new Error("The violation behavior list is invalid.");
      totalPages = result.totalPages;
      items.push(...result.items.filter(item => item.isActive && item.behaviorId && item.behaviorName));
      pageNumber++;
    } while (pageNumber <= totalPages);
    return items;
  },
  async getPenalties(behaviorId) {
    if (typeof behaviorId !== 'string' || !/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(behaviorId)
        || behaviorId === '00000000-0000-0000-0000-000000000000') {
      throw new Error('Select a valid violation behavior before loading penalties.');
    }
    const items = []; let pageNumber = 1, totalPages;
    do {
      const result = await penaltyService.list({ behaviorId, isActive: true, pageNumber, pageSize: 100 });
      if (!Array.isArray(result.items) || !Number.isInteger(result.totalPages) || result.totalPages < 0) throw new Error('The penalty list is invalid.');
      totalPages = result.totalPages;
      items.push(...result.items.filter(p => p.isActive && p.behaviorId === behaviorId)); pageNumber++;
    } while (pageNumber <= totalPages);
    return items;
  },
  async requireAccess() {
    const session = await authService.getSession();
    if (session?.loginType !== 'STAFF' || !['Administrator', 'Dispatcher', 'MapModerator'].includes(session.role)) {
      const error = new Error('Only authorized staff can access report management.'); error.status = session ? 403 : 401; throw error;
    }
    return session;
  },
  async getSubjects(filters, options) { return page(await reportApi.getSubjects(filters, options)); },
  async getSubjectReports(type, id, filters, options) { return page(await reportApi.getSubjectReports(type, id, filters, options)); },
  async getParticipantProfile(id, participant, options) { return data(await reportApi.getParticipantProfile(id, participant, options)); },
  async getTarget(id, options) { return data(await reportApi.getTarget(id, options)); },
  async getDetail(id, options) { return data(await reportApi.getById(id, options)); },
  async updateStatus(snapshot, status, reviewNote, enforcement) {
    const note = reviewNote.trim();
    const reopening = snapshot.status === 'invalid' && status === 'pending';
    if (!reopening && !['pending', 'reviewing'].includes(snapshot.status)) throw new Error('This report has already been concluded.');
    if (!reopening && !['valid', 'invalid'].includes(status)) throw new Error('Select an allowed report status.');
    if (['valid', 'invalid'].includes(status) && !note) throw new Error('A review note is required when concluding a report.');
    if (note.length > 1000) throw new Error('Review note cannot exceed 1000 characters.');
    return data(await reportApi.updateStatus(snapshot.reportId, {
      status, expectedStatus: snapshot.status, expectedReviewedAt: snapshot.reviewedAt, reviewNote: note || null,
      ...(status === 'valid' && enforcement ? { behaviorId: enforcement.behaviorId, penaltyId: enforcement.penaltyId, expectedCredibilityDeduction: enforcement.expectedCredibilityDeduction } : {}),
    }));
  },
  async submit({ targetType, targetId, behaviorId, reason, image = null }) {
    const text = reason?.trim() || "";
    if (!["checkpoint", "dangerous_route", "danger_zone", "sos", "comment"].includes(targetType) || !targetId)
      throw new Error("Select an item to report.");
    if (!text || text.length > 1000) throw new Error("Report reason must contain between 1 and 1000 characters.");
    if (!behaviorId) throw new Error("Select a violation behavior before submitting your report.");
    if (image && targetType === "comment") throw new Error("Comment reports do not accept an image.");
    if (image && (!['image/jpeg', 'image/png'].includes(image.type) || !image.size || image.size > 5 * 1024 * 1024))
      throw new Error("Choose a JPG or PNG image no larger than 5 MB.");
    const form = new FormData();
    form.set("targetType", targetType); form.set("targetId", targetId); form.set("reason", text); form.set("behaviorId", behaviorId);
    form.set("clientRequestId", crypto.randomUUID());
    if (image) form.set("image", image);
    const response = await reportApi.submit(form);
    if (response?.success !== true || !response.data) throw new Error(response?.message || "Unable to submit the report.");
    return response.data;
  },
};
