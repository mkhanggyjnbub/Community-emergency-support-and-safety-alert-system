import { authService } from "../../services/authService.js";

const passwordInput = document.getElementById('password');
    
// Validate password real-time
if (passwordInput) {
    passwordInput.addEventListener('input', () => {
    const val = passwordInput.value;
    
    const ruleLength = document.getElementById('rule-length');
    const ruleCase = document.getElementById('rule-case');
    const ruleNumber = document.getElementById('rule-number');
    const ruleSpecial = document.getElementById('rule-special');
    
    if(val.length >= 8) ruleLength.classList.remove('invalid');
    else ruleLength.classList.add('invalid');
    
    if(/[a-z]/.test(val) && /[A-Z]/.test(val)) ruleCase.classList.remove('invalid');
    else ruleCase.classList.add('invalid');
    
    if(/\d/.test(val)) ruleNumber.classList.remove('invalid');
    else ruleNumber.classList.add('invalid');
    
    if(/[!@#\$%\^\&*\)\(+=._-]/.test(val)) ruleSpecial.classList.remove('invalid');
    else ruleSpecial.classList.add('invalid');
    });
}

const registerForm = document.getElementById('registerForm');
if (registerForm) {
    registerForm.addEventListener('submit', async (e) => {
        e.preventDefault();
        
        const fullName = document.querySelector('input[name="fullName"]').value;
        const phone = document.querySelector('input[name="phone"]').value;
        const email = document.querySelector('input[name="email"]').value;
        const pwd = document.getElementById('password').value;
        const confirmPwd = document.getElementById('confirmPassword').value;
        
        if(pwd !== confirmPwd) {
            alert("Passwords do not match!");
            return;
        }
        
        try {
            await authService.register({
                fullName,
                phone,
                email,
                password: pwd
            });
            sessionStorage.setItem('temp_register_email', email);
            window.location.href = './verify_otp.html';
        } catch (error) {
            alert(error.message || "Failed to initiate registration.");
        }
    });
}
