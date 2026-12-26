// Messagerie (page d'une conversation) : nouveaux messages toutes les 10 secondes, touche Entrée pour envoyer.
// Le contenu des messages est ajouté avec textContent uniquement (jamais innerHTML) : aucun code ne peut s'y glisser.
(function () {
    'use strict';

    var chat = document.getElementById('chat');
    if (!chat) return;

    var messageList = document.getElementById('messageList');
    var scroller = document.getElementById('chatScroll');
    var hint = document.getElementById('emptyHint');
    var pollUrl = chat.dataset.pollUrl;
    var lastId = parseInt(chat.dataset.lastId, 10) || 0;
    var open = chat.dataset.open === 'true';
    var timer = null;

    function scrollBottom() {
        scroller.scrollTop = scroller.scrollHeight;
    }
    scrollBottom();

    // ==================== SÉPARATEURS DE JOUR ====================

    function pad(n) {
        return (n < 10 ? '0' : '') + n;
    }

    // Date au format yyyy-MM-dd, comme le serveur (champ Day)
    function isoDay(d) {
        return d.getFullYear() + '-' + pad(d.getMonth() + 1) + '-' + pad(d.getDate());
    }

    function dayLabel(day) {
        var today = new Date();
        var yesterday = new Date();
        yesterday.setDate(today.getDate() - 1);
        if (day === isoDay(today)) return "Aujourd'hui";
        if (day === isoDay(yesterday)) return 'Hier';
        var p = day.split('-');
        return p[2] + '/' + p[1] + '/' + p[0];
    }

    function lastDay() {
        var seps = messageList.querySelectorAll('.day-sep');
        if (seps.length === 0) return '';
        return seps[seps.length - 1].dataset.day;
    }

    // ==================== AJOUT D'UN MESSAGE ====================

    function append(m) {
        if (messageList.querySelector('[data-id="' + m.id + '"]')) return;   // déjà affiché

        if (m.day && m.day !== lastDay()) {
            var sep = document.createElement('li');
            sep.className = 'day-sep flex justify-center py-2';
            sep.dataset.day = m.day;
            var tag = document.createElement('span');
            tag.className = 'text-[11px] font-medium text-neutral-600 bg-white/90 border border-neutral-200 rounded-lg px-2.5 py-1 shadow-sm';
            tag.textContent = dayLabel(m.day);
            sep.append(tag);
            messageList.append(sep);
        }

        var li = document.createElement('li');
        li.className = 'flex ' + (m.mine ? 'justify-end' : 'justify-start');
        li.dataset.id = m.id;
        var bubble = document.createElement('div');
        bubble.className = 'max-w-[80%] sm:max-w-[65%] px-3 pt-2 pb-1.5 rounded-2xl shadow-sm ' +
            (m.mine ? 'bg-[#0a0a0a] text-white rounded-br-md' : 'bg-white text-[#0a0a0a] rounded-bl-md');
        var text = document.createElement('p');
        text.className = 'text-sm whitespace-pre-line break-words';
        text.textContent = m.content;
        var time = document.createElement('p');
        time.className = 'text-[10px] mt-0.5 text-end ' + (m.mine ? 'text-white/60' : 'text-neutral-400');
        time.textContent = m.clock;
        bubble.append(text, time);
        li.append(bubble);
        messageList.append(li);
        hint.classList.add('hidden');
    }

    // ==================== NOUVEAUX MESSAGES (toutes les 10 s) ====================

    function poll() {
        fetch(pollUrl + '?after=' + lastId, { headers: { 'Accept': 'application/json' }, credentials: 'same-origin', cache: 'no-store' })
            .then(function (r) {
                var isJson = (r.headers.get('content-type') || '').indexOf('json') !== -1;
                return r.ok && isJson ? r.json() : null;
            })
            .then(function (data) {
                if (!data) return;
                if (data.messages.length) {
                    data.messages.forEach(function (m) {
                        append(m);
                        if (m.id > lastId) lastId = m.id;
                    });
                    scrollBottom();
                }
                // La conversation vient d'être fermée (par l'autre personne ou l'équipe) : on recharge la page
                if (open && !data.open) {
                    stop();
                    location.reload();
                }
            })
            .catch(function () { });
    }

    function start() {
        if (!timer) timer = setInterval(poll, 10000);
    }

    function stop() {
        clearInterval(timer);
        timer = null;
    }

    // Onglet caché : on arrête de demander ; onglet revenu : on demande tout de suite
    document.addEventListener('visibilitychange', function () {
        if (document.hidden) {
            stop();
        } else {
            poll();
            start();
        }
    });
    if (!document.hidden) start();

    // Un message arrive en temps réel (icône Messages, realtime.js) : on va le chercher tout de suite
    document.addEventListener('nbehni:messages', poll);

    // ==================== SAISIE ====================

    var form = document.getElementById('replyForm');
    var textarea = document.getElementById('replyMessage');
    if (form && textarea) {
        form.addEventListener('submit', function (e) {
            if (!textarea.value.trim()) {
                e.preventDefault();
                textarea.focus();
                return;
            }
            document.getElementById('replySend').disabled = true;   // pas de double envoi
        });
        // Entrée = envoyer ; Maj+Entrée = aller à la ligne
        textarea.addEventListener('keydown', function (e) {
            if (e.key === 'Enter' && !e.shiftKey) {
                e.preventDefault();
                form.requestSubmit();
            }
        });
    }
})();
