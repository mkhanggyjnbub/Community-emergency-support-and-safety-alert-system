// @vitest-environment jsdom
import { afterEach, beforeEach, test, expect, vi } from 'vitest';
vi.mock('../js/services/ekycService.js',()=>({ekycService:{requireAccess:vi.fn(),configuration:vi.fn(),latest:vi.fn(),get:vi.fn(),create:vi.fn(),submit:vi.fn(),reviews:vi.fn(),review:vi.fn()}}));
import { ekycService } from '../js/services/ekycService.js';
import { mountEkyc, renderEkycResult } from '../js/pages/ekyc.js';
beforeEach(()=>{vi.clearAllMocks();ekycService.requireAccess.mockResolvedValue({role:'Customer'});ekycService.configuration.mockResolvedValue({available:true,demoOnly:true,consentVersion:'v1',notice:'Test privacy notice'});ekycService.latest.mockResolvedValue(null);});
afterEach(()=>{window.dispatchEvent(new Event('pagehide'));document.body.replaceChildren();});
const result={verificationId:'session',provider:'Mock',processingState:'completed',decisionState:'demo_only',checkOutcome:'DemoOnly',guidance:'Demo only. Not an identity approval.',steps:[{name:'ocr',status:'DemoOnly'},{name:'face-compare',status:'Inconclusive'}]};
test('demo and inconclusive states never appear as identity approval',()=>{
 const panel=renderEkycResult(result);expect(panel.textContent).toContain('Mock · Demo only');expect(panel.querySelector('[data-status="Inconclusive"]')).toBeTruthy();expect(panel.querySelector('[data-status="Passed"]')).toBeNull();
 expect(panel.textContent).toContain('No chip/C06');
});
test('consent is explicit and capture/submission remain blocked until it is given',async()=>{
 document.body.innerHTML='<div id="ekycPage" data-mode="user"><p id="ekycMessage"></p><div id="ekycContent"></div></div>';
 await mountEkyc();const consent=document.querySelector('input[type=checkbox]');
 const captures=[...document.querySelectorAll('button')].filter(b=>b.textContent==='Take photo');
 expect(consent.checked).toBe(false);expect(captures.every(b=>b.disabled)).toBe(true);
 consent.click();expect(captures.every(b=>!b.disabled)).toBe(true);
 expect([...document.querySelectorAll('button')].find(b=>b.textContent==='Submit verification').disabled).toBe(true);
 expect(document.querySelector('input[type=file]')).toBeNull();
});
test('processing sessions lock consent and capture; leaving screen clears results',async()=>{
 ekycService.latest.mockResolvedValue({...result,processingState:'processing'});
 document.body.innerHTML='<div id="ekycPage" data-mode="user"><p id="ekycMessage"></p><div id="ekycContent"></div></div>';
 await mountEkyc();expect(document.querySelector('input[type=checkbox]').disabled).toBe(true);
 expect([...document.querySelectorAll('button')].filter(b=>b.textContent==='Take photo').every(b=>b.disabled)).toBe(true);
 window.dispatchEvent(new Event('pagehide'));expect(document.getElementById('ekycContent').textContent).toBe('');
});
test('VNPT uses automatic verification without staff review controls',async()=>{
 ekycService.configuration.mockResolvedValue({available:true,demoOnly:false,provider:'VNPT',consentVersion:'v1',notice:'Automatic checks'});
 document.body.innerHTML='<div id="ekycPage"><p id="ekycMessage"></p><div id="ekycContent"></div></div>';
 await mountEkyc();expect(document.body.textContent).toContain('Automatic verification');
 expect(document.body.textContent).not.toContain('Manual review');
 expect([...document.querySelectorAll('button')].some(b=>b.textContent==='Approve identity')).toBe(false);
});
