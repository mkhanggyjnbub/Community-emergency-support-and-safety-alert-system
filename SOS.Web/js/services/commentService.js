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
    return commentApi.create({
      targetType,
      targetId,
      content: normalized,
      clientRequestId: crypto.randomUUID(),
    });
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

  async listPendingReports(commentId) {
    if (!commentId) throw new Error("A comment id is required.");
    const [pending, reviewing] = await Promise.all([
      reportApi.getCommentReports({ commentId, status: "pending" }),
      reportApi.getCommentReports({ commentId, status: "reviewing" }),
    ]);
    return { items: [...(pending?.items || []), ...(reviewing?.items || [])] };
  },

  async reviewReport(reportId, status, reviewNote = null) {
    if (!reportId || !["valid", "invalid"].includes(status)) {
      throw new Error("A valid report decision is required.");
    }
    const note = reviewNote?.trim();
    if (!note || note.length > 1000) throw new Error("Enter review notes between 1 and 1000 characters.");
    const detail = (await reportApi.getById(reportId))?.data;
    let current = detail?.report;
    if (!current || !["pending", "reviewing"].includes(current.status)) {
      throw new Error("This report has already been updated. Refresh before continuing.");
    }
    if (current.status === "pending") {
      current = (await reportApi.updateStatus(reportId, {
        status: "reviewing", expectedStatus: current.status, expectedReviewedAt: current.reviewedAt,
      }))?.data;
      if (!current) throw new Error("Unable to start report review. Refresh before continuing.");
    }
    return reportApi.updateStatus(reportId, {
      status, expectedStatus: current.status, expectedReviewedAt: current.reviewedAt, reviewNote: note,
    });
  },
};
