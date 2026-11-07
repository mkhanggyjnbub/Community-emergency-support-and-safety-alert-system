// @vitest-environment jsdom
import {test,expect,vi,beforeEach,afterEach} from 'vitest';
vi.mock('../js/services/supporterRegistrationService.js',()=>({supporterRegistrationService:{list:vi.fn(),detail:vi.fn(),approve:vi.fn(),reject:vi.fn()}}));
vi.mock('../js/services/authService.js',()=>({authService:{getSession:vi.fn()}}));
import {supporterRegistrationService as service} from '../js/services/supporterRegistrationService.js';
import {authService} from '../js/services/authService.js';
import {mountRegistrationManagement} from '../js/pages/supporter-registration-management.js';
const item={application:{registrationId:'application',status:'pending',submittedAt:'2026-11-05T00:00:00Z',reason:'I want to help'},applicantName:'<script>unsafe</script>',email:'demo@example.test',role:'Customer',accountStatus:'active',isEkycVerified:true};
const settle=async()=>{await new Promise(resolve=>setTimeout(resolve,0));};
beforeEach(()=>{vi.clearAllMocks();document.body.innerHTML='<p id="registrationMessage"></p><form id="registrationFilters"><input id="registrationSearch"><select id="registrationStatus"><option value="all">All</option></select></form><table><tbody id="registrationRows"></tbody></table><button id="registrationPrevious"></button><button id="registrationNext"></button><span id="registrationPage"></span><dialog id="registrationDetail"><p id="registrationDetailMessage"></p><div id="registrationDetailBody"></div><section id="registrationReview"><textarea id="registrationRejectionReason"></textarea><button id="registrationApprove"></button><button id="registrationReject"></button></section><button id="registrationClose"></button><button id="registrationDetailRetry"></button></dialog>';document.querySelector('dialog').showModal=vi.fn();document.querySelector('dialog').close=vi.fn();service.list.mockResolvedValue({items:[item],totalCount:1});service.detail.mockResolvedValue(item);authService.getSession.mockResolvedValue({role:'Administrator',loginType:'STAFF'});vi.stubGlobal('confirm',vi.fn(()=>true));});
afterEach(()=>{window.dispatchEvent(new Event('pagehide'));document.body.replaceChildren();vi.unstubAllGlobals();});
test('Dispatcher can view list/status/detail but has no review controls',async()=>{
 authService.getSession.mockResolvedValue({role:'Dispatcher',loginType:'STAFF'});await mountRegistrationManagement();expect(document.getElementById('registrationRows').textContent).toContain('Pending');document.querySelector('#registrationRows button').click();await settle();
 expect(document.getElementById('registrationReview').hidden).toBe(true);expect(document.querySelector('script')).toBeNull();expect(document.getElementById('registrationDetailBody').textContent).toContain('<script>unsafe</script>');document.getElementById('registrationApprove').click();expect(service.approve).not.toHaveBeenCalled();
});
test('Administrator must supply rejection reason and reviewed application becomes read-only',async()=>{
 await mountRegistrationManagement();document.querySelector('#registrationRows button').click();await settle();document.getElementById('registrationReject').click();await settle();expect(service.reject).not.toHaveBeenCalled();
 document.getElementById('registrationRejectionReason').value='Please provide more information';service.reject.mockResolvedValue({status:'rejected'});service.detail.mockResolvedValue({...item,application:{...item.application,status:'rejected'}});document.getElementById('registrationReject').click();await settle();
 expect(service.reject).toHaveBeenCalledWith('application','Please provide more information');expect(document.getElementById('registrationReview').hidden).toBe(true);
});
