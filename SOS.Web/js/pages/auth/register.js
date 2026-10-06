import { API_URL } from '../../../config/apiConfig.js';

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
            const response = await fetch(`${API_URL}/auth/register`, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify({
                    FullName: fullName,
                    Phone: phone,
                    Email: email,
                    Password: pwd
                })
            });

            let data;
            const contentType = response.headers.get("content-type");
            if (contentType && contentType.indexOf("application/json") !== -1) {
                data = await response.json();
            } else {
                data = { message: "Server returned a non-JSON response (possibly a 500 error)." };
            }

            if (response.ok) {
                // Store email temporarily to show on next screen (OTP)
                sessionStorage.setItem('temp_register_email', email);
                window.location.href = './verify_otp.html';
            } else {
                alert(data.message || "Failed to initiate registration.");
            }
        } catch (error) {
            console.error('Error:', error);
            alert("An error occurred connecting to the server. Check console for details.");
        }
    });
}
