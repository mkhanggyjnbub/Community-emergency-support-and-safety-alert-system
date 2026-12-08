import { attachBasicProfilePreview, mapCreatorProfileLoader } from './sosUserProfile.js';
import { openReportForm } from "./reportForm.js?v=20261119.2";
import { commentService } from "../services/commentService.js";
import { confirmAction, promptAction, showToast } from "./systemDialog.js";
import { credibilityAccessErrorMessage } from "../utils/credibilityAccessError.js";

const PAGE_SIZE = 10;

function element(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

function svgIcon(pathData) {
  const namespace = "http://www.w3.org/2000/svg";
  const icon = document.createElementNS(namespace, "svg");
  icon.setAttribute("viewBox", "0 0 24 24");
  icon.setAttribute("aria-hidden", "true");
  icon.setAttribute("focusable", "false");
  const path = document.createElementNS(namespace, "path");
  path.setAttribute("d", pathData);
  path.setAttribute("fill", "none");
  path.setAttribute("stroke", "currentColor");
  path.setAttribute("stroke-linecap", "round");
  path.setAttribute("stroke-linejoin", "round");
  path.setAttribute("stroke-width", "2");
  icon.append(path);
  return icon;
}

function iconButton(label, pathData, className) {
  const button = element("button", className);
  button.type = "button";
  button.title = label;
  button.setAttribute("aria-label", label);
  button.append(svgIcon(pathData));
  return button;
}

const ICON_PATHS = {
  chevron: "m6 9 6 6 6-6",
  send: "m22 2-7 20-4-9-9-4Zm0 0L11 13",
  trash: "M3 6h18M8 6V4h8v2m3 0-1 14H6L5 6m5 4v6m4-6v6",
  flag: "M5 21V4m0 0c5-3 9 3 14 0v10c-5 3-9-3-14 0",
};

function formatTime(value) {
  const date = new Date(value);
  return Number.isNaN(date.getTime())
    ? ""
    : new Intl.DateTimeFormat("en-US", { dateStyle: "medium", timeStyle: "short" }).format(date);
}

function requestCommentRealtime(action, targetType, targetId) {
  return new Promise((resolve, reject) => {
    document.dispatchEvent(new CustomEvent(`sos:comment-${action}-request`, {
      detail: { targetType, targetId, resolve, reject },
    }));
  });
}

export function createMapComments(targetType, targetId, session, access = {}) {
  const section = element("section", "map-comments");
  const disclosure = element("details", "map-comments__disclosure");
  const summary = element("summary", "map-comments__summary");
  const summaryLabel = element("span", "map-comments__summary-label", "Comments");
  const count = element("span", "map-comments__count", "");
  const chevron = element("span", "map-comments__chevron");
  chevron.append(svgIcon(ICON_PATHS.chevron));
  summary.append(summaryLabel, count, chevron);
  disclosure.append(summary);
  section.append(disclosure);

  let loaded = false;
  let loading = false;
  let page = 1;
  let totalPages = 0;
  let sort = "newest";
  let generation = 0;
  let comments = [];
  let totalCount = 0;
  let newCommentCount = 0;
  let watchingRealtime = false;
  let joinedRealtime = false;
  let realtimeSyncPromise = null;
  let removalObserver = null;
  const seenRealtimeEvents = new Set();
  const processedDeletedCommentIds = new Set();

  const controls = element("div", "map-comments__controls");
  const sortLabel = element("label", "map-comments__sort");
  sortLabel.append(document.createTextNode("Sort "));
  const sortSelect = document.createElement("select");
  [["newest", "Newest first"], ["oldest", "Oldest first"]].forEach(([value, label]) => {
    const option = document.createElement("option");
    option.value = value;
    option.textContent = label;
    sortSelect.append(option);
  });
  sortLabel.append(sortSelect);
  controls.append(sortLabel);
  const status = element("p", "map-comments__status");
  status.setAttribute("role", "status");
  const accessHint = element("p", "map-comments__access");
  const renderAccessHint = (decision) => {
    const maximum = Number(decision?.maxUsage);
    const remaining = Number(decision?.remainingUsage);
    const windowMinutes = Number(decision?.windowMinutes);
    if (decision?.isAllowed !== true
        || !Number.isFinite(maximum) || maximum <= 0
        || !Number.isFinite(remaining) || remaining < 0
        || !Number.isFinite(windowMinutes) || windowMinutes <= 0) {
      accessHint.hidden = true;
      accessHint.textContent = "";
      return;
    }
    const reset = decision.resetAt
      ? ` Resets ${new Date(decision.resetAt).toLocaleString()}.`
      : "";
    accessHint.textContent = `${remaining} of ${maximum} comments remain in the current quota window.${reset}`;
    accessHint.hidden = false;
  };
  const list = element("div", "map-comments__list");
  const more = element("button", "map-button map-button--secondary map-comments__more", "View more comments");
  more.type = "button";
  more.hidden = true;
  renderAccessHint(access.accessDecision);
  disclosure.append(controls, accessHint, status, list, more);

  const canCreate = session?.loginType === "USER" && ["Customer", "Supporter"].includes(session?.role);
  const commentAccess = access.accessDecision;
  const commentRestricted = commentAccess?.isAllowed === false;
  const restrictionMessage = commentRestricted
    ? commentAccess.message || (`Creating comments requires at least ${commentAccess.requiredScore || 20} credibility points.`
      + (Number.isFinite(Number(access.currentScore)) ? ` Current score: ${Number(access.currentScore)}.` : ""))
    : "";
  const canUseRealtime = ["Customer", "Supporter", "MapModerator"].includes(session?.role);
  let composerForm = null;
  let composerPanel = null;
  let stopComposerCountdown = () => {};
  let refreshComposerSubmit = () => {};
  if (canCreate) {
    const form = element("form", "map-comments__form");
    composerForm = form;
    const inputShell = element("div", "map-comments__input-shell");
    const input = document.createElement("textarea");
    input.name = "comment";
    input.maxLength = 1000;
    input.rows = 2;
    input.placeholder = "Write a comment";
    input.setAttribute("aria-label", "Comment content");
    input.readOnly = commentRestricted;
    if (commentRestricted) {
      input.placeholder = "Comments are locked by your credibility score";
      input.addEventListener("focus", () => { status.textContent = restrictionMessage; });
    }
    const remaining = element("small", "map-comments__counter", "0/1000");
    const submit = iconButton("Post comment", ICON_PATHS.send, "map-comments__send");
    submit.type = "submit";
    submit.disabled = true;
    let posting = false;
    let cooldownUntil = 0;
    let cooldownTimer = null;

    const updateSubmitState = () => {
      const seconds = Math.max(0, Math.ceil((cooldownUntil - Date.now()) / 1000));
      const coolingDown = seconds > 0;
      submit.disabled = commentRestricted || posting || loading || coolingDown || !input.value.trim() || input.value.length > 1000;
      submit.classList.toggle("map-comments__send--countdown", coolingDown);
      submit.replaceChildren(coolingDown
        ? document.createTextNode(`Wait ${seconds}s`)
        : svgIcon(ICON_PATHS.send));
      submit.title = coolingDown ? `Please wait ${seconds} seconds` : "Post comment";
      submit.setAttribute("aria-label", submit.title);
      if (!coolingDown && cooldownTimer) {
        clearInterval(cooldownTimer);
        cooldownTimer = null;
      }
    };
    refreshComposerSubmit = updateSubmitState;

    const startCooldown = (seconds) => {
      const duration = Math.max(1, Math.ceil(Number(seconds) || 10));
      cooldownUntil = Math.max(cooldownUntil, Date.now() + duration * 1000);
      if (!cooldownTimer) cooldownTimer = setInterval(updateSubmitState, 250);
      updateSubmitState();
    };
    stopComposerCountdown = () => {
      if (cooldownTimer) clearInterval(cooldownTimer);
      cooldownTimer = null;
    };
    input.addEventListener("input", () => {
      const length = input.value.length;
      remaining.textContent = `${length}/1000`;
      updateSubmitState();
    });
    inputShell.append(input, remaining, submit);
    form.append(inputShell);
    if (commentRestricted) status.textContent = restrictionMessage;
    form.addEventListener("submit", async (event) => {
      event.preventDefault();
      if (submit.disabled || posting) return;
      posting = true;
      updateSubmitState();
      status.textContent = "Posting comment...";
      try {
        const created = await commentService.create(targetType, targetId, input.value);
        const updatedAccess = await access.onUsageRecorded?.();
        if (updatedAccess) renderAccessHint(updatedAccess);
        startCooldown(created?.cooldownSeconds || 10);
        input.value = "";
        input.dispatchEvent(new Event("input"));
        await syncLoadedPages();
        status.textContent = created?.status === "hidden"
          ? "Your comment was saved but hidden for violating community guidelines."
          : "Comment posted.";
      } catch (error) {
        const credibilityMessage = credibilityAccessErrorMessage(error);
        if (credibilityMessage) {
          status.textContent = credibilityMessage;
        } else if (error.status === 429) {
          const seconds = error.retryAfter || 1;
          startCooldown(seconds);
          status.textContent = `You are posting comments too quickly. Please try again in ${seconds} ${seconds === 1 ? "second" : "seconds"}.`;
        } else if (error.status === 409 && error.code === "DUPLICATE_COMMENT") {
          status.textContent = "You already submitted this comment at this location. Please edit it before trying again.";
        } else {
          status.textContent = error.message || "Unable to post the comment.";
        }
      } finally {
        posting = false;
        updateSubmitState();
      }
    });
    disclosure.append(form);
  }

  function positionComposer() {
    if (!composerForm || !composerPanel || !composerForm.isConnected) return;
    const bounds = composerPanel.getBoundingClientRect();
    const horizontalInset = Math.min(16, Math.max(8, bounds.width * 0.04));
    composerForm.style.left = `${Math.max(0, bounds.left + horizontalInset)}px`;
    composerForm.style.width = `${Math.max(0, bounds.width - horizontalInset * 2)}px`;
  }

  function mountComposer() {
    if (!composerForm) return;
    composerPanel = section.closest(".map-detail-panel");
    if (!composerPanel) return;
    document.body.append(composerForm);
    positionComposer();
    window.addEventListener("resize", positionComposer);
    requestAnimationFrame(positionComposer);
  }

  function unmountComposer({ remove = false } = {}) {
    if (!composerForm) return;
    window.removeEventListener("resize", positionComposer);
    composerPanel = null;
    composerForm.style.removeProperty("left");
    composerForm.style.removeProperty("width");
    if (remove || !section.isConnected) {
      stopComposerCountdown();
      composerForm.remove();
    }
    else disclosure.append(composerForm);
  }

  function render() {
    list.replaceChildren();
    updateRealtimeSummary();
    if (!comments.length) {
      more.hidden = true;
      if (loaded && !loading) list.append(element("p", "map-comments__empty", "No comments yet."));
      return;
    }
    comments.forEach((comment) => {
      const item = element("article", "map-comment");
      const isOwnComment = session?.loginType === "USER"
        && String(comment.author?.userId || "").toLowerCase() === String(session?.userId || "").toLowerCase();
      if (isOwnComment) item.classList.add("map-comment--mine");
      const profile = { ...comment.author, role: comment.author?.userType };
      const loadProfile = mapCreatorProfileLoader("comment", comment.commentId, session);
      const avatar = element(profile.fullName ? "button" : "div", "map-comment__avatar", (profile.fullName || "U").charAt(0).toUpperCase());
      if (profile.fullName) {
        avatar.type = "button";
        avatar.setAttribute("aria-label", `View profile of ${profile.fullName}`);
      }
      if (comment.author?.avatarUrl) {
        const image = document.createElement("img");
        image.src = comment.author.avatarUrl;
        image.alt = "";
        image.addEventListener("error", () => image.remove(), { once: true });
        avatar.append(image);
      }
      const body = element("div", "map-comment__body");
      const header = element("div", "map-comment__header");
      const author = element("div", "map-comment__author");
      if (profile.fullName) {
        const authorButton = element("button", "basic-profile-name", profile.fullName);
        authorButton.type = "button";
        author.append(attachBasicProfilePreview(authorButton, profile, loadProfile));
      } else {
        author.append(element("strong", "", "Community member"));
      }
      const metadata = element("div", "map-comment__metadata");
      metadata.append(element("time", "", formatTime(comment.createdAt)));
      const inlineActions = element("div", "map-comment__inline-actions");
      const content = element("p", "map-comment__content", comment.content);
      const actions = element("div", "map-comment__actions");
      const remove = isOwnComment
        ? iconButton("Delete comment", ICON_PATHS.trash, "map-comment__icon-action map-comment__icon-action--delete")
        : element("button", "map-comment__action", "Delete");
      if (comment.canDelete) {
        remove.type = "button";
        remove.addEventListener("click", async () => {
          const moderator = session?.role === "MapModerator";
          let reason = null;
          if (moderator) {
            reason = await promptAction({
              title: "Remove this community comment?",
              message: "Explain why this comment should no longer appear on the map.",
              label: "Removal reason",
              placeholder: "For example: personal information, harassment, or unrelated content",
              confirmLabel: "Remove comment",
              tone: "danger",
            });
            if (!reason) return;
          } else if (!await confirmAction({
            title: "Delete your comment?",
            message: "This comment will be removed from the community map discussion.",
            detail: "This action cannot be undone.",
            confirmLabel: "Delete comment",
          })) return;
          remove.disabled = true;
          try {
            await commentService.remove(comment.commentId, reason);
            applyDeletedComment(comment.commentId);
            status.textContent = "Comment deleted.";
            showToast({
              title: moderator ? "Comment removed" : "Comment deleted",
              message: moderator
                ? "The comment is no longer visible in the map discussion."
                : "Your comment has been removed from the map discussion.",
            });
          } catch (error) {
            status.textContent = error.message || "Unable to delete the comment.";
            remove.disabled = false;
          }
        });
        if (isOwnComment) inlineActions.append(remove);
        else actions.append(remove);
      }
      if (comment.canReport && canCreate) {
        const report = iconButton("Report comment", ICON_PATHS.flag, "map-comment__icon-action");
        report.addEventListener("click", () => openReportForm({ targetType: "comment", targetId: comment.commentId, name: "Comment" }, report));
        inlineActions.append(report);
      }
      if (inlineActions.hasChildNodes()) metadata.append(inlineActions);
      author.append(metadata);
      header.append(author);
      body.append(header, content);
      if (['Administrator', 'Dispatcher', 'MapModerator'].includes(session?.role) && Number(comment.pendingReportCount) > 0) {
        const review = element(
          "button",
          "map-comment__action",
          `Review reports (${comment.pendingReportCount})`,
        );
        review.type = "button";
        review.addEventListener("click", () => {
          window.open(new URL('../../pages/report/report-management.html', import.meta.url).href, '_blank', 'noopener');
        });
        actions.append(review);
      }
      if (actions.hasChildNodes()) body.append(actions);
      item.append(attachBasicProfilePreview(avatar, profile, loadProfile), body);
      list.append(item);
    });
    more.hidden = page >= totalPages;
  }

  async function load(requestedPage, append) {
    if (loading) return;
    loading = true;
    const pendingRealtimeAtStart = newCommentCount;
    let requestSucceeded = false;
    const requestGeneration = ++generation;
    status.textContent = requestedPage === 1 ? "Loading comments..." : "Loading more comments...";
    more.disabled = true;
    try {
      const response = await commentService.list(targetType, targetId, {
        page: requestedPage,
        pageSize: PAGE_SIZE,
        sort,
      });
      if (requestGeneration !== generation || !section.isConnected) return;
      const incoming = Array.isArray(response?.items) ? response.items : [];
      comments = deduplicateComments(append ? [...comments, ...incoming] : incoming);
      page = response?.page || requestedPage;
      totalPages = response?.totalPages || 0;
      totalCount = Number(response?.totalCount ?? comments.length);
      if (!append) {
        newCommentCount = Math.max(0, newCommentCount - pendingRealtimeAtStart);
      }
      loaded = true;
      requestSucceeded = true;
      status.textContent = "";
      render();
    } catch (error) {
      if (requestGeneration === generation && section.isConnected) {
        status.textContent = error.message || "Unable to load comments.";
        const retry = element("button", "map-comment__action", "Retry");
        retry.type = "button";
        retry.addEventListener("click", () => load(requestedPage, append), { once: true });
        status.append(document.createTextNode(" "), retry);
      }
    } finally {
      if (requestGeneration === generation) {
        loading = false;
        more.disabled = false;
        refreshComposerSubmit();
        if (requestSucceeded && newCommentCount > 0) void syncLoadedPages();
      }
    }
  }

  function updateRealtimeSummary() {
    count.textContent = loaded ? ` (${totalCount})` : "";
  }

  function deduplicateComments(values) {
    const ids = new Set();
    return values.filter((comment) => comment?.commentId && !ids.has(comment.commentId) && ids.add(comment.commentId));
  }

  function rememberRealtimeEvent(kind, change) {
    const key = `${kind}:${change?.eventId || ""}:${change?.commentId || ""}`;
    if (seenRealtimeEvents.has(key)) return false;
    seenRealtimeEvents.add(key);
    if (seenRealtimeEvents.size > 200) seenRealtimeEvents.delete(seenRealtimeEvents.values().next().value);
    return true;
  }

  function matchesTarget(change) {
    return change
      && String(change.targetType || "").toLowerCase() === targetType.toLowerCase()
      && String(change.targetId || "").toLowerCase() === targetId.toLowerCase();
  }

  function applyDeletedComment(commentId) {
    if (!commentId || processedDeletedCommentIds.has(commentId)) return;
    processedDeletedCommentIds.add(commentId);
    const scrollY = window.scrollY;
    comments = comments.filter((comment) => comment.commentId !== commentId);
    totalCount = Math.max(0, totalCount - 1);
    totalPages = totalCount === 0 ? 0 : Math.ceil(totalCount / PAGE_SIZE);
    render();
    window.scrollTo(0, scrollY);
  }

  function handleCommentCreated(event) {
    const change = event.detail;
    if (!watchingRealtime || !matchesTarget(change)
        || !rememberRealtimeEvent("created", change)
        || comments.some((comment) => comment.commentId === change.commentId)) return;
    totalCount += 1;
    totalPages = Math.ceil(totalCount / PAGE_SIZE);
    newCommentCount += 1;
    updateRealtimeSummary();
    void syncLoadedPages();
  }

  function handleCommentDeleted(event) {
    const change = event.detail;
    if (!watchingRealtime || !matchesTarget(change)
        || !rememberRealtimeEvent("deleted", change)) return;
    applyDeletedComment(change.commentId);
  }

  async function joinRealtime() {
    if (!watchingRealtime) return;
    try {
      await requestCommentRealtime("join", targetType, targetId);
      if (watchingRealtime) joinedRealtime = true;
      else await requestCommentRealtime("leave", targetType, targetId);
    } catch {
      joinedRealtime = false;
      // The REST view remains usable and reconnect will retry the subscription.
    }
  }

  function startWatchingRealtime() {
    if (watchingRealtime) return;
    watchingRealtime = true;
    document.addEventListener("sos:comment-created", handleCommentCreated);
    document.addEventListener("sos:comment-deleted", handleCommentDeleted);
    document.addEventListener("sos:comment-reconnected", handleRealtimeReconnect);
    removalObserver = new MutationObserver(() => {
      if (!section.isConnected) {
        unmountComposer({ remove: true });
        stopWatchingRealtime();
      } else if (composerPanel && !composerPanel.classList.contains("is-open")) {
        unmountComposer();
        stopWatchingRealtime();
      }
    });
    removalObserver.observe(document.documentElement, { childList: true, subtree: true });
    if (composerPanel) {
      removalObserver.observe(composerPanel, { attributes: true, attributeFilter: ["class"] });
    }
    void joinRealtime();
  }

  function stopWatchingRealtime() {
    if (!watchingRealtime) return;
    watchingRealtime = false;
    document.removeEventListener("sos:comment-created", handleCommentCreated);
    document.removeEventListener("sos:comment-deleted", handleCommentDeleted);
    document.removeEventListener("sos:comment-reconnected", handleRealtimeReconnect);
    removalObserver?.disconnect();
    removalObserver = null;
    if (joinedRealtime) void requestCommentRealtime("leave", targetType, targetId).catch(() => {});
    joinedRealtime = false;
  }

  function handleRealtimeReconnect() {
    if (!watchingRealtime) return;
    joinedRealtime = false;
    void joinRealtime().then(() => syncLoadedPages());
  }

  function syncLoadedPages() {
    if (realtimeSyncPromise) return realtimeSyncPromise;
    if (!loaded || loading) return Promise.resolve();
    const pagesToLoad = Math.max(1, page);
    const pendingRealtimeAtStart = newCommentCount;
    let synchronized = false;
    const requestGeneration = ++generation;
    realtimeSyncPromise = (async () => {
      const merged = [];
      let latest = null;
      try {
        for (let requestedPage = 1; requestedPage <= pagesToLoad; requestedPage += 1) {
          const response = await commentService.list(targetType, targetId, {
            page: requestedPage,
            pageSize: PAGE_SIZE,
            sort,
          });
          if (requestGeneration !== generation || !section.isConnected) return;
          latest = response;
          merged.push(...(Array.isArray(response?.items) ? response.items : []));
          if (requestedPage >= Number(response?.totalPages || 0)) break;
        }
        if (!latest || requestGeneration !== generation) return;
        const scrollY = window.scrollY;
        comments = deduplicateComments(merged);
        page = Number(latest.page || pagesToLoad);
        totalPages = Number(latest.totalPages || 0);
        totalCount = Number(latest.totalCount ?? comments.length);
        newCommentCount = Math.max(0, newCommentCount - pendingRealtimeAtStart);
        synchronized = true;
        render();
        window.scrollTo(0, scrollY);
      } catch (error) {
        if (requestGeneration === generation) {
          status.textContent = error.message || "Unable to synchronize comments.";
        }
      }
    })().finally(() => {
      realtimeSyncPromise = null;
      if (synchronized && newCommentCount > 0) void syncLoadedPages();
    });
    return realtimeSyncPromise;
  }

  disclosure.addEventListener("toggle", () => {
    if (disclosure.open) {
      mountComposer();
      if (canUseRealtime) startWatchingRealtime();
      if (!loaded) void load(1, false);
    } else {
      unmountComposer();
      stopWatchingRealtime();
    }
  });
  sortSelect.addEventListener("change", () => {
    sort = sortSelect.value;
    comments = [];
    void load(1, false);
  });
  more.addEventListener("click", () => void load(page + 1, true));
  section.destroy = () => {
    stopComposerCountdown();
    stopWatchingRealtime();
  };
  return section;
}
