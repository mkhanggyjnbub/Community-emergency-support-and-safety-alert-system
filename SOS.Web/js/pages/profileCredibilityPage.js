import { credibilityService } from "../services/credibilityService.js";
import { violationBehaviorService } from "../services/violationBehaviorService.js";

export function formatCredibilityHistoryReason(reason) {
  const value = String(reason || "");
  const legacyPrefix = /^Credibility restored after request [0-9a-f-]{36}:\s*/i;
  if (!legacyPrefix.test(value)) return value;

  const reviewNote = value.replace(legacyPrefix, "").trim();
  return reviewNote
    ? `Khôi phục điểm uy tín: ${reviewNote}`
    : "Khôi phục điểm uy tín";
}

function textCell(row, value, className = "", label = "") {
  const cell = document.createElement("td");
  cell.textContent = value;
  if (className) cell.className = className;
  if (label) cell.dataset.label = label;
  row.append(cell);
  return cell;
}

function showMessage(body, columns, message) {
  const row = document.createElement("tr");
  const cell = textCell(row, message);
  cell.colSpan = columns;
  cell.className = "profile-credibility__empty";
  body.replaceChildren(row);
}

function restoreStatus(item) {
  const status = (item.restoreRequestStatus || "").toLowerCase();
  if (status === "pending") return { status, label: "Đang chờ duyệt", blocksRequest: true };
  if (status === "approved") {
    const points = Number(item.restoredPoints || 0);
    return { status, label: points > 0 ? `Đã khôi phục +${points}` : "Đã khôi phục", blocksRequest: true };
  }
  if (status === "rejected") return { status, label: "Đã từ chối", blocksRequest: false };
  return { status: "none", label: "Chưa yêu cầu", blocksRequest: false };
}

function appendRestoreStatus(cell, item) {
  if (item.pointDelta >= 0) {
    cell.textContent = "—";
    return;
  }
  const state = restoreStatus(item);
  const badge = document.createElement("span");
  badge.className = "profile-credibility__request-status";
  badge.dataset.status = state.status;
  badge.textContent = state.label;
  if (item.restoreReviewNote) badge.title = item.restoreReviewNote;
  cell.append(badge);
}

export async function mountProfileCredibility(root = document) {
  const panel = root.getElementById("userCredibilityPanel");
  if (!panel || panel.dataset.mounted === "true") return;
  panel.dataset.mounted = "true";
  panel.hidden = false;

  const credibilityDialog = root.getElementById("userCredibilityDialog");
  const openCredibilityDialog = root.getElementById("openCredibilityDialog");
  const closeCredibilityDialog = root.getElementById("closeCredibilityDialog");
  const tabs = [...panel.querySelectorAll("[data-credibility-tab]")];
  const tabPanels = [...panel.querySelectorAll("[data-credibility-panel]")];
  const score = root.getElementById("currentCredibilityScore");
  const status = root.getElementById("currentCredibilityStatus");
  const summaryFeedback = root.getElementById("credibilitySummaryFeedback");
  const historyBody = root.getElementById("profileCredibilityHistoryBody");
  const historyFeedback = root.getElementById("credibilityHistoryFeedback");
  const violationList = root.getElementById("profileViolationBehaviorList");
  const violationFeedback = root.getElementById("violationBehaviorFeedback");
  const restoreOptionsBody = root.getElementById("profileCredibilityRestoreBody");
  const restoreOptionsFeedback = root.getElementById("credibilityRestoreOptionsFeedback");
  const previous = root.getElementById("credibilityHistoryPrevious");
  const next = root.getElementById("credibilityHistoryNext");
  const pageLabel = root.getElementById("credibilityHistoryPageLabel");
  const restoreDialog = root.getElementById("credibilityRestoreDialog");
  const restoreForm = root.getElementById("credibilityRestoreForm");
  const restoreHistoryId = root.getElementById("restoreHistoryId");
  const restoreContext = root.getElementById("restoreHistoryContext");
  const restoreContent = root.getElementById("restoreRequestContent");
  const restoreFeedback = root.getElementById("restoreRequestFeedback");
  const restoreSubmit = root.getElementById("submitRestoreRequest");
  let pageNumber = 1;
  let totalPages = 1;

  async function loadCurrent() {
    summaryFeedback.textContent = "Đang tải điểm tin cậy...";
    try {
      const data = await credibilityService.getCurrent();
      score.textContent = String(data.credibilityScore);
      status.textContent = data.credibilityStatus || "Chưa xác định";
      status.dataset.status = (data.credibilityStatus || "unknown").toLowerCase();

      const isSupporter = data.userType === "Supporter" || (data.supportPoints !== undefined && data.supportPoints !== null);
      const customerView = root.getElementById("customerCredibilityView");
      const supporterView = root.getElementById("supporterCredibilityView");

      if (isSupporter) {
        if (customerView) customerView.style.display = "none";
        if (supporterView) supporterView.style.display = "block";

        const statPoints = root.getElementById("supporterStatPoints");
        const statTasks = root.getElementById("supporterStatTasksDone");
        const statResolved = root.getElementById("supporterStatResolved");
        const statResponse = root.getElementById("supporterStatResponse");
        const statScore = root.getElementById("supporterStatScore");
        const scoreBar = root.getElementById("supporterScoreBar");
        const badge = root.getElementById("supporterStatusBadge");

        if (statPoints) statPoints.textContent = String(data.supportPoints ?? 0);
        if (statTasks) statTasks.textContent = String(data.tasksDone ?? 0);
        if (statResolved) statResolved.textContent = String(data.tasksResolved ?? 0);

        if (statResponse) {
          const avgSec = data.avgResponseSeconds || 0;
          const min = Math.floor(avgSec / 60);
          const sec = Math.floor(avgSec % 60);
          statResponse.textContent = `${min}m ${sec}s`;
        }

        const credScore = data.credibilityScore || 0;
        if (statScore) statScore.textContent = String(credScore);
        if (scoreBar) {
          scoreBar.style.width = Math.min(credScore, 100) + "%";
          if (credScore < 50) scoreBar.style.background = "#ef4444";
          else if (credScore < 80) scoreBar.style.background = "#eab308";
          else scoreBar.style.background = "#10b981";
        }
        if (badge) {
          badge.textContent = data.credibilityStatus || "Tốt";
        }
      } else {
        if (customerView) customerView.style.display = "block";
        if (supporterView) supporterView.style.display = "none";

        const credScore = data.credibilityScore ?? 0;
        const badge = root.getElementById("currentCredibilityBadge");
        const priorityVal = root.getElementById("customerPriorityValue");
        const scoreVal = root.getElementById("customerScoreVal");
        const scoreBar = root.getElementById("customerScoreBar");
        const scoreHint = root.getElementById("customerScoreHint");

        if (scoreVal) scoreVal.textContent = `${credScore} / 100`;

        if (scoreBar) {
          scoreBar.style.width = Math.min(credScore, 100) + "%";
          if (credScore < 50) {
            scoreBar.style.background = "#ef4444";
            if (badge) {
              badge.className = "badge badge-danger";
              badge.textContent = data.credibilityStatus || "Critical";
            }
            if (priorityVal) {
              priorityVal.textContent = "Cần xác minh";
              priorityVal.style.color = "#dc2626";
            }
            if (scoreHint) {
              scoreHint.innerHTML = "⚠️ Điểm uy tín của bạn đang ở mức thấp. Vui lòng gửi yêu cầu khôi phục điểm nếu bạn có vi phạm bị trừ điểm oan.";
            }
          } else if (credScore < 80) {
            scoreBar.style.background = "#eab308";
            if (badge) {
              badge.className = "badge badge-warning";
              badge.textContent = data.credibilityStatus || "Warning";
            }
            if (priorityVal) {
              priorityVal.textContent = "Tiêu chuẩn";
              priorityVal.style.color = "#d97706";
            }
            if (scoreHint) {
              scoreHint.innerHTML = "💡 Duy trì điểm uy tín từ <strong>80 trở lên</strong> để các yêu cầu cứu trợ khẩn cấp của bạn được tự động ưu tiên xử lý nhanh nhất.";
            }
          } else {
            scoreBar.style.background = "#10b981";
            if (badge) {
              badge.className = "badge badge-success";
              badge.textContent = data.credibilityStatus || "Good";
            }
            if (priorityVal) {
              priorityVal.textContent = "Ưu tiên cao";
              priorityVal.style.color = "#16a34a";
            }
            if (scoreHint) {
              scoreHint.innerHTML = "✨ Điểm uy tín tuyệt vời! Tài khoản của bạn luôn được hệ thống ưu tiên kết nối tình nguyện viên cứu trợ nhanh nhất khi phát tín hiệu SOS.";
            }
          }
        }
      }

      summaryFeedback.textContent = "";
    } catch (error) {
      summaryFeedback.textContent = error.message || "Không thể tải điểm tin cậy.";
    }
  }

  function openRestore(item) {
    restoreHistoryId.value = item.historyId;
    restoreContext.textContent = `${item.pointDelta} điểm · ${item.reason}`;
    restoreContent.value = "";
    restoreFeedback.textContent = "";
    restoreDialog.showModal();
    restoreContent.focus();
  }

  async function loadHistory() {
    showMessage(historyBody, 5, "Đang tải lịch sử...");
    historyFeedback.textContent = "";
    previous.disabled = true;
    next.disabled = true;
    try {
      const data = await credibilityService.getHistory({ pageNumber, pageSize: 10 });
      pageNumber = data.pageNumber;
      totalPages = Math.max(data.totalPages, 1);
      pageLabel.textContent = `Trang ${pageNumber} / ${totalPages}`;
      previous.disabled = pageNumber <= 1;
      next.disabled = pageNumber >= totalPages;
      historyBody.replaceChildren();
      if (data.items.length === 0) {
        showMessage(historyBody, 5, "Chưa có lịch sử thay đổi điểm.");
        return;
      }
      for (const item of data.items) {
        const row = document.createElement("tr");
        textCell(row, new Date(item.createdAt).toLocaleString("vi-VN"), "", "Thời gian");
        textCell(row, formatCredibilityHistoryReason(item.reason), "", "Lý do");
        textCell(row, item.pointDelta > 0 ? `+${item.pointDelta}` : String(item.pointDelta), item.pointDelta >= 0 ? "point-positive" : "point-negative", "Thay đổi");
        textCell(row, String(item.balanceAfter), "", "Điểm sau đó");
        appendRestoreStatus(textCell(row, "", "", "Khôi phục"), item);
        historyBody.append(row);
      }
    } catch (error) {
      showMessage(historyBody, 5, "Không thể tải lịch sử điểm.");
      historyFeedback.textContent = error.message || "Vui lòng thử lại.";
    }
  }

  async function loadViolations() {
    violationFeedback.textContent = "Đang tải các hành vi vi phạm...";
    violationList.replaceChildren();
    try {
      const items = await violationBehaviorService.listActive();
      violationFeedback.textContent = items.length ? "" : "Chưa có hành vi vi phạm đang áp dụng.";
      for (const item of items) {
        const article = document.createElement("article");
        article.className = "profile-violation";
        const heading = document.createElement("div");
        heading.className = "profile-violation__heading";
        const name = document.createElement("strong");
        name.textContent = item.behaviorName;
        const severity = document.createElement("span");
        severity.className = "profile-violation__severity";
        severity.dataset.severity = item.severity;
        severity.textContent = item.severity;
        heading.append(name, severity);
        const description = document.createElement("p");
        description.textContent = item.description;
        article.append(heading, description);
        violationList.append(article);
      }
    } catch (error) {
      violationFeedback.textContent = error.message || "Không thể tải các hành vi vi phạm.";
    }
  }

  async function loadRestoreOptions() {
    showMessage(restoreOptionsBody, 4, "Đang tải các lần trừ điểm...");
    restoreOptionsFeedback.textContent = "";
    try {
      const data = await credibilityService.getHistory({ pageNumber: 1, pageSize: 100 });
      const deductions = data.items.filter((item) => item.pointDelta < 0);
      restoreOptionsBody.replaceChildren();
      if (deductions.length === 0) {
        showMessage(restoreOptionsBody, 4, "Không có lần trừ điểm nào để yêu cầu khôi phục.");
        return;
      }
      for (const item of deductions) {
        const row = document.createElement("tr");
        textCell(row, new Date(item.createdAt).toLocaleString("vi-VN"), "", "Thời gian");
        textCell(row, item.reason, "", "Lý do");
        textCell(row, String(item.pointDelta), "point-negative", "Điểm đã trừ");
        const action = textCell(row, "", "", "Thao tác");
        const state = restoreStatus(item);
        const button = document.createElement("button");
        button.type = "button";
        button.className = "btn-outline profile-credibility__restore";
        button.disabled = state.blocksRequest;
        button.textContent = state.status === "rejected"
          ? "Gửi lại yêu cầu"
          : state.label === "Chưa yêu cầu"
            ? "Yêu cầu khôi phục"
            : state.label;
        if (item.restoreReviewNote) button.title = item.restoreReviewNote;
        button.addEventListener("click", () => openRestore(item));
        action.append(button);
        restoreOptionsBody.append(row);
      }
    } catch (error) {
      showMessage(restoreOptionsBody, 4, "Không thể tải các lần trừ điểm.");
      restoreOptionsFeedback.textContent = error.message || "Vui lòng thử lại.";
    }
  }

  async function ensureTabLoaded(panelId) {
    const loaders = {
      currentCredibility: loadCurrent,
      credibilityHistory: loadHistory,
      violationBehaviors: loadViolations,
      credibilityRestoreRequests: loadRestoreOptions,
    };
    await loaders[panelId]?.();
  }

  function activateTab(panelId, focus = false) {
    const activeTab = tabs.find((tab) => tab.dataset.credibilityTab === panelId) ?? tabs[0];
    for (const tab of tabs) {
      const active = tab === activeTab;
      tab.setAttribute("aria-selected", String(active));
      tab.tabIndex = active ? 0 : -1;
    }
    for (const tabPanel of tabPanels) {
      tabPanel.hidden = tabPanel.id !== activeTab.dataset.credibilityTab;
    }
    if (focus) activeTab.focus();
    void ensureTabLoaded(activeTab.dataset.credibilityTab);
  }

  previous.addEventListener("click", () => {
    if (pageNumber > 1) {
      pageNumber -= 1;
      void loadHistory();
    }
  });
  next.addEventListener("click", () => {
    if (pageNumber < totalPages) {
      pageNumber += 1;
      void loadHistory();
    }
  });
  for (const tab of tabs) {
    tab.addEventListener("click", () => activateTab(tab.dataset.credibilityTab));
    tab.addEventListener("keydown", (event) => {
      if (!(["ArrowLeft", "ArrowRight"].includes(event.key))) return;
      event.preventDefault();
      const offset = event.key === "ArrowRight" ? 1 : -1;
      const index = (tabs.indexOf(tab) + offset + tabs.length) % tabs.length;
      activateTab(tabs[index].dataset.credibilityTab, true);
    });
  }
  openCredibilityDialog.addEventListener("click", () => {
    credibilityDialog.showModal();
    activateTab("currentCredibility");
  });
  const openSupportPointsDialog = root.getElementById("openSupportPointsDialog");
  if (openSupportPointsDialog) {
    openSupportPointsDialog.addEventListener("click", () => {
      credibilityDialog.showModal();
      activateTab("currentCredibility");
    });
  }
  closeCredibilityDialog.addEventListener("click", () => credibilityDialog.close());
  credibilityDialog.addEventListener("click", (event) => {
    if (event.target === credibilityDialog) credibilityDialog.close();
  });
  root.getElementById("cancelRestoreRequest").addEventListener("click", () => restoreDialog.close());
  restoreForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (restoreSubmit.disabled || !restoreForm.reportValidity()) return;
    restoreSubmit.disabled = true;
    restoreFeedback.textContent = "Đang gửi yêu cầu...";
    try {
      const historyId = restoreHistoryId.value;
      await credibilityService.requestRestore(historyId, restoreContent.value);
      restoreDialog.close();
      restoreOptionsFeedback.textContent = "Yêu cầu khôi phục đã được gửi và đang chờ xét duyệt.";
      await loadRestoreOptions();
    } catch (error) {
      restoreFeedback.textContent = error.message || "Không thể gửi yêu cầu khôi phục.";
    } finally {
      restoreSubmit.disabled = false;
    }
  });

  activateTab("currentCredibility");
}
