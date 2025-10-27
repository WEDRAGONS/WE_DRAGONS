document.addEventListener('DOMContentLoaded', () => {
    const queryForm = document.getElementById('query-form');
    const queryInput = document.getElementById('query-input');
    const chatContainer = document.getElementById('chat-container');
    const settingsBtn = document.getElementById('settings-btn');
    const closeSettingsBtn = document.getElementById('close-settings-btn');
    const settingsView = document.getElementById('settings-view');
    const settingsForm = document.getElementById('settings-form');
    const brainModeSelect = document.getElementById('brain_mode');
    const responseModeSelect = document.getElementById('response_mode');

    const apiFields = ['chatgpt_api_key', 'claude_api_key', 'google_api_key', 'deepseek_api_key', 'deepseek_brain_api_key', 'tavily_api_key'];
    const settingsFields = ['brain_mode', 'response_mode'];

    function loadSettings() {
        apiFields.forEach(id => {
            const savedKey = localStorage.getItem(id);
            if (savedKey) document.getElementById(id).value = savedKey;
        });
        settingsFields.forEach(id => {
            const savedValue = localStorage.getItem(id);
            if (savedValue) document.getElementById(id).value = savedValue;
        });
    }

    function getApiKeysFromStorage() {
        const keys = {};
        apiFields.forEach(id => { keys[id] = localStorage.getItem(id) || null; });
        return keys;
    }

    settingsBtn.addEventListener('click', () => settingsView.classList.remove('d-none'));
    closeSettingsBtn.addEventListener('click', () => settingsView.classList.add('d-none'));

    settingsForm.addEventListener('submit', (e) => {
        e.preventDefault();
        apiFields.forEach(id => {
            const value = document.getElementById(id).value;
            if (value) localStorage.setItem(id, value); else localStorage.removeItem(id);
        });
        settingsFields.forEach(id => {
            localStorage.setItem(id, document.getElementById(id).value);
        });
        alert('Impostazioni salvate!');
        settingsView.classList.add('d-none');
    });

    queryForm.addEventListener('submit', async (e) => {
        e.preventDefault();
        const query = queryInput.value.trim();
        if (!query) return;

        addMessage(query, 'user');
        queryInput.value = '';
        const loadingMessageId = addMessage('Sto pensando...', 'bot', true);

        try {
            const api_keys = getApiKeysFromStorage();
            const payload = {
                query: query,
                api_keys: api_keys,
                mode: localStorage.getItem('response_mode') || 'normal',
                brain_mode: localStorage.getItem('brain_mode') || 'api'
            };

            const response = await fetch('/api/query', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify(payload)
            });

            if (!response.ok) {
                const errorData = await response.json();
                throw new Error(errorData.detail || `Errore HTTP: ${response.status}`);
            }

            const data = await response.json();
            updateMessage(loadingMessageId, data.final_response, data.brain_activated);

        } catch (error) {
            updateMessage(loadingMessageId, `Si è verificato un errore: ${error.message}`);
        }
    });

    function addMessage(text, sender, isLoading = false) {
        const messageId = `msg-${Date.now()}`;
        const messageDiv = document.createElement('div');
        messageDiv.id = messageId;
        messageDiv.className = `message ${sender}-message ${isLoading ? 'loading' : ''}`;
        const p = document.createElement('p');
        p.textContent = text;
        messageDiv.appendChild(p);
        chatContainer.appendChild(messageDiv);
        chatContainer.scrollTop = chatContainer.scrollHeight;
        return messageId;
    }

    function updateMessage(messageId, newText, brainActivated = false) {
        const messageDiv = document.getElementById(messageId);
        if (messageDiv) {
            messageDiv.classList.remove('loading');
            const p = messageDiv.querySelector('p');
            p.textContent = newText;
            if (brainActivated) {
                const badge = document.createElement('span');
                badge.className = 'badge bg-warning ms-2';
                badge.textContent = 'Cervello Attivo';
                badge.title = 'Risposta pianificata e revisionata dal Cervello.';
                p.appendChild(badge);
            }
        }
    }

    loadSettings();
});
