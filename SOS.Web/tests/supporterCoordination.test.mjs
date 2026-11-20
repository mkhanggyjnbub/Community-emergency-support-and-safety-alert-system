// @vitest-environment jsdom
import { test, expect, vi, beforeEach, afterEach } from 'vitest';
import { readFileSync, existsSync } from 'node:fs';
vi.mock('../js/services/supporterCoordinationService.js',()=>({supporterCoordinationService:{list:vi.fn(),nearby:vi.fn(),sos:vi.fn(),assignments:vi.fn(),assign:vi.fn()}}));
vi.mock('../js/services/authService.js',()=>({authService:{getSession:vi.fn()}}));
import {supporterCoordinationService as service} from '../js/services/supporterCoordinationService.js';
import {authService} from '../js/services/authService.js';
import {mountSupporterCoordination} from '../js/pages/supporter-coordination.js';
const settle=async()=>{await new Promise(r=>setTimeout(r,0));};
beforeEach(()=>{vi.clearAllMocks();document.body.innerHTML=readFileSync(existsSync('SOS.Web/pages/supporters/supporters.html')?'SOS.Web/pages/supporters/supporters.html':'pages/supporters/supporters.html','utf8').replace(/<script[^>]*>[\s\S]*?<\/script>/g,'');authService.getSession.mockResolvedValue({loginType:'STAFF',role:'Dispatcher'});service.list.mockResolvedValue({items:[{name:'<img onerror=alert(1)>',email:'test@example.test',phone:'123',accountStatus:'active',supporterStatus:'active',available:true}],totalCount:1});Object.defineProperty(navigator,'clipboard',{configurable:true,value:{writeText:vi.fn().mockResolvedValue()}});});
afterEach(()=>{window.dispatchEvent(new Event('pagehide'));document.body.replaceChildren();vi.restoreAllMocks();});
test('only Dispatcher can load Supporters and account strings are rendered as text',async()=>{authService.getSession.mockResolvedValue({loginType:'STAFF',role:'Administrator'});await mountSupporterCoordination();expect(service.list).not.toHaveBeenCalled();authService.getSession.mockResolvedValue({loginType:'STAFF',role:'Dispatcher'});await mountSupporterCoordination();expect(document.querySelector('#supporterRows img')).toBeNull();expect(document.getElementById('supporterRows').textContent).toContain('<img onerror=alert(1)>');});
test('contact actions copy Supporter details without exposing the retired coordination view',async()=>{await mountSupporterCoordination();expect(document.getElementById('coordinationTab')).toBeNull();const button=document.querySelector('[aria-label="Copy email"]');expect(button).not.toBeNull();button.click();await settle();expect(navigator.clipboard.writeText).toHaveBeenCalledWith('test@example.test');expect(document.getElementById('supporterCopyAnnouncement').textContent).toContain('Email copied');});
