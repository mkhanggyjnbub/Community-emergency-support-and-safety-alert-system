import { API_URL } from '../../../config/apiConfig.js';

// Load email from session storage
const email = sessionStorage.getItem('temp_register_email');
if (email) {
    const displayEmail = document.getElementById('displayEmail');
    if (displayEmail) displayEmail.innerText = email;
}

const inputs = document.querySelectorAll('.otp-box');

// Logic for jumping to next input
inputs.forEach((input, index) => {
    input.addEventListener('input', (e) => {
    if (e.target.value.length === 1 && index < inputs.length - 1) {
        inputs[index + 1].focus();
    }
    });
    
    input.addEventListener('keydown', (e) => {
    if (e.key === 'Backspace' && e.target.value === '' && index > 0) {
        inputs[index - 1].focus();
    }
    });
    
    input.addEventListener('paste', (e) => {
    e.preventDefault();
    const pastedData = e.clipboardData.getData('text').slice(0, 6);
    if (/^\d+$/.test(pastedData)) {
        pastedData.split('').forEach((char, i) => {
        if (inputs[i]) {
            inputs[i].value = char;
            if (i < inputs.length - 1) inputs[i + 1].focus();
        }
        });
    }
    });
});

const otpForm = document.getElementById('otpForm');
if (otpForm) {
    otpForm.addEventListener('submit', async (e) => {
    e.preventDefault();
    let otp = '';
    inputs.forEach(input => {
        otp += input.value;
    });
    
    if (otp.length !== 6) {
        alert("Please enter exactly 6 digits.");
        return;
    }

    try {
        const otpFlow = sessionStorage.getItem('otp_flow') || 'register';
        let endpoint = `${API_URL}/auth/verify-email`;
        let payload = { Email: email, Otp: otp };

        if (otpFlow === 'forgot_password_user') {
            endpoint = `${API_URL}/auth/verify-forgot-password-otp`;
            payload.LoginType = 'User';
        } else if (otpFlow === 'forgot_password_staff') {
            endpoint = `${API_URL}/auth/verify-forgot-password-otp`;
            payload.LoginType = 'Staff';
        }

        const response = await fetch(endpoint, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify(payload)
        });

        let data;
        const contentType = response.headers.get("content-type");
        if (contentType && contentType.indexOf("application/json") !== -1) {
            data = await response.json();
        } else {
            data = { message: "Server returned a non-JSON response (possibly a 500 error)." };
        }

        if (response.ok) {
            if (otpFlow === 'register') {
                alert("Registration Successful!");
                sessionStorage.removeItem('temp_register_email');
                window.location.href = './user_login.html';
            } else {
                alert("OTP Verified! Please enter your new password.");
                sessionStorage.setItem('reset_token', data.data.resetToken);
                window.location.href = otpFlow === 'forgot_password_staff' 
                    ? './staff_reset_password.html' 
                    : './user_reset_password.html';
            }
        } else {
            alert(data.message || "Invalid OTP or OTP expired.");
        }
    } catch (error) {
        console.error('Error:', error);
        alert("An error occurred connecting to the server. Check console for details.");
    }
    });
}

// Simulate countdown
let timeLeft = 48;
const timerElem = document.getElementById('resendTimer');
if (timerElem) {
    const timerId = setInterval(() => {
    if(timeLeft <= 0) {
        clearInterval(timerId);
        timerElem.innerHTML = '<a href="#" style="color:#2563eb;text-decoration:none;">Resend OTP Now</a>';
    } else {
        timerElem.innerText = `Resend OTP in 00:${timeLeft < 10 ? '0'+timeLeft : timeLeft}`;
    }
    timeLeft--;
    }, 1000);
}
