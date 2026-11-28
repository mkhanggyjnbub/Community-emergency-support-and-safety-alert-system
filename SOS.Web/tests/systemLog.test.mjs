// @vitest-environment jsdom
import { test, expect, vi, beforeEach, afterEach } from 'vitest';
import { readFileSync, existsSync } from 'node:fs';
vi.mock('../js/services/systemLogService.js',()=>({systemLogService:{requireAccess:vi.fn(),list:vi.fn()},vietnamToday:()=> '2026-11-09',addDays:(d,n)=>new Date(Date.parse(`${d}T00:00:00Z`)+n*86400000).toISOString().slice(0,10)}));
import {systemLogService as service} from '../js/services/systemLogService.js';
import {mountSystemLog,activityTime} from '../js/pages/system-log.js';
const item={id:'log',createdAt:'2026-11-09T01:00:00Z',actorName:'<img onerror=alert(1)>',actorRole:'Supporter',actionCode:'SOS_CREATED',entityType:'sos_request',entityId:'target',requestId:'request',result:'success'};
const settle=async()=>{await new Promise(r=>setTimeout(r,0));};
beforeEach(()=>{vi.clearAllMocks();document.body.innerHTML=readFileSync(existsSync('SOS.Web/pages/system-log/system-log.html')?'SOS.Web/pages/system-log/system-log.html':'pages/system-log/system-log.html','utf8').replace(/<script[^>]*>[\s\S]*?<\/script>/g,'');service.requireAccess.mockResolvedValue();service.list.mockResolvedValue({items:[item],totalCount:1});document.querySelector('dialog').showModal=vi.fn();document.querySelector('dialog').close=vi.fn();});
afterEach(()=>{window.dispatchEvent(new Event('pagehide'));document.body.replaceChildren();});

test('name and role have separate columns; activity code is only shown in detail and the whole row opens it', async () => {
  service.list.mockResolvedValue({ items: [{ ...item, actionCode: 'CHECKPOINT_CREATED', entityType: 'checkpoint' }], totalCount: 1 });
  await mountSystemLog();
  expect([...document.querySelectorAll('thead th')].map(c => c.textContent)).toEqual(['Time','Name','Role','Activity','Target','Result']);
  const row = document.querySelector('#activityRows tr');
  expect(row.children).toHaveLength(6);
  expect(row.children[1].textContent).toBe(item.actorName);
  expect(row.children[2].textContent).toBe('Supporter');
  expect(row.children[3].textContent).toBe('Checkpoint created');
  expect(row.textContent).not.toContain('CHECKPOINT_CREATED');
  row.children[3].click();
  expect(document.querySelector('dialog').showModal).toHaveBeenCalledTimes(1);
  expect(document.getElementById('activityDetailBody').textContent).toContain('CHECKPOINT_CREATED');
  row.querySelector('button').click();
  expect(document.querySelector('dialog').showModal).toHaveBeenCalledTimes(2);
});
test('Admin log list filters dates and safely renders actor and detail',async()=>{await mountSystemLog();expect(service.list).toHaveBeenCalledWith(expect.objectContaining({from:'2026-11-03',to:'2026-11-09',page:1}));expect(document.querySelector('#activityRows img')).toBeNull();expect(document.getElementById('activityRows').textContent).toContain('SOS created');document.querySelector('#activityRows button').click();expect(document.querySelector('dialog').showModal).toHaveBeenCalled();expect(document.getElementById('activityDetailBody').textContent).toContain('request');expect(activityTime(item.createdAt)).toContain('08:00:00');});
test('denied access never loads log data; errors provide retry and failed rows have a badge',async()=>{service.requireAccess.mockRejectedValueOnce(new Error('You do not have permission.'));await mountSystemLog();expect(service.list).not.toHaveBeenCalled();service.list.mockRejectedValueOnce(new Error('Unavailable'));await mountSystemLog();expect(document.getElementById('activityRetry').hidden).toBe(false);service.list.mockResolvedValueOnce({items:[{...item,result:'denied'}],totalCount:1});document.getElementById('activityRetry').click();await settle();expect(document.querySelector('[data-result="denied"]')).not.toBeNull();});
