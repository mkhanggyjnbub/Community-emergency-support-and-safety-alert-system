import { accountService } from '../services/accountService.js';
import { credibilityService } from '../services/credibilityService.js';
import { avatarDataUrl } from '../utils/avatar.js';
import { accountPageParameters } from '../utils/accountNavigation.js';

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
    const id = parameters.get('id')?.trim();
    const type = parameters.get('type') || 'user';
    if (!id || !['user', 'staff'].includes(type)) {
        showError('No account selected. Open an account using View in the account list.');
        return;
    }
    try {
        const detail = await accountService.getAccountDetail(id, type);
        if (!detail) { showError('Account not found. Return to the account list and select another account.'); return; }
        if (type === 'user') {
            const credibility = await credibilityService.getCurrent(detail.id);
            detail.credibilityScore = credibility.credibilityScore;
            detail.credibilityStatus = credibility.credibilityStatus;
        }
        loading.style.display = 'none';
        renderDetail(detail);
        setupEventHandlers(detail, type, session);
    } catch (error) {
        showError(error.message || 'Could not load account details. Please try again.');
    }
}

function renderDetail(profile) {
    document.getElementById('detailContainer').style.display = 'grid';

    const isStaff = profile.accountType === 'Staff';

    // --- Header ---
    document.getElementById('fullName').textContent = profile.fullName || 'Unknown';
    document.getElementById('emailValue').textContent = profile.email || 'N/A';
    document.getElementById('phoneValue').textContent = profile.phoneNumber || 'N/A';

    if(profile.avatarUrl) {
        document.getElementById('avatarImage').src = profile.avatarUrl;
    } else {
        document.getElementById('avatarImage').src = avatarDataUrl(profile.fullName);
    }

    const normalizedStatus = (profile.status || 'active').toLowerCase();
    statusBadge.textContent = profile.status ? profile.status.charAt(0).toUpperCase() + profile.status.slice(1) : 'Active';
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
        if (profile.role === 'Supporter') {
            document.getElementById('statDone').textContent = profile.tasksDone || 0;
            document.getElementById('statResolved').textContent = profile.tasksResolved || 0;

            const avgSec = profile.avgResponseSeconds || 0;
            const min = Math.floor(avgSec / 60);
            const sec = Math.floor(avgSec % 60);
            document.getElementById('statResponse').textContent = `${min}m ${sec}s`;

            const score = profile.credibilityScore || 0;
            document.getElementById('statScore').textContent = score;
            const scoreBar = document.getElementById('scoreBar');
            scoreBar.style.width = Math.min(score, 100) + '%';
            if (score < 50) scoreBar.style.background = '#ef4444';
            else if (score < 80) scoreBar.style.background = '#eab308';
            else scoreBar.style.background = '#10b981';

        } else {
            // Standard User has Credibility score but no support performance
            document.getElementById('statDone').parentElement.style.display = 'none';
            document.getElementById('statResolved').parentElement.style.display = 'none';
            document.getElementById('statResponse').parentElement.style.display = 'none';

            const score = profile.credibilityScore || 0;
            document.getElementById('statScore').textContent = score;
            document.getElementById('scoreBar').style.width = Math.min(score, 100) + '%';
        }
    }
}

function setupEventHandlers(profile, type, session) {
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
        document.getElementById('editPhone').value = profile.phoneNumber || '';

        if (profile.accountType === 'Staff') {
            document.getElementById('userOnlyEditFields').style.display = 'none';
        } else {
            document.getElementById('userOnlyEditFields').style.display = 'block';
            document.getElementById('editDob').value = profile.dateOfBirth || '';
            document.getElementById('editGender').value = profile.gender || 'Male';
            document.getElementById('editAddress').value = profile.address || '';
        }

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
            phoneNumber: document.getElementById('editPhone').value,
            dateOfBirth: document.getElementById('editDob').value || null,
            gender: document.getElementById('editGender').value,
            address: document.getElementById('editAddress').value
        };

        saveEditProfile.disabled = true;
        try {
            await accountService.updateAccountBasicInfo(profile.code, type, data);
            alert("Profile updated successfully!");
            window.location.reload();
        } catch (error) {
            alert("Failed to update profile.");
            console.error(error);
        } finally {
            saveEditProfile.disabled = false;
        }
    };

    // 2. Suspend / Unban Toggle
    const btnToggleStatus = document.getElementById('btnToggleStatus');
    const isSuspended = (profile.status || '').toLowerCase() === 'suspended';

    // Update button visual initially
    if (isSuspended) {
        btnToggleStatus.innerHTML = `
            <svg xmlns="http://www.3.org/2000/svg" fill="none" viewBox="0 0 24 24" stroke-width="1.5" stroke="currentColor"><path stroke-linecap="round" stroke-linejoin="round" d="M9 12.75 11.25 15 15 9.75M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z" /></svg>
            Unban Account
        `;
        btnToggleStatus.className = "btn-outline btn-sm action-btn"; // Green-ish or standard outline
        btnToggleStatus.style.color = "#10b981";
        btnToggleStatus.style.borderColor = "#10b981";
    }

    btnToggleStatus.onclick = async () => {
        if (btnToggleStatus.disabled) return;
        const newStatus = isSuspended ? 'active' : 'suspended';
        const confirmMsg = isSuspended ? "Are you sure you want to unban this account?" : "Are you sure you want to suspend this account?";

        if (!confirm(confirmMsg)) return;

        btnToggleStatus.disabled = true;
        try {
            await accountService.updateAccountStatus(profile.code, type, newStatus);
            alert("Account status updated!");
            window.location.reload();
        } catch (error) {
            alert("Failed to update status.");
            console.error(error);
        } finally {
            btnToggleStatus.disabled = false;
        }
    };

    // 3. Edit Credibility Score
    const btnEditScore = document.getElementById('btnEditScore');
    const editScoreModal = document.getElementById('editScoreModal');
    const closeEditScoreModal = document.getElementById('closeEditScoreModal');
    const cancelEditScore = document.getElementById('cancelEditScore');
    const saveEditScore = document.getElementById('saveEditScore');
    const editScoreForm = document.getElementById('editScoreForm');

    if (btnEditScore) btnEditScore.hidden = session.role !== 'Administrator';
    if (btnEditScore && session.role === 'Administrator') {
        btnEditScore.onclick = () => {
            document.getElementById('editScoreValue').value = profile.credibilityScore || 0;
            document.getElementById('editScoreReason').value = '';
            editScoreModal.classList.add('active');
        };

        const closeScore = () => editScoreModal.classList.remove('active');
        closeEditScoreModal.onclick = closeScore;
        cancelEditScore.onclick = closeScore;

        saveEditScore.onclick = async () => {
            if (saveEditScore.disabled) return;
            if (!editScoreForm.checkValidity()) {
                editScoreForm.reportValidity();
                return;
            }

            const score = parseInt(document.getElementById('editScoreValue').value, 10);
            const reason = document.getElementById('editScoreReason').value.trim();
            const pointDelta = score - (profile.credibilityScore || 0);
            if (pointDelta === 0) {
                alert("The credibility score has not changed.");
                return;
            }
            saveEditScore.disabled = true;

            try {
                await credibilityService.updatePoints({ targetUserId: profile.id, pointDelta, reason });
                alert("Score updated successfully!");
                window.location.reload();
            } catch (error) {
                alert("Failed to update score.");
                console.error(error);
            } finally {
                saveEditScore.disabled = false;
            }
        };
    }
}

if (document.getElementById('loadingIndicator')) void init();

// Keep modal keyboard navigation inside the visible dialog and return focus on close.
for (const modal of document.querySelectorAll('.modal')) {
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
    window.addEventListener('pagehide', () => observer.disconnect(), { once: true });
}
