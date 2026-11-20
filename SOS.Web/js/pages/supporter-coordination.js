import { subscribeSupporterUpdates } from '../realtime/supporterUpdates.js';
import { supporterCoordinationService as service } from '../services/supporterCoordinationService.js';
import { authService } from '../services/authService.js';
const cell = value => { const td = document.createElement('td'); td.textContent = value ?? '—'; return td; };
function copyIcon(copied=false){
 const svg=document.createElementNS('http://www.w3.org/2000/svg','svg');
 for(const [name,value]of Object.entries({viewBox:'0 0 24 24',fill:'none',stroke:'currentColor','stroke-width':'1.8','stroke-linecap':'round','stroke-linejoin':'round','aria-hidden':'true',focusable:'false'}))svg.setAttribute(name,value);
 const path=document.createElementNS('http://www.w3.org/2000/svg','path');
 path.setAttribute('d',copied?'M5 12l4 4L19 6':'M8 8V5a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2h-3M5 8h9a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-9a2 2 0 0 1 2-2Z');svg.append(path);return svg;
}
export async function mountSupporterCoordination(root = document) {
 const get = id => root.getElementById(id), message = get('supporterMessage'); if (!message) return;
 const session = await authService.getSession();
 if (session?.loginType !== 'STAFF' || session.role !== 'Dispatcher') { message.textContent = 'You do not have permission to view Supporters.'; return; }
 let appliedSearch='',appliedStatus=get('supporterStatus').value,appliedAvailable=get('supporterAvailable').value;
 let page = 1, generation = 0, disposed = false;
 const copyTimers = new Set();
 function clearCopyTimers(){copyTimers.forEach(timer=>window.clearTimeout(timer));copyTimers.clear();}
 const showError = e => { message.textContent = e.message || 'Could not complete the request. Please retry.'; };
 function empty(body, columns, value) { body.replaceChildren(); const tr = document.createElement('tr'), td = cell(value); td.colSpan = columns; tr.append(td); body.append(tr); }

 function contactCell(rawValue,kind){
  const td=document.createElement('td');td.className=`supporter-${kind}`;
  const value=typeof rawValue==='string'?rawValue.trim():'';
  const wrapper=document.createElement('div');wrapper.className='supporter-contact';
  const label=document.createElement('span');label.className='supporter-contact-value';label.textContent=value||'—';label.title=value;
  wrapper.append(label);td.append(wrapper);if(!value||value==='—')return td;
  const button=document.createElement('button');button.type='button';button.className='supporter-copy';
  const title=`Copy ${kind}`;button.title=title;button.setAttribute('aria-label',title);button.append(copyIcon());
  let resetTimer;
  button.addEventListener('click',async event=>{
   event.stopPropagation();if(disposed||button.disabled)return;
   if(resetTimer!==undefined){window.clearTimeout(resetTimer);copyTimers.delete(resetTimer);}
   button.disabled=true;button.replaceChildren(copyIcon());button.title=title;
   const announcement=get('supporterCopyAnnouncement');if(announcement)announcement.textContent='';
   try{
    if(!globalThis.navigator?.clipboard?.writeText)throw new Error('Clipboard unavailable.');
    await navigator.clipboard.writeText(value);
    if(disposed||!button.isConnected)return;
    button.replaceChildren(copyIcon(true));button.title='Copied!';
    if(announcement)announcement.textContent=`${kind==='email'?'Email':'Phone'} copied!`;
    resetTimer=window.setTimeout(()=>{copyTimers.delete(resetTimer);if(!disposed&&button.isConnected){button.replaceChildren(copyIcon());button.title=title;}},1800);
    copyTimers.add(resetTimer);
   }catch{if(!disposed&&button.isConnected)message.textContent=`Unable to copy ${kind}. Allow clipboard access or select the text and copy it manually.`;}
   finally{if(!disposed&&button.isConnected)button.disabled=false;}
  });
  wrapper.append(button);return td;
 }
 async function list() {
  const revision = ++generation; message.textContent = 'Loading Supporters...'; get('supporterPrevious').disabled = get('supporterNext').disabled = true;
  try { const result = await service.list({search:appliedSearch,status:appliedStatus,available:appliedAvailable,page,pageSize:20}); if (disposed || revision !== generation) return;
   if(page>1&&!result.items.length){page=Math.max(1,Math.ceil(result.totalCount/20));return list();}
   const body = get('supporterRows'); clearCopyTimers(); body.replaceChildren();
   for(const user of result.items){
    const tr=document.createElement('tr'),name=cell(''),nameValue=document.createElement('span');
    nameValue.className='supporter-name';nameValue.textContent=user.name??'—';nameValue.title=user.name??'';name.append(nameValue);
    tr.append(name,contactCell(user.email,'email'),contactCell(user.phone,'phone'),cell(user.accountStatus),cell(user.supporterStatus),cell(user.available?'Available':'Unavailable'));
    body.append(tr);
   }
   if (!result.items.length) empty(body,6,'No Supporters found.'); get('supporterPage').textContent = `Page ${page} / ${Math.max(1,Math.ceil(result.totalCount/20))}`; get('supporterPrevious').disabled = page<=1; get('supporterNext').disabled = page*20>=result.totalCount; message.textContent = '';
  } catch (e) { if (revision===generation && !disposed) showError(e); }
 }
 get('supporterFilters').addEventListener('submit',e=>{e.preventDefault();appliedSearch=get('supporterSearch').value.trim();appliedStatus=get('supporterStatus').value;appliedAvailable=get('supporterAvailable').value;page=1;void list();});get('supporterPrevious').addEventListener('click',()=>{page--;void list();});get('supporterNext').addEventListener('click',()=>{page++;void list();});
 const stopUpdates=subscribeSupporterUpdates(async()=>{if(!disposed)await list();},root);
 const cleanup=()=>{if(disposed)return;stopUpdates();disposed=true;generation++;clearCopyTimers();};
 window.addEventListener('pagehide',cleanup,{once:true});root.addEventListener('sos:logout',cleanup,{once:true});await list();
}
void mountSupporterCoordination().catch(e=>{const m=document.getElementById('supporterMessage');if(m)m.textContent=e.message||'Could not verify your session.';});
