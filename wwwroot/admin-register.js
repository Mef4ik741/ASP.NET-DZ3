document.getElementById('adminRegisterForm').addEventListener('submit', async function(e) {
    e.preventDefault();
    const name = document.getElementById('name').value.trim();
    const surname = document.getElementById('surname').value.trim();
    const username = document.getElementById('username').value.trim();
    const email = document.getElementById('email').value.trim();
    const password = document.getElementById('password').value;
    const resultDiv = document.getElementById('result');
    resultDiv.style.color = '#d7263d';
    resultDiv.textContent = '';

    if (!name || !surname || !username || !email || !password) {
        resultDiv.textContent = 'Пожалуйста, заполните все поля.';
        return;
    }

    // TODO: заменить URL на реальный endpoint регистрации админа
    const url = '/api/admin/register';
    try {
        const response = await fetch(url, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ name, surname, username, email, password })
        });
        const data = await response.json();
        if (response.ok) {
            resultDiv.style.color = '#2e7d32';
            resultDiv.textContent = 'Админ успешно зарегистрирован!';
        } else {
            resultDiv.textContent = data.message || 'Ошибка регистрации.';
        }
    } catch (err) {
        resultDiv.textContent = 'Ошибка соединения с сервером.';
    }
});
