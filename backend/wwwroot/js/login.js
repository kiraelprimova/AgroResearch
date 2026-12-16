const showPassword = document.getElementById('show-password');
const password = document.querySelector('[name="password"]');

showPassword.addEventListener('change', () => {
    password.type = showPassword.checked ? 'text' : 'password';
});
