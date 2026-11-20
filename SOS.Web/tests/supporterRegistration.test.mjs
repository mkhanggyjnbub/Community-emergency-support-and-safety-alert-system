// @vitest-environment jsdom
import {test,expect,vi,beforeEach,afterEach} from 'vitest';
vi.mock('../js/services/supporterRegistrationService.js',()=>({supporterRegistrationService:{state:vi.fn(),create:vi.fn()}}));
vi.mock('../js/services/credibilityService.js',()=>({credibilityService:{getAccess:vi.fn()}}));
import {supporterRegistrationService as service} from '../js/services/supporterRegistrationService.js';
import {credibilityService} from '../js/services/credibilityService.js';
import {mountSupporterRegistration} from '../js/pages/supporterRegistration.js';
const settle=async()=>{await new Promise(resolve=>setTimeout(resolve,0));};
beforeEach(()=>{vi.clearAllMocks();credibilityService.getAccess.mockResolvedValue({score:80,features:[{featureCode:'SUPPORTER_REGISTER',accessMode:'Allow',isAllowed:true,requiredScore:0,message:'This feature is available.'}]});document.body.innerHTML='<button id="registerSupporter"></button><dialog id="supporterRegistrationDialog"><form id="supporterRegistrationForm"><p id="supporterRegistrationMessage"></p><a id="supporterRegistrationCredibilityLink" hidden></a><p id="supporterRegistrationStatus"></p><textarea id="supporterRegistrationReason"></textarea><button id="supporterRegistrationSubmit"></button><a id="supporterRegistrationVerify"></a><div id="supporterRegistrationField"></div><button type="button" id="supporterRegistrationClose"></button><button type="button" id="supporterRegistrationRefresh"></button></form></dialog>';document.querySelector('dialog').showModal=vi.fn();document.querySelector('dialog').close=vi.fn();});
afterEach(()=>{window.dispatchEvent(new Event('pagehide'));document.body.replaceChildren();});
test('unverified user is directed to eKYC and cannot submit',async()=>{
 service.state.mockResolvedValue({isEkycVerified:false,canApply:false,role:'Customer',latest:null});mountSupporterRegistration();document.getElementById('registerSupporter').click();await settle();
 expect(document.getElementById('supporterRegistrationVerify').hidden).toBe(false);expect(document.getElementById('supporterRegistrationSubmit').disabled).toBe(true);
 document.querySelector('form').dispatchEvent(new Event('submit',{cancelable:true}));expect(service.create).not.toHaveBeenCalled();
});
test('low credibility disables supporter registration and explains the requirement',async()=>{
 credibilityService.getAccess.mockResolvedValue({score:35,features:[{featureCode:'SUPPORTER_REGISTER',accessMode:'Deny',isAllowed:false,requiredScore:50,message:'Restricted'}]});
 service.state.mockResolvedValue({isEkycVerified:true,canApply:true,role:'Customer',latest:null});mountSupporterRegistration();document.getElementById('registerSupporter').click();await settle();
 expect(document.getElementById('supporterRegistrationSubmit').disabled).toBe(true);expect(document.getElementById('supporterRegistrationReason').disabled).toBe(true);expect(document.getElementById('supporterRegistrationMessage').textContent).toContain('requires 50 credibility points');expect(document.getElementById('supporterRegistrationCredibilityLink').hidden).toBe(false);
});
test('verified user submits once and then sees pending review',async()=>{
 service.state.mockResolvedValueOnce({isEkycVerified:true,canApply:true,role:'Customer',latest:null}).mockResolvedValue({isEkycVerified:true,canApply:false,role:'Customer',latest:{status:'pending'}});
 service.create.mockResolvedValue({status:'pending'});mountSupporterRegistration();document.getElementById('registerSupporter').click();await settle();
 document.getElementById('supporterRegistrationReason').value='I want to help';document.querySelector('form').dispatchEvent(new Event('submit',{cancelable:true}));document.querySelector('form').dispatchEvent(new Event('submit',{cancelable:true}));await settle();
 expect(service.create).toHaveBeenCalledTimes(1);expect(document.getElementById('supporterRegistrationMessage').textContent).toContain('Please wait for review.');expect(document.getElementById('supporterRegistrationStatus').textContent).toBe('');expect(document.getElementById('supporterRegistrationStatus').hidden).toBe(true);expect(document.getElementById('supporterRegistrationSubmit').hidden).toBe(true);
});

test('pending application hides reason and submitted detail and Close works',async()=>{
 service.state.mockResolvedValue({isEkycVerified:true,canApply:false,role:'Customer',latest:{status:'pending',reason:'I want to help',submittedAt:'2026-11-11T09:16:45Z'}});
 mountSupporterRegistration();document.getElementById('registerSupporter').click();await settle();
 expect(document.getElementById('supporterRegistrationStatus').hidden).toBe(true);expect(document.querySelector('dialog').textContent).not.toContain('Application detail');expect(document.querySelector('dialog').textContent).not.toContain('I want to help');
 document.getElementById('supporterRegistrationClose').click();expect(document.querySelector('dialog').close).toHaveBeenCalledTimes(1);
});
test('Close and Escape remain usable during loading and stale responses are ignored',async()=>{
 let resolve;service.state.mockReturnValueOnce(new Promise(r=>{resolve=r;}));mountSupporterRegistration();document.getElementById('registerSupporter').click();
 document.getElementById('supporterRegistrationClose').click();expect(document.querySelector('dialog').close).toHaveBeenCalledTimes(1);
 service.state.mockResolvedValueOnce({isEkycVerified:false,canApply:false,role:'Customer',latest:null});document.getElementById('registerSupporter').click();await settle();
 resolve({isEkycVerified:true,canApply:false,role:'Customer',latest:{status:'pending'}});await settle();expect(document.getElementById('supporterRegistrationMessage').textContent).toContain('Verify your identity');
 document.querySelector('dialog').dispatchEvent(new Event('cancel',{cancelable:true}));expect(document.querySelector('dialog').close).toHaveBeenCalledTimes(2);
});
test('Close works during submission without allowing a duplicate submission',async()=>{
 let resolve;service.state.mockResolvedValue({isEkycVerified:true,canApply:true,role:'Customer',latest:null});service.create.mockReturnValue(new Promise(r=>{resolve=r;}));mountSupporterRegistration();document.getElementById('registerSupporter').click();await settle();
 document.querySelector('form').dispatchEvent(new Event('submit',{cancelable:true}));document.getElementById('supporterRegistrationClose').click();expect(document.querySelector('dialog').close).toHaveBeenCalledTimes(1);expect(document.getElementById('registerSupporter').disabled).toBe(true);
 document.querySelector('form').dispatchEvent(new Event('submit',{cancelable:true}));expect(service.create).toHaveBeenCalledTimes(1);resolve({status:'pending'});await settle();expect(document.getElementById('registerSupporter').disabled).toBe(false);
});

test('SignalR refreshes an open pending dialog without resetting the reason', async()=>{
 service.state.mockResolvedValue({isEkycVerified:true,canApply:false,role:'Customer',latest:{status:'pending'}});
 mountSupporterRegistration(); document.getElementById('registerSupporter').click(); await settle();
 document.querySelector('dialog').setAttribute('open','');
 document.getElementById('supporterRegistrationReason').value='Keep this draft';
 service.state.mockResolvedValue({isEkycVerified:true,canApply:false,role:'Customer',latest:{status:'rejected',rejectionReason:'Please add experience'}});
 document.dispatchEvent(new Event('sos:supporter-registration-changed'));
 await vi.waitFor(()=>expect(document.getElementById('supporterRegistrationStatus').textContent).toContain('Please add experience'));
 expect(document.getElementById('supporterRegistrationReason').value).toBe('Keep this draft');
});
