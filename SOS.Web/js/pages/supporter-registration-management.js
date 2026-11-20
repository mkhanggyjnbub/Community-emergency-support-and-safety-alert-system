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
 let page=1,total=0,listGeneration=0,detailGeneration=0,selected=null,busy=false,disposed=false,canApprove=false,session;
 try{session=await authService.getSession();if(session?.loginType!=='STAFF'||session.role!=='Dispatcher')throw new Error('You do not have permission to access these applications.');}catch(e){message.textContent=e.message;return;}
 const canReview=session.role==='Dispatcher';
 let appliedStatus=root.getElementById('registrationStatus').value,appliedSearch='';
 const previous=root.getElementById('registrationPrevious'),next=root.getElementById('registrationNext');
 async function list(){const generation=++listGeneration;message.textContent='Loading applications...';previous.disabled=next.disabled=true;
  try{const result=await service.list({status:appliedStatus,search:appliedSearch,page,pageSize:20});if(disposed||generation!==listGeneration)return;total=result.totalCount;
   if(page>1&&!result.items.length){page--;await list();return;}
   rows.replaceChildren();for(const item of result.items){const r=item.application,tr=document.createElement('tr');
    for(const value of [item.applicantName,item.email,item.role,item.isEkycVerified?'Verified':'Not verified'])tr.append(text('td',value));
    const status=document.createElement('td');status.append(badge(r.status));tr.append(status,text('td',date(r.submittedAt)));
    const action=document.createElement('td'),button=text('button','View detail','btn-outline');button.type='button';button.addEventListener('click',()=>open(r.registrationId));action.append(button);tr.append(action);rows.append(tr);
   }
   message.textContent=result.items.length?'':'No applications found.';root.getElementById('registrationPage').textContent=`Page ${page} / ${Math.max(1,Math.ceil(total/20))} - ${total} applications`;
  }catch(e){if(!disposed&&generation===listGeneration){rows.replaceChildren();message.textContent=e.message;}}finally{if(!disposed&&generation===listGeneration){previous.disabled=page<=1;next.disabled=page*20>=total;}}
 }
 async function details(){const generation=++detailGeneration,id=selected;review.hidden=true;canApprove=false;body.replaceChildren();detailMessage.textContent='Loading application details...';
  try{const result=await service.detail(id);if(disposed||generation!==detailGeneration)return;const r=result.application,dl=document.createElement('dl');
   for(const [label,value] of [['Applicant',result.applicantName],['Email',result.email],['Phone',result.phone],['Current role',result.role],['Account status',result.accountStatus],['eKYC',result.isEkycVerified?'Verified':'Not verified'],['Submitted',date(r.submittedAt)],['Reason for applying',r.reason],['Reviewed by',result.reviewerName],['Reviewed at',date(r.reviewedAt)],['Rejection reason',r.rejectionReason]])dl.append(text('dt',label),text('dd',value));
   body.append(badge(r.status),dl);review.hidden=!canReview||r.status!=='pending';canApprove=canReview&&r.status==='pending'&&result.isEkycVerified&&result.accountStatus==='active';approve.disabled=busy||!canApprove;reject.disabled=busy;detailMessage.textContent=canReview?'':'View only. Applications are reviewed by a Dispatcher.';
  }catch(e){if(!disposed&&generation===detailGeneration)detailMessage.textContent=e.message;}
 }
 function open(id){if(busy)return;selected=id;reason.value='';if(!dialog.open)dialog.showModal();void details();}
 async function decide(value){if(busy||!canReview||!selected)return;
  if(!value&&!reason.value.trim()){detailMessage.textContent='A rejection reason is required.';reason.focus();return;}
  if(!await confirmAction({title:value?'Approve Supporter application?':'Reject Supporter application?',message:value?'The applicant will be promoted to Supporter and can begin receiving eligible requests.':'The applicant will be notified that this application was not approved.',detail:value?'Confirm that the identity and eligibility details have been reviewed.':`Reason: ${reason.value.trim()}`,confirmLabel:value?'Approve application':'Reject application',tone:value?'success':'danger'}))return;
  busy=true;approve.disabled=reject.disabled=true;detailMessage.textContent='Saving decision...';
  try{if(value)await service.approve(selected);else await service.reject(selected,reason.value);reason.value='';await details();await list();}
  catch(e){if(!disposed){detailMessage.textContent=`${e.message} Refresh details before trying again.`;review.hidden=true;}}
  finally{busy=false;if(!disposed){approve.disabled=!canApprove;reject.disabled=false;}}
 }
 root.getElementById('registrationFilters').addEventListener('submit',e=>{e.preventDefault();appliedStatus=root.getElementById('registrationStatus').value;appliedSearch=root.getElementById('registrationSearch').value.trim();page=1;void list();});
 previous.addEventListener('click',()=>{if(page>1){page--;void list();}});next.addEventListener('click',()=>{if(page*20<total){page++;void list();}});
 root.getElementById('registrationClose').addEventListener('click',()=>{if(!busy){detailGeneration++;selected=null;dialog.close();}});
 dialog.addEventListener('cancel',e=>{if(busy)e.preventDefault();else{detailGeneration++;selected=null;}});
 root.getElementById('registrationDetailRetry').addEventListener('click',()=>{if(!busy&&selected)void details();});approve.addEventListener('click',()=>void decide(true));reject.addEventListener('click',()=>void decide(false));
 const stopUpdates=subscribeSupporterUpdates(async()=>{if(disposed)return;if(busy){return;}await list();if(selected&&dialog.open&&!busy)await details();},root);
 const cleanup=()=>{stopUpdates();disposed=true;listGeneration++;detailGeneration++;reason.value='';rows.replaceChildren();body.replaceChildren();dialog.close();};window.addEventListener('pagehide',cleanup,{once:true});root.addEventListener('sos:logout',cleanup,{once:true});await list();
}
if(document.getElementById('registrationRows'))void mountRegistrationManagement();
