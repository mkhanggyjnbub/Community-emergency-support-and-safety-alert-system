import { rescueService } from "../services/rescueService.js";

const PAGE_SIZE = 20;

function element(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

function formatDate(value) {
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? "Time unavailable" : new Intl.DateTimeFormat("en-GB", {
    dateStyle: "medium", timeStyle: "short",
  }).format(date);
}

function metadata(entries) {
  const list = element("dl", "rescue-meta");
  entries.forEach(([label, value]) => {
    const item = element("div", "rescue-meta__item");
    item.append(element("dt", "", label), element("dd", "", value));
    list.append(item);
  });
  return list;
}

function statePanel(title, description, retry) {
  const panel = element("div", "rescue-state");
  panel.append(element("strong", "", title), element("p", "", description));
  if (retry) {
    const button = element("button", "rescue-state__retry", "Try again");
    button.type = "button";
    button.addEventListener("click", retry, { once: true });
    panel.append(button);
  }
  return panel;
}

function createDecisionDialog() {
  const dialog = element("dialog", "rescue-review-dialog");
  const form = element("form", "rescue-review-dialog__form");
  form.method = "dialog";
  const title = element("h2", "", "Review rescue completion");
  const image = element("img", "rescue-review-dialog__image");
  image.alt = "Supporter completion evidence";
  const context = element("p", "rescue-review-dialog__context");
  const policy = element("section", "rescue-review-policy");
  const policyTitle = element("h3", "", "Reward policy check");
  const policySummary = element("dl", "rescue-review-policy__summary");
  const warningTitle = element("h3", "", "Account history warnings");
  const warnings = element("ul", "rescue-review-policy__warnings");
  const historyTitle = element("h3", "", "Recent rewarded rescues");
  const history = element("div", "rescue-review-policy__history");
  policy.append(policyTitle, policySummary, warningTitle, warnings, historyTitle, history);
  const overrideLabel = element("label", "rescue-review-override");
  const override = document.createElement("input");
  override.type = "checkbox";
  const overrideCopy = element("span", "", "Approve a 24-hour pair-limit exception");
  overrideLabel.append(override, overrideCopy);
  const overrideReasonLabel = element("label", "rescue-review-dialog__label", "Exception reason");
  const overrideReason = element("textarea", "rescue-review-dialog__note");
  overrideReason.maxLength = 500;
  overrideReason.rows = 3;
  overrideReason.placeholder = "Explain why this repeated Customer-Supporter pair is legitimate";
  overrideReasonLabel.append(overrideReason);
  const overrideArea = element("div", "rescue-review-override-area");
  overrideArea.append(overrideLabel, overrideReasonLabel);
  overrideArea.hidden = true;
  const label = element("label", "rescue-review-dialog__label", "Review note");
  const note = element("textarea", "rescue-review-dialog__note");
  note.maxLength = 1000;
  note.rows = 4;
  note.placeholder = "Required when rejecting; optional when approving";
  label.append(note);
  const feedback = element("p", "rescue-item__action-feedback");
  feedback.setAttribute("role", "alert");
  const actions = element("div", "rescue-review-dialog__actions");
  const cancel = element("button", "rescue-review-cancel", "Cancel");
  cancel.type = "button";
  const reject = element("button", "rescue-review-reject", "Reject");
  reject.type = "button";
  const approve = element("button", "rescue-review-approve", "Approve & award points");
  approve.type = "button";
  actions.append(cancel, reject, approve);
  form.append(title, image, context, policy, overrideArea, label, feedback, actions);
  dialog.append(form);
  document.body.append(dialog);
  return {
    dialog, image, context, policySummary, warnings, history, overrideArea,
    override, overrideReason, note, feedback, cancel, reject, approve,
  };
}

function policyFact(label, value) {
  const item = element("div", "rescue-review-policy__fact");
  item.append(element("dt", "", label), element("dd", "", value));
  return item;
}

function renderRewardPolicy(modal, policy) {
  modal.policySummary.replaceChildren(
    policyFact("Reward", `${policy.rewardPoints} points`),
    policyFact("Awarded today", `${policy.pointsAwardedToday} / ${policy.dailyPointCap}`),
    policyFact("Pair rewards / 24h", String(policy.samePairRewardsLast24Hours)),
    policyFact("Pair rewards / 30d", String(policy.samePairRewardsLast30Days)),
  );
  modal.warnings.replaceChildren();
  if (policy.warnings.length) {
    policy.warnings.forEach((warning) => modal.warnings.append(element("li", "", warning)));
  } else {
    modal.warnings.append(element("li", "rescue-review-policy__clear", "No automated account-history warnings."));
  }
  modal.history.replaceChildren();
  if (!policy.recentRewards.length) {
    modal.history.append(element("p", "rescue-review-policy__empty", "No rewarded rescues in the last 30 days."));
  } else {
    policy.recentRewards.forEach((reward) => {
      const row = element("div", "rescue-review-policy__history-row");
      const identity = element("span", "");
      identity.append(
        element("strong", "", reward.requesterName || "Requester"),
        element("small", "", formatDate(reward.awardedAt)),
      );
      row.append(identity, element("b", "", `+${reward.awardedPoints}`));
      modal.history.append(row);
    });
  }
  modal.overrideArea.hidden = !policy.requiresPairOverride;
  modal.override.checked = false;
  modal.overrideReason.value = "";
  modal.overrideReason.disabled = true;
  modal.approve.disabled = Boolean(policy.dailyCapWouldBeExceeded);
  if (policy.dailyCapWouldBeExceeded) {
    modal.feedback.textContent = `Approval is blocked: this award would exceed ${policy.dailyPointCap} points today.`;
  }
}

export async function mountRescueReviewPage(root, { rescues = rescueService } = {}) {
  root.querySelectorAll("[data-supporter-rescue]").forEach((node) => { node.hidden = true; });
  const heading = root.querySelector("[data-rescue-heading]");
  heading.querySelector("h1").textContent = "Rescue completion review";
  heading.querySelector("p").textContent = "Verify supporter evidence before completing a rescue and awarding points.";
  const panel = root.querySelector("[data-rescue-review-panel]");
  const list = root.querySelector("[data-rescue-review-list]");
  const summary = root.querySelector("[data-rescue-review-summary]");
  const refresh = root.querySelector("[data-rescue-review-refresh]");
  const more = root.querySelector("[data-rescue-review-more]");
  panel.hidden = false;
  const modal = createDecisionDialog();

  let items = [], page = 0, totalPages = 0, totalCount = 0, busy = false, disposed = false;
  let selected = null, decisionBusy = false;

  function render() {
    list.replaceChildren();
    summary.textContent = totalCount === 1 ? "1 completion is waiting for review." : `${totalCount} completions are waiting for review.`;
    if (!items.length) {
      list.append(statePanel("Review queue is clear", "New supporter completion submissions will appear here."));
    } else {
      items.forEach((item) => {
        const article = element("article", "rescue-item rescue-review-item");
        const image = element("img", "rescue-review-item__image");
        image.src = item.completionImageUrl;
        image.alt = `Completion evidence submitted by ${item.supporterName || "Supporter"}`;
        image.loading = "lazy";
        const body = element("div", "rescue-review-item__body");
        const top = element("div", "rescue-item__heading");
        const copy = element("div");
        copy.append(
          element("p", "rescue-item__eyebrow", `Submitted ${formatDate(item.submittedAt)}`),
          element("h3", "", item.supporterName || "Supporter"),
        );
        top.append(copy, element("span", "rescue-badge", item.dangerLevel || "Unknown"));
        body.append(top, metadata([
          ["Requester", item.requesterName || "Unknown"],
          ["SOS triggered", formatDate(item.triggeredAt)],
          ["Support accepted", formatDate(item.respondedAt || item.assignedAt)],
          ["Location", `${Number(item.latitude).toFixed(5)}, ${Number(item.longitude).toFixed(5)}`],
        ]));
        const actions = element("div", "rescue-item__actions");
        const button = element("button", "rescue-accept", "Review evidence");
        button.type = "button";
        button.addEventListener("click", () => void openDecision(item));
        actions.append(button);
        body.append(actions);
        article.append(image, body);
        list.append(article);
      });
    }
    more.hidden = page >= totalPages;
  }

  async function load({ append = false } = {}) {
    if (busy || disposed) return;
    busy = true;
    refresh.disabled = true;
    more.disabled = true;
    const nextPage = append ? page + 1 : 1;
    if (!append) {
      summary.textContent = "Loading completion reviews...";
      list.replaceChildren(statePanel("Loading review queue", "Please wait a moment."));
    }
    try {
      const result = await rescues.getPendingReviews(nextPage, PAGE_SIZE);
      if (disposed) return;
      const existing = append ? items : [];
      const ids = new Set(existing.map((item) => item.rescueRequestId));
      items = [...existing, ...result.items.filter((item) => !ids.has(item.rescueRequestId))];
      page = result.page;
      totalPages = result.totalPages;
      totalCount = result.totalCount;
      render();
    } catch (error) {
      if (!disposed && !append) {
        summary.textContent = "The review queue could not be loaded.";
        list.replaceChildren(statePanel("Could not load reviews", error?.message || "Please try again.", load));
      }
    } finally {
      busy = false;
      if (!disposed) { refresh.disabled = false; more.disabled = false; }
    }
  }

  async function openDecision(item) {
    selected = item;
    modal.image.src = item.completionImageUrl;
    modal.context.textContent = `${item.supporterName || "Supporter"} assisted ${item.requesterName || "the requester"}. Compare the image, time, location, and rescue history before deciding.`;
    modal.note.value = "";
    modal.policySummary.replaceChildren();
    modal.warnings.replaceChildren(element("li", "rescue-review-policy__clear", "Checking account history..."));
    modal.history.replaceChildren();
    modal.overrideArea.hidden = true;
    modal.feedback.textContent = "";
    modal.approve.disabled = true;
    modal.dialog.showModal();
    try {
      const detail = await rescues.getReviewDetail(item.rescueRequestId);
      if (disposed || selected?.rescueRequestId !== item.rescueRequestId) return;
      selected = detail;
      modal.image.src = detail.completionImageUrl;
      if (!detail.rewardPolicy) throw new Error("Reward policy assessment is unavailable.");
      renderRewardPolicy(modal, detail.rewardPolicy);
    } catch (error) {
      modal.feedback.textContent = error?.message || "Account history could not be checked.";
    }
  }

  async function decide(approved) {
    if (!selected || decisionBusy) return;
    const note = modal.note.value.trim();
    if (!approved && !note) {
      modal.feedback.textContent = "Enter a reason before rejecting this completion.";
      modal.note.focus();
      return;
    }
    const overridePairLimit = !modal.overrideArea.hidden && modal.override.checked;
    const overrideReason = modal.overrideReason.value.trim();
    if (approved && selected.rewardPolicy?.requiresPairOverride && !overridePairLimit) {
      modal.feedback.textContent = "Approve and explain the pair-limit exception, or reject this completion.";
      modal.override.focus();
      return;
    }
    if (overridePairLimit && !overrideReason) {
      modal.feedback.textContent = "Enter a reason for the pair-limit exception.";
      modal.overrideReason.focus();
      return;
    }
    decisionBusy = true;
    modal.approve.disabled = modal.reject.disabled = true;
    modal.feedback.textContent = approved ? "Approving completion..." : "Rejecting completion...";
    try {
      await rescues.reviewCompletion(selected.rescueRequestId, approved, note, {
        overridePairLimit,
        overrideReason,
      });
      modal.dialog.close();
      selected = null;
      await load();
    } catch (error) {
      modal.feedback.textContent = error?.message || "The decision could not be saved.";
    } finally {
      decisionBusy = false;
      modal.reject.disabled = false;
      modal.approve.disabled = Boolean(selected?.rewardPolicy?.dailyCapWouldBeExceeded);
    }
  }

  modal.cancel.addEventListener("click", () => modal.dialog.close());
  modal.override.addEventListener("change", () => {
    modal.overrideReason.disabled = !modal.override.checked;
    if (modal.override.checked) modal.overrideReason.focus();
  });
  modal.approve.addEventListener("click", () => decide(true));
  modal.reject.addEventListener("click", () => decide(false));
  refresh.addEventListener("click", () => load());
  more.addEventListener("click", () => load({ append: true }));
  await load();

  const dispose = () => {
    disposed = true;
    modal.dialog.remove();
  };
  window.addEventListener("pagehide", dispose, { once: true });
  document.addEventListener("sos:logout", dispose, { once: true });
  return dispose;
}
