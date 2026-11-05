// @vitest-environment jsdom
import {test,expect,vi,beforeEach,afterEach} from 'vitest';
vi.mock('../js/services/supporterRegistrationService.js',()=>({supporterRegistrationService:{state:vi.fn(),create:vi.fn()}}));
import {supporterRegistrationService as service} from '../js/services/supporterRegistrationService.js';
import {mountSupporterRegistration} from '../js/pages/supporterRegistration.js';
const settle=async()=>{await new Promise(resolve=>setTimeout(resolve,0));};
beforeEach(()=>{vi.clearAllMocks();document.body.innerHTML='<button id="registerSupporter"></button><dialog id="supporterRegistrationDialog"><form id="supporterRegistrationForm"><p id="supporterRegistrationMessage"></p><p id="supporterRegistrationStatus"></p><textarea id="supporterRegistrationReason"></textarea><button id="supporterRegistrationSubmit"></button><a id="supporterRegistrationVerify"></a><div id="supporterRegistrationField"></div><button type="button" id="supporterRegistrationClose"></button><button type="button" id="supporterRegistrationRefresh"></button></form></dialog>';document.querySelector('dialog').showModal=vi.fn();document.querySelector('dialog').close=vi.fn();});
afterEach(()=>{window.dispatchEvent(new Event('pagehide'));document.body.replaceChildren();});
test('unverified user is directed to eKYC and cannot submit',async()=>{
 service.state.mockResolvedValue({isEkycVerified:false,canApply:false,role:'Customer',latest:null});mountSupporterRegistration();document.getElementById('registerSupporter').click();await settle();
 expect(document.getElementById('supporterRegistrationVerify').hidden).toBe(false);expect(document.getElementById('supporterRegistrationSubmit').disabled).toBe(true);
 document.querySelector('form').dispatchEvent(new Event('submit',{cancelable:true}));expect(service.create).not.toHaveBeenCalled();
});
test('verified user submits once and then sees pending review',async()=>{
 service.state.mockResolvedValueOnce({isEkycVerified:true,canApply:true,role:'Customer',latest:null}).mockResolvedValue({isEkycVerified:true,canApply:false,role:'Customer',latest:{status:'pending'}});
 service.create.mockResolvedValue({status:'pending'});mountSupporterRegistration();document.getElementById('registerSupporter').click();await settle();
 document.getElementById('supporterRegistrationReason').value='I want to help';document.querySelector('form').dispatchEvent(new Event('submit',{cancelable:true}));document.querySelector('form').dispatchEvent(new Event('submit',{cancelable:true}));await settle();
 expect(service.create).toHaveBeenCalledTimes(1);expect(document.getElementById('supporterRegistrationStatus').textContent).toContain('Pending review');expect(document.getElementById('supporterRegistrationSubmit').hidden).toBe(true);
});
