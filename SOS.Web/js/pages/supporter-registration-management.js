import { subscribeSupporterUpdates } from '../realtime/supporterUpdates.js';
import { supporterRegistrationService as service } from '../services/supporterRegistrationService.js';
import { authService } from '../services/authService.js';
import { confirmAction } from '../components/systemDialog.js';
const text=(tag,value,cls)=>{const e=document.createElement(tag);e.textContent=value??'Not provided';if(cls)e.className=cls;return e;};
const date=value=>value?new Date(value).toLocaleString():'Not reviewed';
function badge(status){const e=text('span',({pending:'Pending',approved:'Approved',rejected:'Rejected'})[status]||status,'registration-status');e.dataset.status=status;return e;}
export async function mountRegistrationManagement(root=document){
 const rows=root.getElementById('registrationRows');if(!rows)return;
 const message=root.getElementById('registrationMessage'),dialog=root.getElementById('registrationDetail'),body=root.getElementById('registrationDetailBody'),detailMessage=root.getElementById('registrationDetailMessage'),review=root.getElementById('registrationReview'),reason=root.getElementById('registrationRejectionReason'),approve=root.getElementById('registrationApprove'),reject=root.getElementById('registrationReject');
 let page=1,total=0,listGeneration=0,detailGeneration=0,selected=null,busy=false,disposed=false,canApprove=false,detailLoading=false,detailTrigger=null,session;
 try{session=await authService.getSession();if(session?.loginType!=='STAFF'||session.role!=='Dispatcher')throw new Error('You do not have permission to access these applications.');}catch(e){message.textContent=e.message;return;}
 const canReview=session.role==='Dispatcher';
 const statusFilter=root.getElementById('registrationStatus'),searchInput=root.getElementById('registrationSearch');
 // Reset browser-restored form values on each fresh page initialization.
 statusFilter.value='pending';searchInput.value='';
 let appliedStatus='pending',appliedSearch='',listFlight=null;
 const emptyMessages={pending:'No pending supporter registration requests.',approved:'No approved supporter registration requests.',rejected:'No rejected supporter registration requests.',all:'No supporter registration requests.'};
 const previous=root.getElementById('registrationPrevious'),next=root.getElementById('registrationNext');
 function list({force=false}={}){
  const key=JSON.stringify([appliedStatus,appliedSearch,page]);
  if(!force&&listFlight?.key===key)return listFlight.promise;
  const pending={key,promise:null};
  pending.promise=fetchList().finally(()=>{if(listFlight===pending)listFlight=null;});
  listFlight=pending;return pending.promise;
 }
 async function fetchList(){const generation=++listGeneration;message.textContent='Loading applications...';previous.disabled=next.disabled=true;
  try{const result=await service.list({status:appliedStatus,search:appliedSearch,page,pageSize:20});if(disposed||generation!==listGeneration)return;total=result.totalCount;
   const lastPage=Math.max(1,Math.ceil(total/20));
   if(page>lastPage){page=lastPage;await list();return;}
   rows.replaceChildren();for(const item of result.items){const r=item.application,tr=document.createElement('tr');
    tr.className='registration-row';tr.tabIndex=0;tr.dataset.registrationId=r.registrationId;
    tr.setAttribute('aria-label', `View registration details for ${item.applicantName || 'community member'}`);
    tr.setAttribute('aria-haspopup','dialog');tr.setAttribute('aria-controls',dialog.id);
    const name=text('td',''),nameValue=text('span',item.applicantName,'registration-name');nameValue.title=item.applicantName??'';name.append(nameValue);
    const email=text('td',item.email,'registration-email');email.title=item.email??'';
    const status=document.createElement('td');status.append(badge(r.status));
    tr.append(name,email,text('td',r.applicationType==='reinstatement'?'Reinstatement':'Initial'),status,text('td',date(r.submittedAt),'registration-submitted'));
    tr.addEventListener('click',()=>{
     const selection=window.getSelection();
     if(selection&&!selection.isCollapsed&&(tr.contains(selection.anchorNode)||tr.contains(selection.focusNode)))return;
     open(r.registrationId,tr);
    });
    tr.addEventListener('keydown',event=>{
     if((event.key==='Enter'||event.key===' ')&&!event.altKey&&!event.ctrlKey&&!event.metaKey){event.preventDefault();if(!event.repeat)open(r.registrationId,tr);}
    });
    rows.append(tr);
   }
   message.textContent=result.items.length?'':emptyMessages[appliedStatus]??emptyMessages.all;root.getElementById('registrationPage').textContent=`Page ${page} / ${Math.max(1,Math.ceil(total/20))}`;
  }catch(e){if(!disposed&&generation===listGeneration){rows.replaceChildren();message.textContent=e.message;}}finally{if(!disposed&&generation===listGeneration){previous.disabled=page<=1;next.disabled=page*20>=total;}}
 }
 async function details(){if(disposed||detailLoading||!selected)return;detailLoading=true;const generation=++detailGeneration,id=selected;review.hidden=true;canApprove=false;body.replaceChildren();detailMessage.textContent='Loading application details...';
  try{const result=await service.detail(id);if(disposed||generation!==detailGeneration)return;const r=result.application,dl=document.createElement('dl');
   for(const [label,value] of [['Applicant',result.applicantName],['Application type',r.applicationType==='reinstatement'?'Supporter reinstatement':'Initial registration'],['Email',result.email],['Phone',result.phone],['Current role',result.role],['Account status',result.accountStatus],['eKYC',result.isEkycVerified?'Verified':'Not verified'],['Current Support Points',result.currentSupportPoints],['Current Credibility Score',result.currentCredibilityScore],['Support Points at submission',r.supportPointsAtSubmission],['Credibility at submission',r.credibilityScoreAtSubmission],['Demotion count',result.demotionCount],['Last demoted',date(result.lastDemotedAt)],['Last demotion reason',result.lastDemotionReason],['Cooldown ends',date(result.cooldownUntil)],['Submitted',date(r.submittedAt)],['Reason for applying',r.reason],['Reviewed by',result.reviewerName],['Reviewed at',date(r.reviewedAt)],['Review reason',r.reviewNote],['Rejection reason',r.rejectionReason]])dl.append(text('dt',label),text('dd',value));
   body.append(badge(r.status),dl);review.hidden=!canReview||r.status!=='pending';canApprove=canReview&&r.status==='pending'&&result.isEkycVerified&&result.accountStatus==='active';approve.disabled=busy||!canApprove;reject.disabled=busy;detailMessage.textContent=canReview?'':'View only. Applications are reviewed by a Dispatcher.';
  }catch(e){if(!disposed&&generation===detailGeneration)detailMessage.textContent=e.message;}finally{if(generation===detailGeneration)detailLoading=false;}
 }
 function open(id,trigger){if(disposed||busy||detailLoading||dialog.open)return;selected=id;detailTrigger=trigger;reason.value='';dialog.showModal();void details();}
 async function decide(value){if(busy||!canReview||!selected)return;
  if(!reason.value.trim()){detailMessage.textContent='A review reason is required for approval or rejection.';reason.focus();return;}
  if(!await confirmAction({title:value?'Approve Supporter application?':'Reject Supporter application?',message:value?'The applicant will be promoted to Supporter and can begin receiving eligible requests.':'The applicant will be notified that this application was not approved.',detail:value?'Confirm that the identity and eligibility details have been reviewed.':`Reason: ${reason.value.trim()}`,confirmLabel:value?'Approve application':'Reject application',tone:value?'success':'danger'}))return;
  busy=true;approve.disabled=reject.disabled=true;detailMessage.textContent='Saving decision...';
  try{if(value)await service.approve(selected,reason.value);else await service.reject(selected,reason.value);reason.value='';await details();await list({force:true});}
  catch(e){if(!disposed){detailMessage.textContent=`${e.message} Refresh details before trying again.`;review.hidden=true;}}
  finally{busy=false;if(!disposed){approve.disabled=!canApprove;reject.disabled=false;}}
 }
 function applyFilters(){appliedStatus=statusFilter.value;appliedSearch=searchInput.value.trim();page=1;void list();}
 root.getElementById('registrationFilters').addEventListener('submit',e=>{e.preventDefault();applyFilters();});
 statusFilter.addEventListener('change',applyFilters);
 previous.addEventListener('click',()=>{if(page>1){page--;void list();}});next.addEventListener('click',()=>{if(page*20<total){page++;void list();}});
 root.getElementById('registrationClose').addEventListener('click',()=>{if(!busy)dialog.close();});
 dialog.addEventListener('cancel',e=>{if(busy)e.preventDefault();});
 dialog.addEventListener('close',()=>{
  const id=selected;detailGeneration++;selected=null;detailLoading=false;
  if(!disposed){
   const target=detailTrigger?.isConnected?detailTrigger:[...rows.children].find(row=>row.dataset.registrationId===id);
   (target??root.getElementById('registrationSearch')).focus({preventScroll:true});
  }
  detailTrigger=null;
 });
 root.getElementById('registrationDetailRetry').addEventListener('click',()=>{if(!busy&&selected)void details();});approve.addEventListener('click',()=>void decide(true));reject.addEventListener('click',()=>void decide(false));
 const stopUpdates=subscribeSupporterUpdates(async()=>{if(disposed)return;if(busy){return;}await list();if(selected&&dialog.open&&!busy)await details();},root);
 const cleanup=()=>{stopUpdates();disposed=true;listGeneration++;detailGeneration++;reason.value='';rows.replaceChildren();body.replaceChildren();dialog.close();};window.addEventListener('pagehide',cleanup,{once:true});root.addEventListener('sos:logout',cleanup,{once:true});await list();
}
if(document.getElementById('registrationRows'))void mountRegistrationManagement();
