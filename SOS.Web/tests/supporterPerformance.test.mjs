import test from 'node:test';
import assert from 'node:assert/strict';

const values = new Map([['accessToken', 'token']]);
globalThis.window = {
  location: new URL('http://localhost:8080/'),
  localStorage: { getItem: key => values.get(key) ?? null, setItem() {}, removeItem() {} },
};
const { supporterPerformanceService } = await import('../js/services/supporterPerformanceService.js');
const json = data => new Response(JSON.stringify({ success: true, data }), { status: 200, headers: { 'Content-Type': 'application/json' } });

test('loads supporter performance and paged point history', async () => {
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

test('administrator updates support points with an audit reason', async () => {
  let request;
  globalThis.fetch = async (url, options) => { request = { url, options }; return json({ pointDelta: 10, balanceAfter: 50 }); };
  const result = await supporterPerformanceService.updatePoints({
    targetUserId: 'supporter-1', pointDelta: 10, reason: 'Manual reward correction', idempotencyKey: 'update-1',
  });
  assert.equal(new URL(request.url).pathname, '/api/supporter-performance/points');
  assert.equal(request.options.method, 'POST');
  assert.equal(result.balanceAfter, 50);
});

test('supporter requests restoration for a deduction', async () => {
  let body;
  globalThis.fetch = async (_url, options) => { body = JSON.parse(options.body); return json({ status: 'pending' }); };
  await supporterPerformanceService.requestRestore('history-1', 'This deduction should be reviewed.');
  assert.deepEqual(body, { supportPointHistoryId: 'history-1', requestContent: 'This deduction should be reviewed.' });
});
