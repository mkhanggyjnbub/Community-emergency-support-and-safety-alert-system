// @vitest-environment jsdom
import {test,expect,vi,beforeEach,afterEach} from 'vitest';
vi.mock('../js/services/supporterRegistrationService.js',()=>({supporterRegistrationService:{list:vi.fn(),detail:vi.fn(),approve:vi.fn(),reject:vi.fn()}}));
vi.mock('../js/services/authService.js',()=>({authService:{getSession:vi.fn()}}));
import {supporterRegistrationService as service} from '../js/services/supporterRegistrationService.js';
import {authService} from '../js/services/authService.js';
import {mountRegistrationManagement} from '../js/pages/supporter-registration-management.js';
const item={application:{registrationId:'application',status:'pending',submittedAt:'2026-11-05T00:00:00Z',reason:'I want to help'},applicantName:'<script>unsafe</script>',email:'demo@example.test',role:'Customer',accountStatus:'active',isEkycVerified:true};
const settle=async()=>{await new Promise(resolve=>setTimeout(resolve,0));};
beforeEach(()=>{vi.clearAllMocks();document.body.innerHTML='<p id="registrationMessage"></p><form id="registrationFilters"><input id="registrationSearch"><select id="registrationStatus"><option value="all">All</option></select></form><table><tbody id="registrationRows"></tbody></table><button id="registrationPrevious"></button><button id="registrationNext"></button><span id="registrationPage"></span><dialog id="registrationDetail"><p id="registrationDetailMessage"></p><div id="registrationDetailBody"></div><section id="registrationReview"><textarea id="registrationRejectionReason"></textarea><button id="registrationApprove"></button><button id="registrationReject"></button></section><button id="registrationClose"></button><button id="registrationDetailRetry"></button></dialog>';document.querySelector('dialog').showModal=vi.fn();document.querySelector('dialog').close=vi.fn();service.list.mockResolvedValue({items:[item],totalCount:1});service.detail.mockResolvedValue(item);authService.getSession.mockResolvedValue({role:'Dispatcher',loginType:'STAFF'});});
afterEach(()=>{window.dispatchEvent(new Event('pagehide'));document.body.replaceChildren();vi.unstubAllGlobals();});
test('Administrator and MapModerator cannot load applications',async()=>{
 for(const role of ['Administrator','MapModerator']) {
  authService.getSession.mockResolvedValue({role,loginType:'STAFF'});
  await mountRegistrationManagement();
  expect(document.getElementById('registrationMessage').textContent).toContain('permission');
  expect(service.list).not.toHaveBeenCalled();
 }
});
test('Dispatcher must supply review reason and reviewed application becomes read-only',async()=>{
 await mountRegistrationManagement();document.querySelector('#registrationRows .registration-row').click();await settle();document.getElementById('registrationReject').click();await settle();expect(service.reject).not.toHaveBeenCalled();
 document.getElementById('registrationRejectionReason').value='Please provide more information';service.reject.mockResolvedValue({status:'rejected'});service.detail.mockResolvedValue({...item,application:{...item.application,status:'rejected'}});document.getElementById('registrationReject').click();document.querySelector('.system-dialog__button--primary').click();await settle();
 expect(service.reject).toHaveBeenCalledWith('application','Please provide more information');expect(document.getElementById('registrationReview').hidden).toBe(true);
});
test('Dispatcher approval sends the required review reason',async()=>{
 await mountRegistrationManagement();document.querySelector('#registrationRows .registration-row').click();await settle();document.getElementById('registrationApprove').click();await settle();expect(service.approve).not.toHaveBeenCalled();
 document.getElementById('registrationRejectionReason').value='Eligibility and identity verified';service.approve.mockResolvedValue({status:'approved'});service.detail.mockResolvedValue({...item,application:{...item.application,status:'approved'}});document.getElementById('registrationApprove').click();document.querySelector('.system-dialog__button--primary').click();await settle();
 expect(service.approve).toHaveBeenCalledWith('application','Eligibility and identity verified');
});
