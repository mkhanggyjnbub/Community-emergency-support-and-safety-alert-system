import { commentApi } from "../api/commentApi.js";
import { reportApi } from "../api/reportApi.js";

function requireTarget(targetType, targetId) {
  if (!["checkpoint", "dangerous_route", "danger_zone"].includes(targetType) || !targetId) {
    throw new Error("A valid map comment target is required.");
  }
}

export const commentService = {
  async list(targetType, targetId, { page = 1, pageSize = 10, sort = "newest", signal } = {}) {
    requireTarget(targetType, targetId);
    return commentApi.list({ targetType, targetId, page, pageSize, sort, signal });
  },

  create(targetType, targetId, content) {
    requireTarget(targetType, targetId);
    const normalized = content.trim();
    if (!normalized || normalized.length > 1000) {
      throw new Error("Comment content must contain between 1 and 1000 characters.");
    }
    return commentApi.create({ targetType, targetId, content: normalized });
  },

  remove(commentId, reason = null) {
    if (!commentId) throw new Error("A comment id is required.");
    return commentApi.remove(commentId, reason?.trim() || null);
  },

  report(commentId, reason) {
    const normalized = reason?.trim() || "";
    if (!normalized || normalized.length > 1000) {
      throw new Error("Report reason must contain between 1 and 1000 characters.");
    }
    return commentApi.report(commentId, normalized);
  },

  listPendingReports(commentId) {
    if (!commentId) throw new Error("A comment id is required.");
    return reportApi.getCommentReports({ commentId, status: "pending" });
  },

  reviewReport(reportId, status, reviewNote = null) {
    if (!reportId || !["valid", "invalid"].includes(status)) {
      throw new Error("A valid report decision is required.");
    }
    return reportApi.reviewCommentReport(reportId, status, reviewNote?.trim() || null);
  },
};
