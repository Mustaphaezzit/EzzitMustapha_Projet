// Cloche et compteur de messages en temps réel, partagés par les espaces propriétaire et admin.
// Attend #notificationBell (data-count-url, data-hub-url) et #notificationBadge ; #messagesIcon / #messagesBadge facultatifs.
// SignalR pousse le nouveau compteur dès qu'une notification est créée.
// Secours : si SignalR est indisponible (CDN bloqué, connexion coupée), on interroge le compteur toutes les 60 s.
(function () {
    const bell = document.getElementById('notificationBell');
    const badge = document.getElementById('notificationBadge');
    const msgIcon = document.getElementById('messagesIcon');
    const msgBadge = document.getElementById('messagesBadge');
    if (!bell || !badge) return;

    const countUrl = bell.dataset.countUrl;
    const hubUrl = bell.dataset.hubUrl;
    let last = parseInt(badge.dataset.count || '0', 10);
    let pollTimer = null;
    let live = false;

    function render(count) {
        badge.textContent = count > 99 ? '99+' : String(count);
        badge.classList.toggle('hidden', count === 0);
        bell.setAttribute('aria-label', count > 0 ? 'Notifications : ' + count + ' non lue(s)' : 'Notifications');
    }

    // Icône Messages : compteur + événement pour la page de conversation ouverte
    let lastMessages = msgBadge ? parseInt(msgBadge.textContent || '0', 10) || 0 : 0;
    function renderMessages(count) {
        if (!msgBadge) return;
        msgBadge.textContent = count > 99 ? '99+' : String(count);
        msgBadge.classList.toggle('hidden', count === 0);
        msgIcon.setAttribute('aria-label', count > 0 ? 'Messages : ' + count + ' non lu(s)' : 'Messages');
        lastMessages = count;
    }

    // fromPush = message SignalR (une notification vient d'être créée ou mise à jour)
    function update(count, title, fromPush) {
        if (count > last && window.NbehniToast) {
            window.NbehniToast.info(title || ('Vous avez ' + (count - last) + ' nouvelle(s) notification(s).'), 'Nouvelle notification');
        }
        const changed = fromPush || count !== last;
        last = count;
        render(count);
        // La page Notifications (si elle est ouverte) recharge sa liste
        if (changed) document.dispatchEvent(new CustomEvent('nbehni:notifications', { detail: { count: count } }));
    }

    // ----- Secours : interrogation périodique -----
    function refresh() {
        const before = lastMessages;
        fetch(countUrl, { headers: { 'Accept': 'application/json' }, credentials: 'same-origin' })
            .then(function (r) { return r.ok && (r.headers.get('content-type') || '').indexOf('json') !== -1 ? r.json() : null; })
            .then(function (data) {
                if (!data) return;
                if (typeof data.count === 'number') update(data.count);
                if (typeof data.messages === 'number') {
                    renderMessages(data.messages);
                    if (data.messages > before) document.dispatchEvent(new CustomEvent('nbehni:messages'));
                }
            })
            .catch(function () { /* réseau indisponible : on réessaiera */ });
    }
    function startPolling() { if (!pollTimer && !live && !document.hidden) pollTimer = setInterval(refresh, 60000); }
    function stopPolling() { clearInterval(pollTimer); pollTimer = null; }

    document.addEventListener('visibilitychange', function () {
        if (document.hidden) { stopPolling(); }
        else { refresh(); startPolling(); }   // resynchronise au retour sur l'onglet
    });

    // ----- Temps réel -----
    if (!window.signalR) { startPolling(); return; }

    const connection = new signalR.HubConnectionBuilder()
        .withUrl(hubUrl)
        .withAutomaticReconnect()
        .configureLogging(signalR.LogLevel.None)
        .build();

    connection.on('notification', function (data) {
        if (data && typeof data.count === 'number') update(data.count, data.title, true);
    });
    connection.on('messages', function (data) {
        if (!data || typeof data.count !== 'number') return;
        renderMessages(data.count);
        // Un message vient d'arriver : la conversation ouverte va le chercher tout de suite
        if (data.fresh !== false) document.dispatchEvent(new CustomEvent('nbehni:messages'));
    });

    function goLive() { live = true; stopPolling(); }
    function goOffline() { live = false; startPolling(); }

    connection.onreconnecting(goOffline);
    connection.onreconnected(function () { goLive(); refresh(); });   // rattrape ce qui a été manqué
    connection.onclose(goOffline);

    connection.start().then(goLive).catch(goOffline);
})();
