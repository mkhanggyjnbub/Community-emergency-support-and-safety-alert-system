import { mountAccountStatusActions } from '../components/accountStatusActions.js';
import { accountService } from '../services/accountService.js';
import { credibilityService } from '../services/credibilityService.js';
import { supporterPerformanceService } from '../services/supporterPerformanceService.js';
import { avatarDataUrl } from '../utils/avatar.js';
import { accountPageParameters } from '../utils/accountNavigation.js';
import { showNotice } from '../components/systemDialog.js';

const historyState = { pageNumber: 1, totalPages: 1 };
const supportHistoryState = { pageNumber: 1, totalPages: 1 };
const restoreState = { pageNumber: 1, totalPages: 1 };
const supportRestoreState = { pageNumber: 1, totalPages: 1 };
let selectedRestoreRequest = null;
let deepLinkedRestoreRequestId = null;
let activeDetailRealtimeContext = null;
let detailRealtimeTimer = null;

export function credibilityAccessForRole(role) {
    const normalizedRole = role?.trim().toLowerCase();
    return {
        canViewHistory: normalizedRole === 'administrator' || normalizedRole === 'dispatcher',
        canManageRestoreRequests: normalizedRole === 'administrator'
    };
}

export async function init() {
    const loading = document.getElementById('loadingIndicator');
    const showError = message => {
        loading.replaceChildren();
        loading.setAttribute('role', 'alert');
        const text = document.createElement('p'); text.textContent = message;
        const back = document.createElement('a'); back.href = 'user-management.html';
        back.className = 'btn-outline'; back.textContent = 'Back to Accounts';
        loading.append(text, back);
    };
    let session;
    try { session = await accountService.requireAccess(); }
    catch (error) { showError(error.message); return; }
    const parameters = accountPageParameters(window.location);
    deepLinkedRestoreRequestId = parameters.get('request')?.trim() || null;
    const id = parameters.get('id')?.trim();
    const type = parameters.get('type') || 'user';
    if (!id || !['user', 'staff'].includes(type)) {
        showError('No account selected. Open an account using View in the account list.');
        return;
    }
    try {
        const detail = await accountService.getAccountDetail(id, type);
        if (!detail) { showError('Account not found. Return to the account list and select another account.'); return; }
        loading.style.display = 'none';
        renderDetail(detail);
        setupEventHandlers(detail, type, session);
        if (detail.accountType !== 'Staff') {
            const access = credibilityAccessForRole(session.role);
            document.getElementById('credibilityHistorySection').style.display = access.canViewHistory ? '' : 'none';
            document.getElementById('restoreRequestsSection').style.display = access.canManageRestoreRequests ? '' : 'none';
            const isSupporter = detail.role === 'Supporter' || detail.supportPoints != null;
            activeDetailRealtimeContext = { userId: detail.id, access, isSupporter };
            document.getElementById('accountSupportHistoryTab').hidden = !isSupporter;
            document.getElementById('accountSupportRestoreTab').hidden = !isSupporter;
            setupCredibilityPanels(detail.id, access, isSupporter);
            const requests = [loadCurrentCredibility(detail.id)];
            if (isSupporter) requests.push(loadSupporterPerformance(detail.id));
            if (access.canViewHistory) requests.push(loadCredibilityHistory(detail.id));
            if (access.canManageRestoreRequests) requests.push(loadRestoreRequests(detail.id));
            await Promise.all(requests);
            if (access.canManageRestoreRequests && parameters.get('section') === 'restore') {
                const restoreType = parameters.get('restore') === 'support' && isSupporter
                    ? 'support'
                    : 'credibility';
                const restoreTab = document.querySelector(
                    `[data-account-restore-type="${restoreType}"]`
                );
                if (restoreTab && !restoreTab.hidden) restoreTab.click();
                document.getElementById('restoreRequestsSection').scrollIntoView({
                    behavior: 'smooth',
                    block: 'start'
                });
            }
        }
    } catch (error) {
        showError(error.message || 'Could not load account details. Please try again.');
    }
}

function scheduleDetailRealtimeRefresh(event) {
    const context = activeDetailRealtimeContext;
    if (!context) return;
    const subjectUserId = event?.detail?.subjectUserId ?? event?.detail?.requesterUserId;
    if (subjectUserId && String(subjectUserId).toLowerCase() !== String(context.userId).toLowerCase()) return;
    if (detailRealtimeTimer !== null) window.clearTimeout(detailRealtimeTimer);
    detailRealtimeTimer = window.setTimeout(async () => {
        const tasks = [loadCurrentCredibility(context.userId)];
        if (event?.type === 'sos:supporter-lifecycle-changed' ||
            event?.type === 'sos:support-points-changed' ||
            event?.type === 'sos:supporter-registration-changed' ||
            event?.type === 'sos:account-changed') {
            tasks.push(loadAccountLifecycleOverview(context));
        }
        if (context.isSupporter) tasks.push(loadSupporterPerformance(context.userId));
        if (context.access.canViewHistory) {
            tasks.push(loadCredibilityHistory(context.userId));
            if (context.isSupporter) tasks.push(loadSupportPointHistory(context.userId));
        }
        if (context.access.canManageRestoreRequests) {
            tasks.push(loadRestoreRequests(context.userId));
            if (context.isSupporter) tasks.push(loadSupportRestoreRequests(context.userId));
        }
        await Promise.allSettled(tasks);
    }, 150);
}

async function loadAccountLifecycleOverview(context) {
    if (!context) return;
    try {
        const profile = await accountService.getAccountDetail(context.userId, 'user');
        if (!profile) return;
        document.getElementById('roleBadge').textContent = profile.role || 'User';
        const supportPoints = Math.max(0, Math.min(100, Number(profile.supportPoints ?? 0)));
        document.getElementById('statSupportPoints').textContent = `${supportPoints} / 100`;
        const supportBar = document.getElementById('adminSupportPointBar');
        if (supportBar) {
            supportBar.style.width = `${supportPoints}%`;
            supportBar.dataset.status = supportPoints < 30 ? 'demoted' : supportPoints < 50 ? 'probation' : 'active';
        }
        renderSupporterLifecycle(profile.supporterLifecycle ?? null);
        context.isSupporter = profile.role === 'Supporter' || profile.supportPoints != null;
    } catch (error) {
        console.error('Failed to refresh Supporter lifecycle overview:', error);
    }
}

function renderDetail(profile) {
    document.getElementById('detailContainer').style.display = 'grid';

    const isStaff = profile.accountType === 'Staff';

    // --- Header ---
    document.getElementById('fullName').textContent = profile.fullName || 'Unknown';
    document.getElementById('emailValue').textContent = profile.email || 'N/A';
    document.getElementById('emailValue').title = profile.email || 'N/A';
    document.getElementById('phoneValue').textContent = profile.phoneNumber || 'N/A';

    if(profile.avatarUrl) {
        document.getElementById('avatarImage').src = profile.avatarUrl;
    } else {
        document.getElementById('avatarImage').src = avatarDataUrl(profile.fullName);
    }

    const normalizedStatus = (profile.status || 'active').toLowerCase();
    const statusBadge = document.getElementById('statusBadge');
    statusBadge.textContent = normalizedStatus === 'pending' ? 'Awaiting email verification' : profile.status ? profile.status.charAt(0).toUpperCase() + profile.status.slice(1) : 'Active';
    const indicator = document.getElementById('statusIndicator');

    if(normalizedStatus === 'suspended') {
        statusBadge.className = 'badge badge-danger';
        indicator.className = 'status-indicator suspended';
    } else if(normalizedStatus === 'inactive' || normalizedStatus === 'deleted') {
        statusBadge.className = 'badge badge-secondary';
        indicator.className = 'status-indicator offline';
    } else {
        statusBadge.className = 'badge badge-success';
        indicator.className = 'status-indicator';
    }

    document.getElementById('roleBadge').textContent = profile.role || (isStaff ? 'Staff' : 'User');
    document.getElementById('codeBadge').textContent = profile.code || 'N/A';

    if (profile.joinedAt) {
        document.getElementById('joinedValue').textContent = new Date(profile.joinedAt).toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
    }

    // --- Personal Information ---
    document.getElementById('piFullName').textContent = profile.fullName || 'N/A';
    document.getElementById('piEmail').textContent = profile.email || 'N/A';
    document.getElementById('piPhone').textContent = profile.phoneNumber || 'N/A';

    if (isStaff) {
        // Staff don't have DOB, Gender, Address in DB
        document.getElementById('rowDob').style.display = 'none';
        document.getElementById('rowGender').style.display = 'none';
        document.getElementById('rowAddress').style.display = 'none';

        // Show assigned area in header if available
        if (profile.assignedArea) {
            document.getElementById('locationItem').style.display = 'flex';
            document.getElementById('locationValue').textContent = profile.assignedArea;
        }

        // Hide eKYC
        document.getElementById('cardEkyc').style.display = 'none';

        // Hide Performance (unless you want to map something else for staff later)
        document.getElementById('cardPerformance').style.display = 'none';
        document.getElementById('credibilityHistorySection').style.display = 'none';
        document.getElementById('restoreRequestsSection').style.display = 'none';
    } else {
        document.getElementById('piDob').textContent = profile.dateOfBirth ? profile.dateOfBirth : 'N/A';
        document.getElementById('piGender').textContent = profile.gender || 'N/A';
        document.getElementById('piAddress').textContent = profile.address || 'N/A';

        // eKYC Logic
        if (profile.ekycStatus) {
            document.getElementById('ekycStatusValue').textContent = profile.ekycStatus || 'N/A';
            if (profile.ekycSubmittedAt) {
                document.getElementById('ekycDate').textContent = new Date(profile.ekycSubmittedAt).toLocaleString();
            }
            if (profile.ekycDocumentReference) {
                const documentUrl = new URL(profile.ekycDocumentReference, window.location.href);
                if (['https:', 'http:'].includes(documentUrl.protocol)) document.getElementById('ekycLink').href = documentUrl.href;
                else document.getElementById('ekycLink').removeAttribute('href');
            } else {
                document.getElementById('ekycLink').textContent = 'No Document';
                document.getElementById('ekycLink').removeAttribute('href');
            }

            const ebadge = document.getElementById('ekycStatusBadge');
            ebadge.textContent = profile.ekycStatus;
            if (profile.ekycStatus === 'approved') ebadge.className = 'badge badge-success';
            else if (profile.ekycStatus === 'rejected') ebadge.className = 'badge badge-danger';
            else ebadge.className = 'badge badge-warning';
        } else {
            document.getElementById('ekycStatusValue').textContent = 'Not Submitted';
            document.getElementById('ekycStatusBadge').textContent = 'Pending';
            document.getElementById('ekycStatusBadge').className = 'badge badge-secondary';
        }

        // Credibility / Performance
        const boxSupportPoints = document.getElementById('boxSupportPoints');
        if (profile.role === 'Supporter' || profile.supportPoints != null) {
            if (boxSupportPoints) boxSupportPoints.style.display = 'block';
            const statSupport = document.getElementById('statSupportPoints');
            if (statSupport) statSupport.textContent = `${profile.supportPoints ?? 0} / 100`;
            const supportBar = document.getElementById('adminSupportPointBar');
            const supportPoints = Math.max(0, Math.min(100, Number(profile.supportPoints ?? 0)));
            if (supportBar) {
                supportBar.style.width = `${supportPoints}%`;
                supportBar.dataset.status = supportPoints < 30 ? 'demoted' : supportPoints < 50 ? 'probation' : 'active';
            }
            renderSupporterLifecycle(profile.supporterLifecycle);
            for (const id of ['statAssigned', 'statCompleted', 'statCancelled', 'statDeclined', 'statSuccess', 'statResponse']) {
                document.getElementById(id).textContent = '…';
            }

            const score = profile.credibilityScore || 0;
            document.getElementById('statScore').textContent = score;
            const scoreBar = document.getElementById('scoreBar');
            scoreBar.style.width = Math.min(score, 100) + '%';
            if (score < 50) scoreBar.style.background = '#ef4444';
            else if (score < 80) scoreBar.style.background = '#eab308';
            else scoreBar.style.background = '#10b981';

        } else {
            // Standard User has Credibility score but no support performance
            if (boxSupportPoints) boxSupportPoints.style.display = 'none';
            renderSupporterLifecycle(null);
            document.getElementById('statAssigned').parentElement.style.display = 'none';
            document.getElementById('statCompleted').parentElement.style.display = 'none';
            document.getElementById('statCancelled').parentElement.style.display = 'none';
            document.getElementById('statDeclined').parentElement.style.display = 'none';
            document.getElementById('statSuccess').parentElement.style.display = 'none';
            document.getElementById('statResponse').parentElement.style.display = 'none';

            const score = profile.credibilityScore || 0;
            document.getElementById('statScore').textContent = score;
            document.getElementById('scoreBar').style.width = Math.min(score, 100) + '%';
        }
    }
}

function renderSupporterLifecycle(lifecycle) {
    const section = document.getElementById('accountLifecycle');
    if (!section) return;
    section.hidden = !lifecycle;
    if (!lifecycle) return;
    const badge = document.getElementById('accountLifecycleBadge');
    badge.textContent = lifecycle.statusLabel || lifecycle.supporterStatus || 'Unknown';
    badge.dataset.status = String(lifecycle.supporterStatus || 'unknown').toLowerCase();
    section.dataset.status = badge.dataset.status;
    document.getElementById('accountLifecycleDescription').textContent = lifecycle.statusDescription || '';
    document.getElementById('accountDemotionCount').textContent = String(lifecycle.demotionCount ?? 0);
    document.getElementById('accountLastDemoted').textContent = lifecycle.lastDemotedAt ? new Date(lifecycle.lastDemotedAt).toLocaleString() : 'Not available';
    document.getElementById('accountDemotionReason').textContent = lifecycle.lastDemotionReason || 'Not available';
    document.getElementById('accountCooldownUntil').textContent = lifecycle.cooldownUntil ? new Date(lifecycle.cooldownUntil).toLocaleString() : 'Not applicable';
    const container = document.getElementById('accountLifecycleEvents');
    container.replaceChildren();
    for (const item of Array.isArray(lifecycle.events) ? lifecycle.events : []) {
        const row = document.createElement('div');
        const title = document.createElement('strong');
        title.textContent = String(item.eventType || 'status_changed').replaceAll('_', ' ');
        const detail = document.createElement('span');
        detail.textContent = `${new Date(item.effectiveAt).toLocaleString()} · ${item.reason || 'No reason provided'}`;
        row.append(title, detail);
        container.append(row);
    }
}

function setupEventHandlers(profile, type, session) {
    const canEdit = session.role === 'Administrator';
    for (const id of ['btnEditProfile', 'btnToggleStatus', 'btnDeleteAccount']) {
        const button = document.getElementById(id);
        if (button) button.hidden = !canEdit || (id !== 'btnEditProfile' && profile.id === session.userId);
    }
    // 1. Edit Profile Modal
    const btnEditProfile = document.getElementById('btnEditProfile');
    const editProfileModal = document.getElementById('editProfileModal');
    const closeEditProfileModal = document.getElementById('closeEditProfileModal');
    const cancelEditProfile = document.getElementById('cancelEditProfile');
    const saveEditProfile = document.getElementById('saveEditProfile');
    const editProfileForm = document.getElementById('editProfileForm');

    btnEditProfile.onclick = () => {
        // Pre-fill data
        document.getElementById('editFullName').value = profile.fullName || '';
        document.getElementById('editEmail').value = profile.email || '';
        editProfileModal.classList.add('active');
    };

    const closeProfile = () => editProfileModal.classList.remove('active');
    closeEditProfileModal.onclick = closeProfile;
    cancelEditProfile.onclick = closeProfile;

    saveEditProfile.onclick = async () => {
        if (saveEditProfile.disabled) return;
        if (!editProfileForm.checkValidity()) {
            editProfileForm.reportValidity();
            return;
        }

        const data = {
            fullName: document.getElementById('editFullName').value,
            email: document.getElementById('editEmail').value,
            // Preserve fields that are no longer editable in this dialog.
            phoneNumber: profile.phoneNumber ?? null,
            dateOfBirth: profile.dateOfBirth ?? null,
            gender: profile.gender ?? null,
            address: profile.address ?? null
        };

        saveEditProfile.disabled = true;
        try {
            await accountService.updateAccountBasicInfo(profile.code, type, data);
            await showNotice({ title: "Profile updated", message: "The account profile was updated successfully.", tone: "success" });
            window.location.reload();
        } catch (error) {
            await showNotice({ title: "Profile not updated", message: error.message || "Failed to update profile.", tone: "danger" });
            console.error(error);
        } finally {
            saveEditProfile.disabled = false;
        }
    };

    mountAccountStatusActions(profile, type, session);

    // 3. Edit Credibility Score
    const btnEditScore = document.getElementById('btnEditScore');
    const editScoreModal = document.getElementById('editScoreModal');
    const closeEditScoreModal = document.getElementById('closeEditScoreModal');
    const cancelEditScore = document.getElementById('cancelEditScore');
    const saveEditScore = document.getElementById('saveEditScore');
    const editScoreForm = document.getElementById('editScoreForm');
    const editScoreFeedback = document.getElementById('credibilityUpdateFeedback');

    if (btnEditScore) btnEditScore.hidden = session.role !== 'Administrator';
    if (btnEditScore && session.role === 'Administrator') {
        btnEditScore.onclick = () => {
            document.getElementById('editScoreValue').value = '';
            document.getElementById('editScoreReason').value = '';
            editScoreFeedback.textContent = '';
            document.getElementById('currentScoreHint').textContent =
                `Current score: ${document.getElementById('statScore').textContent}. Use a positive value to add points or a negative value to deduct points.`;
            editScoreModal.classList.add('active');
            document.getElementById('editScoreValue').focus();
        };

        const closeScore = () => {
            editScoreModal.classList.remove('active');
            editScoreFeedback.textContent = '';
        };
        closeEditScoreModal.onclick = closeScore;
        cancelEditScore.onclick = closeScore;

        saveEditScore.onclick = async () => {
            if (saveEditScore.disabled) return;
            if (!editScoreForm.checkValidity()) {
                editScoreForm.reportValidity();
                return;
            }

            const pointDelta = Number.parseInt(document.getElementById('editScoreValue').value, 10);
            const reason = document.getElementById('editScoreReason').value.trim();
            if (!Number.isInteger(pointDelta) || pointDelta === 0) {
                editScoreFeedback.textContent = 'Point change must be a non-zero whole number.';
                return;
            }
            saveEditScore.disabled = true;
            editScoreFeedback.textContent = 'Saving credibility points...';

            try {
                const result = await credibilityService.updateCredibilityPoint({
                    targetUserId: profile.id,
                    pointDelta,
                    reason,
                    idempotencyKey: crypto.randomUUID()
                });
                renderCredibilitySummary(result);
                historyState.pageNumber = 1;
                await loadCredibilityHistory(profile.id);
                closeScore();
            } catch (error) {
                editScoreFeedback.textContent = error.message || 'Failed to update credibility points.';
                console.error(error);
            } finally {
                saveEditScore.disabled = false;
            }
        };
    }

    setupSupportPointEditor(profile, session);
}

function setupSupportPointEditor(profile, session) {
    const button = document.getElementById('btnEditSupportPoints');
    const allowed = session.role === 'Administrator' && profile.role === 'Supporter';
    button.hidden = !allowed;
    if (!allowed) return;
    const modal = document.getElementById('editSupportPointsModal');
    const form = document.getElementById('editSupportPointsForm');
    const feedback = document.getElementById('supportPointUpdateFeedback');
    const close = () => { modal.classList.remove('active'); feedback.textContent = ''; };
    button.addEventListener('click', () => {
        document.getElementById('supportPointDelta').value = '';
        document.getElementById('supportPointReason').value = '';
        modal.classList.add('active');
        document.getElementById('supportPointDelta').focus();
    });
    document.getElementById('closeEditSupportPointsModal').addEventListener('click', close);
    document.getElementById('cancelEditSupportPoints').addEventListener('click', close);
    document.getElementById('saveSupportPoints').addEventListener('click', async event => {
        if (!form.reportValidity()) return;
        const submit = event.currentTarget;
        submit.disabled = true;
        feedback.textContent = 'Saving support points...';
        try {
            await supporterPerformanceService.updatePoints({
                targetUserId: profile.id,
                pointDelta: Number.parseInt(document.getElementById('supportPointDelta').value, 10),
                reason: document.getElementById('supportPointReason').value,
                idempotencyKey: crypto.randomUUID()
            });
            supportHistoryState.pageNumber = 1;
            await Promise.all([
                loadSupporterPerformance(profile.id),
                loadSupportPointHistory(profile.id)
            ]);
            close();
        } catch (error) {
            feedback.textContent = error.message || 'Failed to update support points.';
        } finally {
            submit.disabled = false;
        }
    });
}

async function loadCurrentCredibility(userId) {
    try {
        const credibility = await credibilityService.fetchCurrentCredibility(userId);
        renderCredibilitySummary(credibility);
    } catch (error) {
        document.getElementById('credibilityStatus').textContent = 'Unavailable';
        console.error('Failed to load current credibility:', error);
    }
}

async function loadSupporterPerformance(userId) {
    try {
        const data = await supporterPerformanceService.getPerformance(userId);
        const supportPoints = Math.max(0, Math.min(100, Number(data.supportPoints ?? 0)));
        document.getElementById('statSupportPoints').textContent = `${supportPoints} / 100`;
        const supportBar = document.getElementById('adminSupportPointBar');
        if (supportBar) {
            supportBar.style.width = `${supportPoints}%`;
            supportBar.dataset.status = supportPoints < 30 ? 'demoted' : supportPoints < 50 ? 'probation' : 'active';
        }
        renderSupporterLifecycle(data.lifecycle ?? null);
        document.getElementById('statAssigned').textContent = String(data.assignedTasks ?? 0);
        document.getElementById('statCompleted').textContent = String(data.completedTasks ?? 0);
        document.getElementById('statCancelled').textContent = String(data.cancelledTasks ?? 0);
        document.getElementById('statDeclined').textContent = String(data.declinedTasks ?? 0);
        document.getElementById('statSuccess').textContent = `${Number(data.successRate ?? 0).toFixed(1)}%`;
        const seconds = Number(data.averageResponseSeconds ?? 0);
        document.getElementById('statResponse').textContent = `${Math.floor(seconds / 60)}m ${Math.floor(seconds % 60)}s`;
    } catch (error) {
        console.error('Failed to load supporter performance:', error);
    }
}

function renderCredibilitySummary(credibility) {
    if (!credibility) return;
    const score = Number(credibility.credibilityScore ?? 0);
    document.getElementById('statScore').textContent = String(score);
    const scoreBar = document.getElementById('scoreBar');
    scoreBar.style.width = `${Math.max(0, Math.min(score, 100))}%`;
    scoreBar.style.background = score < 50 ? '#ef4444' : score < 80 ? '#eab308' : '#10b981';

    const status = document.getElementById('credibilityStatus');
    status.textContent = credibility.credibilityStatus || 'Unknown';
    status.className = `badge ${credibilityService.getStatusBadgeClass(credibility.credibilityStatus)}`;
    if (Object.hasOwn(credibility, 'supporterLifecycle')) {
        renderSupporterLifecycle(credibility.supporterLifecycle);
    }
}

function setupCredibilityPanels(userId, access, isSupporter) {
    if (access.canViewHistory) {
        let activeHistory = 'credibility';
        const tabs = [...document.querySelectorAll('[data-account-point-history]')];
        const selectHistory = type => {
            if (type === 'support' && !isSupporter) return;
            activeHistory = type;
            tabs.forEach(tab => tab.setAttribute('aria-selected', String(tab.dataset.accountPointHistory === type)));
            document.getElementById('accountCredibilityHistoryPanel').hidden = type !== 'credibility';
            document.getElementById('accountSupportHistoryPanel').hidden = type !== 'support';
            if (type === 'support') void loadSupportPointHistory(userId);
            else void loadCredibilityHistory(userId);
        };
        tabs.forEach(tab => tab.addEventListener('click', () => selectHistory(tab.dataset.accountPointHistory)));
        document.getElementById('btnReloadHistory').addEventListener('click', () => {
            if (activeHistory === 'support') void loadSupportPointHistory(userId);
            else void loadCredibilityHistory(userId);
        });
        document.getElementById('historyPrevious').addEventListener('click', () => {
            if (historyState.pageNumber <= 1) return;
            historyState.pageNumber -= 1;
            void loadCredibilityHistory(userId);
        });
        document.getElementById('historyNext').addEventListener('click', () => {
            if (historyState.pageNumber >= historyState.totalPages) return;
            historyState.pageNumber += 1;
            void loadCredibilityHistory(userId);
        });
        document.getElementById('supportHistoryPrevious').addEventListener('click', () => {
            if (supportHistoryState.pageNumber <= 1) return;
            supportHistoryState.pageNumber -= 1;
            void loadSupportPointHistory(userId);
        });
        document.getElementById('supportHistoryNext').addEventListener('click', () => {
            if (supportHistoryState.pageNumber >= supportHistoryState.totalPages) return;
            supportHistoryState.pageNumber += 1;
            void loadSupportPointHistory(userId);
        });
    }

    if (!access.canManageRestoreRequests) return;

    let activeRestoreType = 'credibility';
    const restoreTabs = [...document.querySelectorAll('[data-account-restore-type]')];
    const loadActiveRestoreRequests = () => activeRestoreType === 'support'
        ? loadSupportRestoreRequests(userId)
        : loadRestoreRequests(userId);
    const selectRestoreType = type => {
        if (type === 'support' && !isSupporter) return;
        activeRestoreType = type;
        restoreTabs.forEach(tab => tab.setAttribute(
            'aria-selected',
            String(tab.dataset.accountRestoreType === type)
        ));
        document.getElementById('accountCredibilityRestorePanel').hidden = type !== 'credibility';
        document.getElementById('accountSupportRestorePanel').hidden = type !== 'support';
        void loadActiveRestoreRequests();
    };
    restoreTabs.forEach(tab => tab.addEventListener(
        'click',
        () => selectRestoreType(tab.dataset.accountRestoreType)
    ));

    document.getElementById('restoreStatusFilter').addEventListener('change', () => {
        restoreState.pageNumber = 1;
        supportRestoreState.pageNumber = 1;
        void loadActiveRestoreRequests();
    });
    document.getElementById('restorePrevious').addEventListener('click', () => {
        if (restoreState.pageNumber <= 1) return;
        restoreState.pageNumber -= 1;
        void loadRestoreRequests(userId);
    });
    document.getElementById('restoreNext').addEventListener('click', () => {
        if (restoreState.pageNumber >= restoreState.totalPages) return;
        restoreState.pageNumber += 1;
        void loadRestoreRequests(userId);
    });
    document.getElementById('supportRestorePrevious').addEventListener('click', () => {
        if (supportRestoreState.pageNumber <= 1) return;
        supportRestoreState.pageNumber -= 1;
        void loadSupportRestoreRequests(userId);
    });
    document.getElementById('supportRestoreNext').addEventListener('click', () => {
        if (supportRestoreState.pageNumber >= supportRestoreState.totalPages) return;
        supportRestoreState.pageNumber += 1;
        void loadSupportRestoreRequests(userId);
    });

    const reviewModal = document.getElementById('reviewRestoreModal');
    const closeReview = () => {
        reviewModal.classList.remove('active');
        selectedRestoreRequest = null;
        document.getElementById('reviewRestoreFeedback').textContent = '';
        document.getElementById('reviewDecision').disabled = false;
        document.getElementById('reviewRestoredPoints').disabled = false;
        document.getElementById('reviewNote').disabled = false;
        document.getElementById('submitReviewRestore').hidden = false;
        document.getElementById('cancelReviewRestore').textContent = 'Cancel';
    };
    document.getElementById('closeReviewRestoreModal').addEventListener('click', closeReview);
    document.getElementById('cancelReviewRestore').addEventListener('click', closeReview);
    document.getElementById('reviewDecision').addEventListener('change', updateRestoreReviewForm);
    document.getElementById('submitReviewRestore').addEventListener('click', async () => {
        if (!selectedRestoreRequest) return;
        const form = document.getElementById('reviewRestoreForm');
        if (!form.checkValidity()) {
            form.reportValidity();
            return;
        }

        const decision = document.getElementById('reviewDecision').value;
        const reviewNote = document.getElementById('reviewNote').value.trim();
        const restoredPoints = decision === 'approved'
            ? Number.parseInt(document.getElementById('reviewRestoredPoints').value, 10)
            : null;
        const submit = document.getElementById('submitReviewRestore');
        const feedback = document.getElementById('reviewRestoreFeedback');
        submit.disabled = true;
        feedback.textContent = 'Saving review...';
        try {
            const reviewPayload = {
                decision,
                reviewNote,
                restoredPoints
            };
            if (selectedRestoreRequest.type === 'support') {
                await supporterPerformanceService.reviewRestoreRequest(
                    selectedRestoreRequest.item.restoreRequestId,
                    reviewPayload
                );
            } else {
                await credibilityService.reviewRestoreRequest(
                    selectedRestoreRequest.item.restoreRequestId,
                    reviewPayload
                );
            }
            const reviewedType = selectedRestoreRequest.type;
            closeReview();
            if (reviewedType === 'support') {
                supportHistoryState.pageNumber = 1;
                supportRestoreState.pageNumber = 1;
                await Promise.all([
                    loadAccountLifecycleOverview(activeDetailRealtimeContext),
                    loadSupporterPerformance(userId),
                    loadSupportPointHistory(userId),
                    loadSupportRestoreRequests(userId)
                ]);
            } else {
                historyState.pageNumber = 1;
                restoreState.pageNumber = 1;
                await Promise.all([
                    loadCurrentCredibility(userId),
                    loadCredibilityHistory(userId),
                    loadRestoreRequests(userId)
                ]);
            }
        } catch (error) {
            feedback.textContent = error.message || 'Failed to review restore request.';
            console.error('Failed to review restore request:', error);
        } finally {
            submit.disabled = false;
        }
    });
}

async function loadCredibilityHistory(userId) {
    const feedback = document.getElementById('credibilityHistoryFeedback');
    const body = document.getElementById('credibilityHistoryBody');
    feedback.textContent = 'Loading credibility history...';
    body.replaceChildren();

    try {
        const result = await credibilityService.fetchCredibilityHistory({
            targetUserId: userId,
            pageNumber: historyState.pageNumber,
            pageSize: 10
        });
        historyState.pageNumber = result.pageNumber;
        historyState.totalPages = Math.max(result.totalPages, 1);
        feedback.textContent = result.totalItems === 0 ? 'No credibility history found.' : '';
        result.items.forEach(item => {
            const row = document.createElement('tr');
            appendTextCell(row, new Date(item.createdAt).toLocaleString());
            appendTextCell(row, item.pointDelta > 0 ? `+${item.pointDelta}` : String(item.pointDelta), item.pointDelta > 0 ? 'point-positive' : 'point-negative');
            appendTextCell(row, item.balanceAfter);
            appendTextCell(row, item.reason);
            body.append(row);
        });
        updatePagination('history', historyState);
    } catch (error) {
        feedback.textContent = error.message || 'Failed to load credibility history.';
        updatePagination('history', historyState);
        console.error('Failed to load credibility history:', error);
    }
}

async function loadSupportPointHistory(userId) {
    const feedback = document.getElementById('accountSupportHistoryFeedback');
    const body = document.getElementById('accountSupportHistoryBody');
    feedback.textContent = 'Loading Support Point history...';
    body.replaceChildren();
    try {
        const result = await supporterPerformanceService.getHistory({
            targetUserId: userId,
            pageNumber: supportHistoryState.pageNumber,
            pageSize: 10
        });
        supportHistoryState.pageNumber = result.pageNumber;
        supportHistoryState.totalPages = Math.max(result.totalPages, 1);
        feedback.textContent = result.totalItems === 0 ? 'No Support Point history found.' : '';
        result.items.forEach(item => {
            const row = document.createElement('tr');
            appendTextCell(row, new Date(item.createdAt).toLocaleString());
            appendTextCell(row, item.pointDelta > 0 ? `+${item.pointDelta}` : String(item.pointDelta), item.pointDelta > 0 ? 'point-positive' : 'point-negative');
            appendTextCell(row, item.balanceAfter);
            appendTextCell(row, item.reason);
            body.append(row);
        });
        updatePagination('supportHistory', supportHistoryState);
    } catch (error) {
        feedback.textContent = error.message || 'Failed to load Support Point history.';
        updatePagination('supportHistory', supportHistoryState);
        console.error('Failed to load Support Point history:', error);
    }
}

async function loadRestoreRequests(userId) {
    const feedback = document.getElementById('restoreRequestsFeedback');
    const body = document.getElementById('restoreRequestsBody');
    feedback.textContent = 'Loading restore requests...';
    body.replaceChildren();

    try {
        const result = await credibilityService.fetchRestoreRequests({
            targetUserId: userId,
            status: document.getElementById('restoreStatusFilter').value,
            pageNumber: restoreState.pageNumber,
            pageSize: 10
        });
        restoreState.pageNumber = result.pageNumber;
        restoreState.totalPages = Math.max(result.totalPages, 1);
        feedback.textContent = result.totalItems === 0 ? 'No restore requests found.' : '';
        result.items.forEach(item => {
            const row = document.createElement('tr');
            appendTextCell(row, new Date(item.createdAt).toLocaleString());
            appendTextCell(row, String(item.pointDelta), 'point-negative');
            appendTextCell(row, item.historyReason);
            appendTextCell(row, item.requestContent);
            const statusLabel = item.status === 'approved' && item.restoredPoints
                ? `approved (+${item.restoredPoints})`
                : item.status;
            const statusCell = appendTextCell(row, statusLabel);
            statusCell.classList.add(`restore-status-${item.status}`);
            const actionCell = document.createElement('td');
            if (item.status === 'pending') {
                const reviewButton = document.createElement('button');
                reviewButton.type = 'button';
                reviewButton.className = 'btn-outline btn-sm';
                reviewButton.textContent = 'Review';
                reviewButton.addEventListener('click', () => openRestoreReview(item, 'credibility'));
                actionCell.append(reviewButton);
            } else {
                actionCell.textContent = item.reviewNote || 'Reviewed';
            }
            row.append(actionCell);
            body.append(row);
        });
        const deepLinkedRequest = result.items.find(
            item => item.restoreRequestId === deepLinkedRestoreRequestId
        );
        if (deepLinkedRequest) {
            deepLinkedRestoreRequestId = null;
            openRestoreReview(deepLinkedRequest, 'credibility');
        }
        updatePagination('restore', restoreState);
    } catch (error) {
        feedback.textContent = error.message || 'Failed to load restore requests.';
        updatePagination('restore', restoreState);
        console.error('Failed to load restore requests:', error);
    }
}

async function loadSupportRestoreRequests(userId) {
    const feedback = document.getElementById('supportRestoreRequestsFeedback');
    const body = document.getElementById('supportRestoreRequestsBody');
    feedback.textContent = 'Loading Support Point restore requests...';
    body.replaceChildren();

    try {
        const result = await supporterPerformanceService.getRestoreRequests({
            requesterUserId: userId,
            status: document.getElementById('restoreStatusFilter').value,
            pageNumber: supportRestoreState.pageNumber,
            pageSize: 10
        });
        supportRestoreState.pageNumber = result.pageNumber;
        supportRestoreState.totalPages = Math.max(result.totalPages, 1);
        feedback.textContent = result.totalItems === 0
            ? 'No Support Point restore requests found.'
            : '';
        result.items.forEach(item => {
            const row = document.createElement('tr');
            appendTextCell(row, new Date(item.createdAt).toLocaleString());
            appendTextCell(row, `-${item.deductedPoints}`, 'point-negative');
            appendTextCell(row, item.deductionReason);
            appendTextCell(row, item.requestContent);
            const statusLabel = item.status === 'approved' && item.restoredPoints
                ? `approved (+${item.restoredPoints})`
                : item.status;
            const statusCell = appendTextCell(row, statusLabel);
            statusCell.classList.add(`restore-status-${item.status}`);
            const actionCell = document.createElement('td');
            {
                const detailButton = document.createElement('button');
                detailButton.type = 'button';
                detailButton.className = 'btn-outline btn-sm';
                detailButton.textContent = item.status === 'pending' ? 'Review' : 'View';
                detailButton.addEventListener('click', async () => {
                    detailButton.disabled = true;
                    feedback.textContent = 'Loading request details...';
                    try {
                        const detail = await supporterPerformanceService.getRestoreRequestById(
                            item.restoreRequestId
                        );
                        feedback.textContent = '';
                        openRestoreReview(detail, 'support');
                    } catch (error) {
                        feedback.textContent = error.message || 'Failed to load the restore request.';
                    } finally {
                        detailButton.disabled = false;
                    }
                });
                actionCell.append(detailButton);
            }
            row.append(actionCell);
            body.append(row);
        });
        const deepLinkedRequest = result.items.find(
            item => item.restoreRequestId === deepLinkedRestoreRequestId
        );
        if (deepLinkedRequest) {
            deepLinkedRestoreRequestId = null;
            const detail = await supporterPerformanceService.getRestoreRequestById(
                deepLinkedRequest.restoreRequestId
            );
            openRestoreReview(detail, 'support');
        }
        updatePagination('supportRestore', supportRestoreState);
    } catch (error) {
        feedback.textContent = error.message || 'Failed to load Support Point restore requests.';
        updatePagination('supportRestore', supportRestoreState);
        console.error('Failed to load Support Point restore requests:', error);
    }
}

function openRestoreReview(item, type) {
    selectedRestoreRequest = { type, item };
    const isPending = item.status === 'pending';
    const maximumPoints = type === 'support'
        ? Number(item.deductedPoints)
        : Math.abs(item.pointDelta);
    document.getElementById('reviewRestoreTitle').textContent = `${isPending ? 'Review' : 'View'} ${
        type === 'support' ? 'Support Point' : 'credibility'
    } restore request`;
    document.getElementById('reviewDeduction').textContent = `-${maximumPoints} points`;
    document.getElementById('reviewOriginalReason').textContent = type === 'support'
        ? item.deductionReason
        : item.historyReason;
    document.getElementById('reviewRequestReason').textContent = item.requestContent;
    const decision = document.getElementById('reviewDecision');
    decision.value = isPending ? 'approved' : item.status;
    decision.disabled = !isPending;
    const restoredPoints = document.getElementById('reviewRestoredPoints');
    restoredPoints.max = String(maximumPoints);
    restoredPoints.value = String(isPending ? maximumPoints : (item.restoredPoints ?? ''));
    restoredPoints.disabled = !isPending;
    document.getElementById('reviewPointsHint').textContent = isPending
        ? `Maximum: ${maximumPoints} points.`
        : `Originally deducted: ${maximumPoints} points.`;
    const reviewNote = document.getElementById('reviewNote');
    reviewNote.value = isPending ? '' : (item.reviewNote || 'No review note.');
    reviewNote.disabled = !isPending;
    document.getElementById('reviewRestoreFeedback').textContent = '';
    document.getElementById('submitReviewRestore').hidden = !isPending;
    document.getElementById('cancelReviewRestore').textContent = isPending ? 'Cancel' : 'Close';
    updateRestoreReviewForm();
    document.getElementById('reviewRestoreModal').classList.add('active');
    (isPending ? reviewNote : document.getElementById('cancelReviewRestore')).focus();
}

function updateRestoreReviewForm() {
    const approved = document.getElementById('reviewDecision').value === 'approved';
    document.getElementById('restoredPointsGroup').style.display = approved ? 'block' : 'none';
    document.getElementById('reviewRestoredPoints').required = approved &&
        selectedRestoreRequest?.item?.status === 'pending';
}

function appendTextCell(row, value, className = '') {
    const cell = document.createElement('td');
    cell.textContent = value ?? '';
    if (className) cell.classList.add(className);
    row.append(cell);
    return cell;
}

function updatePagination(prefix, state) {
    document.getElementById(`${prefix}PageLabel`).textContent = `Page ${state.pageNumber} of ${state.totalPages}`;
    document.getElementById(`${prefix}Previous`).disabled = state.pageNumber <= 1;
    document.getElementById(`${prefix}Next`).disabled = state.pageNumber >= state.totalPages;
}

if (typeof document !== 'undefined' && document.getElementById?.('loadingIndicator')) void init();

const detailRealtimeEvents = [
    'sos:account-changed',
    'sos:supporter-registration-changed',
    'sos:credibility-changed',
    'sos:support-points-changed',
    'sos:supporter-lifecycle-changed',
    'sos:supporter-performance-changed',
    'sos:restore-request-changed',
    'sos:credibility-support-sync'
];
if (typeof document !== 'undefined' && typeof document.addEventListener === 'function') {
    for (const eventName of detailRealtimeEvents) {
        document.addEventListener(eventName, scheduleDetailRealtimeRefresh);
    }
}
if (typeof window !== 'undefined' && typeof window.addEventListener === 'function') {
    window.addEventListener('pagehide', () => {
        if (detailRealtimeTimer !== null) window.clearTimeout(detailRealtimeTimer);
        for (const eventName of detailRealtimeEvents) {
            document.removeEventListener?.(eventName, scheduleDetailRealtimeRefresh);
        }
    }, { once: true });
}

// Keep modal keyboard navigation inside the visible dialog and return focus on close.
for (const modal of document.querySelectorAll?.('.modal') || []) {
    let trigger;
    const observer = new MutationObserver(() => {
        if (modal.classList.contains('active')) {
            trigger = document.activeElement;
            modal.querySelector('input, button')?.focus();
        } else { trigger?.focus(); }
    });
    observer.observe(modal, { attributes: true, attributeFilter: ['class'] });
    modal.addEventListener('click', event => { if (event.target === modal) modal.classList.remove('active'); });
    modal.addEventListener('keydown', event => {
        if (event.key === 'Escape') { event.preventDefault(); modal.classList.remove('active'); }
        if (event.key !== 'Tab') return;
        const controls = [...modal.querySelectorAll('button, input, select, a[href]')].filter(element => !element.disabled && element.getClientRects().length);
        const first = controls[0], last = controls.at(-1);
        if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last?.focus(); }
        else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first?.focus(); }
    });
    window.addEventListener?.('pagehide', () => observer.disconnect(), { once: true });
}
