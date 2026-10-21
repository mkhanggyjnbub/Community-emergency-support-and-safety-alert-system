import { credibilityService } from "../services/credibilityService.js";
import { violationBehaviorService } from "../services/violationBehaviorService.js";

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

export async function mountProfileCredibility(root = document) {
  const panel = root.getElementById("userCredibilityPanel");
  if (!panel || panel.dataset.mounted === "true") return;
  panel.dataset.mounted = "true";
  panel.hidden = false;

  const credibilityDialog = root.getElementById("userCredibilityDialog");
  const openCredibilityDialog = root.getElementById("openCredibilityDialog");
  const closeCredibilityDialog = root.getElementById("closeCredibilityDialog");
  const score = root.getElementById("currentCredibilityScore");
  const status = root.getElementById("currentCredibilityStatus");
  const summaryFeedback = root.getElementById("credibilitySummaryFeedback");
  const historyBody = root.getElementById("profileCredibilityHistoryBody");
  const historyFeedback = root.getElementById("credibilityHistoryFeedback");
  const violationList = root.getElementById("profileViolationBehaviorList");
  const violationFeedback = root.getElementById("violationBehaviorFeedback");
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
        textCell(row, item.reason, "", "Lý do");
        textCell(row, item.pointDelta > 0 ? `+${item.pointDelta}` : String(item.pointDelta), item.pointDelta >= 0 ? "point-positive" : "point-negative", "Thay đổi");
        textCell(row, String(item.balanceAfter), "", "Điểm sau đó");
        const action = textCell(row, "", "", "Khôi phục");
        if (item.pointDelta < 0) {
          const button = document.createElement("button");
          button.type = "button";
          button.className = "btn-outline profile-credibility__restore";
          button.textContent = "Yêu cầu khôi phục";
          button.addEventListener("click", () => openRestore(item));
          action.append(button);
        } else {
          action.textContent = "—";
        }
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
  openCredibilityDialog.addEventListener("click", () => credibilityDialog.showModal());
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
      await credibilityService.requestRestore(restoreHistoryId.value, restoreContent.value);
      restoreDialog.close();
      historyFeedback.textContent = "Yêu cầu khôi phục đã được gửi và đang chờ xét duyệt.";
    } catch (error) {
      restoreFeedback.textContent = error.message || "Không thể gửi yêu cầu khôi phục.";
    } finally {
      restoreSubmit.disabled = false;
    }
  });

  await Promise.all([loadCurrent(), loadHistory(), loadViolations()]);
}
