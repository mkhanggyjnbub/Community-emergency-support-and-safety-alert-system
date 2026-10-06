import { accountService } from '../../js/services/accountService.js';

async function init() {
    const urlParams = new URLSearchParams(window.location.search);
    let id = urlParams.get('id');
    let type = urlParams.get('type');

    if (!id) {
        id = sessionStorage.getItem('viewAccountId');
        type = sessionStorage.getItem('viewAccountType');
    }

    type = type || 'user';

    if (!id) {
        alert("No account ID specified.");
        window.location.href = 'user-management.html';
        return;
    }

    try {
        const detail = await accountService.getAccountDetail(id, type);
        
        document.getElementById('loadingIndicator').style.display = 'none';
        
        if (detail) {
            renderDetail(detail);
            setupEventHandlers(detail, type);
        } else {
            alert("Account not found.");
            window.location.href = 'user-management.html';
        }
    } catch (error) {
        console.error("Failed to load account details:", error);
        alert("Error loading account details.");
        window.location.href = 'user-management.html';
    }
}

function renderDetail(profile) {
    document.getElementById('detailContainer').style.display = 'block';

    const isStaff = profile.accountType === 'Staff';

    // --- Header ---
    document.getElementById('fullName').textContent = profile.fullName || 'Unknown';
    document.getElementById('emailValue').textContent = profile.email || 'N/A';
    document.getElementById('phoneValue').textContent = profile.phoneNumber || 'N/A';
    
    if(profile.avatarUrl) {
        document.getElementById('avatarImage').src = profile.avatarUrl;
    } else {
        document.getElementById('avatarImage').src = `https://ui-avatars.com/api/?name=${encodeURIComponent(profile.fullName || 'User')}&background=0D8ABC&color=fff`;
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
        if (profile.hasEkyc) {
            document.getElementById('ekycStatusValue').textContent = profile.ekycStatus || 'N/A';
            if (profile.ekycSubmittedAt) {
                document.getElementById('ekycDate').textContent = new Date(profile.ekycSubmittedAt).toLocaleString();
            }
            if (profile.ekycDocumentReference) {
                document.getElementById('ekycLink').href = profile.ekycDocumentReference;
            } else {
                document.getElementById('ekycLink').textContent = 'No Document';
                document.getElementById('ekycLink').removeAttribute('href');
            }

            const ebadge = document.getElementById('ekycStatusBadge');
            ebadge.textContent = profile.ekycStatus;
            if (profile.ekycStatus === 'Verified') ebadge.className = 'badge badge-success';
            else if (profile.ekycStatus === 'Rejected') ebadge.className = 'badge badge-danger';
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

function setupEventHandlers(profile, type) {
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

    if (btnEditScore) {
        btnEditScore.onclick = () => {
            document.getElementById('editScoreValue').value = profile.credibilityScore || 0;
            editScoreModal.classList.add('active');
        };

        const closeScore = () => editScoreModal.classList.remove('active');
        closeEditScoreModal.onclick = closeScore;
        cancelEditScore.onclick = closeScore;

        saveEditScore.onclick = async () => {
            if (!editScoreForm.checkValidity()) {
                editScoreForm.reportValidity();
                return;
            }

            const score = parseInt(document.getElementById('editScoreValue').value, 10);
            saveEditScore.disabled = true;

            try {
                await accountService.updateCredibilityScore(profile.code, score);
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

init();
