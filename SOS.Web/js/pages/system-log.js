import { systemLogService as service, vietnamToday, addDays } from '../services/systemLogService.js';
const labels = {sos_request:'SOS',rescue_request:'Rescue / coordination',checkpoint:'Checkpoint',dangerous_route:'Dangerous route',danger_zone:'Danger zone',comment:'Comment',report:'Report'};
const text = (tag,value,className) => { const element=document.createElement(tag);element.textContent=value??'—';if(className)element.className=className;return element; };
export function activityTime(value) { if(!value)return '—';const normalized=/Z$|[+-]\d{2}:\d{2}$/.test(value)?value:`${value}Z`;return new Date(normalized).toLocaleString('en-GB',{timeZone:'Asia/Ho_Chi_Minh',day:'2-digit',month:'2-digit',year:'numeric',hour:'2-digit',minute:'2-digit',second:'2-digit',hour12:false}); }
function actionLabel(code) { return code.toLowerCase().replaceAll('_',' ').replace(/\b(sos)\b/g,'SOS').replace(/^./,c=>c.toUpperCase()); }
export async function mountSystemLog(root=document) {
 const get=id=>root.getElementById(id),message=get('activityMessage');if(!message)return;
 let page=1,generation=0,disposed=false;
 try{await service.requireAccess();}catch(e){message.textContent=e.message;return;}
 const today=vietnamToday();get('activityTo').value=today;get('activityFrom').value=addDays(today,-6);get('activityTo').max=get('activityFrom').max=today;
 const dialog=get('activityDetail');
 function detail(item){const body=get('activityDetailBody');body.replaceChildren();for(const[label,value]of [['Time (UTC+7)',activityTime(item.createdAt)],['Actor',item.actorName],['Role',item.actorRole],['Activity',actionLabel(item.actionCode)],['Action code',item.actionCode],['Target',labels[item.entityType]||item.entityType],['Target reference',item.entityId],['Result',item.result],['Request reference',item.requestId]])body.append(text('dt',label),text('dd',value));dialog.showModal();}
 async function load(){const revision=++generation;get('activityRows').replaceChildren();message.textContent='Loading system activity...';get('activityRetry').hidden=true;get('activityPrevious').disabled=get('activityNext').disabled=true;
  try{const result=await service.list({from:get('activityFrom').value,to:get('activityTo').value,entityType:get('activityType').value,result:get('activityResult').value,search:get('activitySearch').value.trim(),page,pageSize:20});if(disposed||revision!==generation)return;
   if(page>1&&!result.items.length){page--;await load();return;}
   const body=get('activityRows');
   for(const item of result.items){
    const tr=document.createElement('tr');tr.className='activity-row';
    const actor=text('td',''),open=text('button',item.actorName,'activity-actor-link');
    open.type='button';open.title=`View activity detail for ${item.actorName || 'System'}`;
    open.addEventListener('click',()=>detail(item));actor.append(open);
    const outcome=text('td',''),badge=text('span',item.result,'activity-result');
    badge.dataset.result=item.result;outcome.append(badge);
    tr.append(text('td',activityTime(item.createdAt).replace(', ', '\n'),'activity-time'),actor,text('td',item.actorRole),
     text('td',actionLabel(item.actionCode)),text('td',labels[item.entityType]||item.entityType),outcome);
    for(const cell of tr.children)cell.title=cell.textContent;
    tr.addEventListener('click',event=>{if(event.target.closest('button'))return;if(globalThis.getSelection?.()?.toString())return;detail(item);});
    body.append(tr);
   }
   if(!result.items.length){const tr=document.createElement('tr'),td=text('td','No activity found for these filters.');td.colSpan=6;tr.append(td);body.append(tr);}message.textContent='';get('activityPage').textContent=`Page ${page} · ${result.totalCount} events`;get('activityPrevious').disabled=page<=1;get('activityNext').disabled=page*20>=result.totalCount;
  }catch(e){if(disposed||revision!==generation)return;message.textContent=e.message||'Could not load activity. Please retry.';get('activityRetry').hidden=false;get('activityPage').textContent='';}
 }
 get('activityFilters').addEventListener('submit',e=>{e.preventDefault();page=1;void load();});get('activityRefresh').addEventListener('click',()=>void load());get('activityRetry').addEventListener('click',()=>void load());get('activityPrevious').addEventListener('click',()=>{page--;void load();});get('activityNext').addEventListener('click',()=>{page++;void load();});get('activityClose').addEventListener('click',()=>dialog.close());window.addEventListener('pagehide',()=>{disposed=true;generation++;if(dialog.open)dialog.close();},{once:true});await load();
}
void mountSystemLog().catch(()=>{const message=document.getElementById('activityMessage');if(message)message.textContent='Could not verify your session. Please refresh.';});
