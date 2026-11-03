import { reportApi } from "../api/reportApi.js";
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
  async requireAdmin() {
    const session = await authService.getSession();
    if (session?.loginType !== 'STAFF' || session.role !== 'Administrator') {
      const error = new Error('Only Administrators can manage reports.'); error.status = session ? 403 : 401; throw error;
    }
    return session;
  },
  async getSubjects(filters, options) { return page(await reportApi.getSubjects(filters, options)); },
  async getSubjectReports(type, id, filters, options) { return page(await reportApi.getSubjectReports(type, id, filters, options)); },
  async getDetail(id) { return data(await reportApi.getById(id)); },
  async updateStatus(snapshot, status, reviewNote) {
    const note = reviewNote.trim();
    if (!['pending', 'reviewing'].includes(snapshot.status)) throw new Error('This report has already been concluded.');
    if (!(snapshot.status === 'pending' ? ['reviewing'] : ['valid', 'invalid']).includes(status)) throw new Error('Select an allowed report status.');
    if (['valid', 'invalid'].includes(status) && !note) throw new Error('A review note is required when concluding a report.');
    if (note.length > 1000) throw new Error('Review note cannot exceed 1000 characters.');
    return data(await reportApi.updateStatus(snapshot.reportId, {
      status, expectedStatus: snapshot.status, expectedReviewedAt: snapshot.reviewedAt, reviewNote: note || null,
    }));
  },
  async submit({ targetType, targetId, reason, image = null }) {
    const text = reason?.trim() || "";
    if (!["checkpoint", "dangerous_route", "danger_zone", "sos", "comment"].includes(targetType) || !targetId)
      throw new Error("Select an item to report.");
    if (!text || text.length > 1000) throw new Error("Report reason must contain between 1 and 1000 characters.");
    if (image && targetType === "comment") throw new Error("Comment reports do not accept an image.");
    if (image && (!['image/jpeg', 'image/png'].includes(image.type) || !image.size || image.size > 5 * 1024 * 1024))
      throw new Error("Choose a JPG or PNG image no larger than 5 MB.");
    const form = new FormData();
    form.set("targetType", targetType); form.set("targetId", targetId); form.set("reason", text);
    if (image) form.set("image", image);
    const response = await reportApi.submit(form);
    if (response?.success !== true || !response.data) throw new Error(response?.message || "Unable to submit the report.");
    return response.data;
  },
};
