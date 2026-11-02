import { commentService } from "../services/commentService.js";

const PAGE_SIZE = 10;

function element(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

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

export function createMapComments(targetType, targetId, session) {
  const section = element("section", "map-comments");
  const disclosure = element("details", "map-comments__disclosure");
  const summary = element("summary", "map-comments__summary", "Comments");
  const count = element("span", "map-comments__count", "");
  summary.append(count);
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
  const newComments = element("button", "map-button map-button--secondary map-comments__new");
  newComments.type = "button";
  newComments.hidden = true;
  const list = element("div", "map-comments__list");
  const more = element("button", "map-button map-button--secondary map-comments__more", "View more comments");
  more.type = "button";
  more.hidden = true;
  disclosure.append(controls, status, newComments, list, more);

  const canCreate = session?.loginType === "USER" && ["Customer", "Supporter"].includes(session?.role);
  const canUseRealtime = ["Customer", "Supporter", "MapModerator"].includes(session?.role);
  if (canCreate) {
    const form = element("form", "map-comments__form");
    const input = document.createElement("textarea");
    input.name = "comment";
    input.maxLength = 1000;
    input.rows = 3;
    input.placeholder = "Write a comment";
    input.setAttribute("aria-label", "Comment content");
    const footer = element("div", "map-comments__form-footer");
    const remaining = element("small", "", "1000 characters remaining");
    const submit = element("button", "map-button", "Post comment");
    submit.type = "submit";
    submit.disabled = true;
    input.addEventListener("input", () => {
      const length = input.value.length;
      remaining.textContent = `${1000 - length} characters remaining`;
      submit.disabled = loading || !input.value.trim() || length > 1000;
    });
    footer.append(remaining, submit);
    form.append(input, footer);
    form.addEventListener("submit", async (event) => {
      event.preventDefault();
      if (submit.disabled) return;
      submit.disabled = true;
      status.textContent = "Posting comment...";
      try {
        await commentService.create(targetType, targetId, input.value);
        input.value = "";
        input.dispatchEvent(new Event("input"));
        await syncLoadedPages();
        status.textContent = "Comment posted.";
      } catch (error) {
        status.textContent = error.message || "Unable to post the comment.";
      } finally {
        submit.disabled = !input.value.trim();
      }
    });
    disclosure.append(form);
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
      const avatar = element("div", "map-comment__avatar", (comment.author?.fullName || "U").charAt(0).toUpperCase());
      if (comment.author?.avatarUrl) {
        const image = document.createElement("img");
        image.src = comment.author.avatarUrl;
        image.alt = "";
        image.addEventListener("error", () => image.remove(), { once: true });
        avatar.append(image);
      }
      const body = element("div", "map-comment__body");
      const header = element("div", "map-comment__header");
      header.append(
        element("strong", "", comment.author?.fullName || "Community member"),
        element("time", "", formatTime(comment.createdAt)),
      );
      const content = element("p", "map-comment__content", comment.content);
      body.append(header, content);
      const actions = element("div", "map-comment__actions");
      if (comment.canDelete) {
        const remove = element("button", "map-comment__action", "Delete");
        remove.type = "button";
        remove.addEventListener("click", async () => {
          const moderator = session?.role === "MapModerator";
          let reason = null;
          if (moderator) {
            reason = window.prompt("Reason for removing this comment:")?.trim();
            if (!reason) return;
          } else if (!window.confirm("Delete your comment?")) return;
          remove.disabled = true;
          try {
            await commentService.remove(comment.commentId, reason);
            applyDeletedComment(comment.commentId);
            status.textContent = "Comment deleted.";
          } catch (error) {
            status.textContent = error.message || "Unable to delete the comment.";
            remove.disabled = false;
          }
        });
        actions.append(remove);
      }
      if (comment.canReport && canCreate) {
        const report = element("button", "map-comment__action", "Report");
        report.type = "button";
        report.addEventListener("click", async () => {
          const reason = window.prompt("Why are you reporting this comment?")?.trim();
          if (!reason) return;
          report.disabled = true;
          try {
            await commentService.report(comment.commentId, reason);
            status.textContent = "Report submitted for administrator review.";
          } catch (error) {
            status.textContent = error.message || "Unable to report the comment.";
            report.disabled = false;
          }
        });
        actions.append(report);
      }
      if (session?.role === "Administrator" && Number(comment.pendingReportCount) > 0) {
        const review = element(
          "button",
          "map-comment__action",
          `Review reports (${comment.pendingReportCount})`,
        );
        review.type = "button";
        review.addEventListener("click", async () => {
          review.disabled = true;
          try {
            const response = await commentService.listPendingReports(comment.commentId);
            const reports = Array.isArray(response?.items) ? response.items : [];
            for (const pending of reports) {
              const decision = window.prompt(
                `Report by ${pending.reporterName || "community member"}:\n${pending.reason}\n\nEnter valid or invalid:`,
              )?.trim().toLowerCase();
              if (!decision) continue;
              if (!["valid", "invalid"].includes(decision)) {
                status.textContent = "A report decision must be valid or invalid.";
                continue;
              }
              const note = window.prompt("Required administrator review note:")?.trim();
              if (!note) {
                status.textContent = "Review notes are required to conclude a report.";
                continue;
              }
              await commentService.reviewReport(pending.reportId, decision, note);
            }
            await load(1, false);
            status.textContent = "Report review updated. Delete the comment separately if it violates policy.";
          } catch (error) {
            status.textContent = error.message || "Unable to review comment reports.";
            review.disabled = false;
          }
        });
        actions.append(review);
      }
      if (actions.hasChildNodes()) body.append(actions);
      item.append(avatar, body);
      list.append(item);
    });
    more.hidden = page >= totalPages;
  }

  async function load(requestedPage, append) {
    if (loading) return;
    loading = true;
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
      if (!append) newCommentCount = 0;
      loaded = true;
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
      }
    }
  }

  function updateRealtimeSummary() {
    count.textContent = loaded ? ` (${totalCount})` : "";
    newComments.hidden = newCommentCount < 1;
    newComments.textContent = newCommentCount === 1
      ? "1 new comment – click to view"
      : `${newCommentCount} new comments – click to view`;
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
    if (sort === "newest") newCommentCount += 1;
    updateRealtimeSummary();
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
      if (!section.isConnected) stopWatchingRealtime();
    });
    removalObserver.observe(document.documentElement, { childList: true, subtree: true });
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
        newCommentCount = 0;
        render();
        window.scrollTo(0, scrollY);
      } catch (error) {
        if (requestGeneration === generation) {
          status.textContent = error.message || "Unable to synchronize comments.";
        }
      }
    })().finally(() => { realtimeSyncPromise = null; });
    return realtimeSyncPromise;
  }

  disclosure.addEventListener("toggle", () => {
    if (disclosure.open) {
      if (canUseRealtime) startWatchingRealtime();
      if (!loaded) void load(1, false);
    } else {
      stopWatchingRealtime();
    }
  });
  sortSelect.addEventListener("change", () => {
    sort = sortSelect.value;
    comments = [];
    void load(1, false);
  });
  more.addEventListener("click", () => void load(page + 1, true));
  newComments.addEventListener("click", () => void syncLoadedPages());
  section.destroy = stopWatchingRealtime;
  return section;
}
