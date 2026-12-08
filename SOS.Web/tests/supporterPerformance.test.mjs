import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "loads supporter performance and paged point history": "[UT581-01] GetHistory_LoadsSupporterPerformanceAndPagedPointHistory_LoadsSupporterPerformanceAndPagedPointHistory",
  "administrator updates support points with an audit reason": "[UT585-01] UpdatePoints_SupportPointsWithAnAuditReason_UpdatesSupportPointsWithAnAuditReason",
  "supporter requests restoration for a deduction": "[UT583-01] RequestRestore_SupporterRequestsRestorationForADeduction_SupporterRequestsRestorationForADeduction",
  "administrator lists and opens Support Point restore requests": "[UT582-01] GetRestoreRequests_AdministratorListsAndOpensSupportPointRestoreRequests_AdministratorListsAndOpensSupportPointRestoreRequests",
  "administrator reviews a Support Point restore request": "[UT584-01] ReviewRestoreRequest_AdministratorReviewsASupportPointRestoreRequest_AdministratorReviewsASupportPointRestoreRequest",
  "rejecting a Support Point restore request omits restored points": "[UT584-02] ReviewRestoreRequest_RejectingASupportPointRestoreRequestOmitsRestoredPoints_RejectingASupportPointRestoreRequestOmitsRestoredPoints",
  "penalty appeal detail and submission use the current user endpoints": "[UT556-01] MineDetail_PenaltyAppealDetailAndSubmissionUseTheCurrentUserEndpoints_PenaltyAppealDetailAndSubmissionUseTheCurrentUserEndpoints"
};

import { test } from 'vitest';
import assert from 'node:assert/strict';

const values = new Map([['accessToken', 'token']]);
globalThis.window = {
  location: new URL('http://localhost:8080/'),
  localStorage: { getItem: key => values.get(key) ?? null, setItem() {}, removeItem() {} },
};
const { supporterPerformanceService } = await import('../js/services/supporterPerformanceService.js');
const json = data => new Response(JSON.stringify({ success: true, data }), { status: 200, headers: { 'Content-Type': 'application/json' } });

test(reportCaseTitle('loads supporter performance and paged point history', reportTitles), async () => {
  const urls = [];
  globalThis.fetch = async url => {
    urls.push(new URL(url));
    return urls.length === 1
      ? json({ userId: 'supporter-1', supportPoints: 40, completedTasks: 4 })
      : json({ items: [], pageNumber: 1, totalPages: 0 });
  };
  const performance = await supporterPerformanceService.getPerformance('supporter-1');
  const history = await supporterPerformanceService.getHistory({ targetUserId: 'supporter-1' });
  assert.equal(performance.supportPoints, 40);
  assert.equal(urls[0].pathname, '/api/supporter-performance');
  assert.equal(urls[1].pathname, '/api/supporter-performance/history');
  assert.deepEqual(history.items, []);
});

test(reportCaseTitle('administrator updates support points with an audit reason', reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => { request = { url, options }; return json({ pointDelta: 10, balanceAfter: 50 }); };
  const result = await supporterPerformanceService.updatePoints({
    targetUserId: 'supporter-1', pointDelta: 10, reason: 'Manual reward correction', idempotencyKey: 'update-1',
  });
  assert.equal(new URL(request.url).pathname, '/api/supporter-performance/points');
  assert.equal(request.options.method, 'POST');
  assert.equal(result.balanceAfter, 50);
});

test(reportCaseTitle('supporter requests restoration for a deduction', reportTitles), async () => {
  let body;
  globalThis.fetch = async (_url, options) => { body = JSON.parse(options.body); return json({ status: 'pending' }); };
  await supporterPerformanceService.requestRestore('history-1', 'This deduction should be reviewed.');
  assert.deepEqual(body, { supportPointHistoryId: 'history-1', requestContent: 'This deduction should be reviewed.' });
});

test(reportCaseTitle('administrator lists and opens Support Point restore requests', reportTitles), async () => {
  const urls = [];
  globalThis.fetch = async url => {
    urls.push(new URL(url));
    return urls.length === 1
      ? json({ items: [], pageNumber: 2, totalPages: 3, totalItems: 20 })
      : json({ restoreRequestId: 'request/1', status: 'pending', deductedPoints: 10 });
  };

  const list = await supporterPerformanceService.getRestoreRequests({
    requesterUserId: 'supporter-1', status: 'pending', pageNumber: 2, pageSize: 10,
  });
  const detail = await supporterPerformanceService.getRestoreRequestById('request/1');

  assert.equal(urls[0].pathname, '/api/supporter-performance/restore-requests');
  assert.equal(urls[0].searchParams.get('requesterUserId'), 'supporter-1');
  assert.equal(urls[0].searchParams.get('status'), 'pending');
  assert.equal(urls[0].searchParams.get('pageNumber'), '2');
  assert.equal(urls[1].pathname, '/api/supporter-performance/restore-requests/request%2F1');
  assert.equal(list.totalPages, 3);
  assert.equal(detail.deductedPoints, 10);
});

test(reportCaseTitle('administrator reviews a Support Point restore request', reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url: new URL(url), options, body: JSON.parse(options.body) };
    return json({ restoreRequestId: 'request-1', status: 'approved', restoredPoints: 7 });
  };

  const result = await supporterPerformanceService.reviewRestoreRequest('request-1', {
    decision: 'APPROVED',
    restoredPoints: 7,
    reviewNote: ' The deduction was applied incorrectly. ',
  });

  assert.equal(request.url.pathname, '/api/supporter-performance/restore-requests/request-1/review');
  assert.equal(request.options.method, 'POST');
  assert.deepEqual(request.body, {
    decision: 'approved',
    restoredPoints: 7,
    reviewNote: 'The deduction was applied incorrectly.',
  });
  assert.equal(result.status, 'approved');
});

test(reportCaseTitle('rejecting a Support Point restore request omits restored points', reportTitles), async () => {
  let body;
  globalThis.fetch = async (_url, options) => {
    body = JSON.parse(options.body);
    return json({ status: 'rejected', restoredPoints: null });
  };

  await supporterPerformanceService.reviewRestoreRequest('request-1', {
    decision: 'rejected',
    restoredPoints: 99,
    reviewNote: 'The original deduction is valid.',
  });

  assert.deepEqual(body, {
    decision: 'rejected',
    restoredPoints: null,
    reviewNote: 'The original deduction is valid.',
  });
});

test(reportCaseTitle('penalty appeal detail and submission use the current user endpoints', reportTitles), async () => {
  const { penaltyAppealService } = await import('../js/services/penaltyAppealService.js');
  const requests = [];
  globalThis.fetch = async (url, options) => {
    requests.push([new URL(url).pathname, options.method, options.body]);
    return json({ status: options.method === 'POST' ? 'pending' : 'available' });
  };

  assert.equal((await penaltyAppealService.mineDetail('decision-1')).status, 'available');
  assert.equal((await penaltyAppealService.submitMine('decision-1', 'Please review this.')).status, 'pending');
  assert.deepEqual(requests.map(([path, method]) => [path, method]), [
    ['/api/penalty-appeals/mine/decision-1', 'GET'],
    ['/api/penalty-appeals/mine/decision-1', 'POST'],
  ]);
  assert.deepEqual(JSON.parse(requests[1][2]), { reason: 'Please review this.' });
});
