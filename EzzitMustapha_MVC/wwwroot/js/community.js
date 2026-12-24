// Communauté (amélioration progressive : sans JavaScript, tout fonctionne avec des pages classiques).
//  1. Fenêtre « Choisir mon pseudo » : s'ouvre à la place d'une action qui demande un pseudo, puis reprend l'action.
//  2. « J'aime » sans recharger la page.
//  3. Fenêtre « Signaler ».
//  4. Lien « commentaires » : descend au formulaire et place le curseur dans la zone de texte.
//  5. « Répondre » (commentaire ou réponse) : curseur à la fin de la zone de texte.
//  6. Commentaires : « Voir plus » sans recharger, réponse repliée dépliée si l'adresse la vise.
(function () {
    'use strict';

    var modal = document.getElementById('pseudoModal');           // présent seulement si l'utilisateur n'a pas de pseudo
    var needsPseudo = !!(modal && typeof modal.showModal === 'function');
    var pending = null;                                            // action à reprendre : { href } | { form } | { reload }

    /* ---------- 1. Fenêtre du pseudo ---------- */
    if (needsPseudo) {
        var form = document.getElementById('pseudoModalForm');
        var input = document.getElementById('pseudoModalInput');
        var error = document.getElementById('pseudoModalError');
        var submit = document.getElementById('pseudoModalSubmit');
        var cancel = document.getElementById('pseudoModalCancel');
        var pattern = /^[A-Za-z0-9_.\-]{3,20}$/;

        var open = function (action) {
            pending = action;
            error.textContent = '';
            input.removeAttribute('aria-invalid');
            modal.showModal();
            input.focus();
        };
        var showError = function (message) {
            error.textContent = message;
            input.setAttribute('aria-invalid', 'true');
            input.focus();
        };

        cancel.addEventListener('click', function () { modal.close(); });
        modal.addEventListener('click', function (e) { if (e.target === modal) modal.close(); });   // clic sur le fond
        modal.addEventListener('close', function () { pending = null; });

        // Liens qui demandent un pseudo (« Nouvelle publication », « Choisir mon pseudo »)
        document.addEventListener('click', function (e) {
            var link = e.target.closest ? e.target.closest('a[data-needs-pseudo]') : null;
            if (!link) return;
            e.preventDefault();
            // data-needs-pseudo="reload" : recharger ; "/adresse" : y aller ; vide : suivre le lien
            var target = link.dataset.needsPseudo;
            open(target === 'reload' ? { reload: true } : { href: target ? new URL(target, location.href).href : link.href });
        });

        form.addEventListener('submit', function (e) {
            e.preventDefault();
            var value = input.value.trim();
            if (value.length < 3 || value.length > 20) return showError('Le pseudo doit faire entre 3 et 20 caractères.');
            if (!pattern.test(value)) return showError('Lettres sans accent, chiffres, « _ », « . » et « - » seulement.');

            submit.disabled = true;
            fetch(form.action, {
                method: 'POST',
                body: new FormData(form),
                headers: { 'X-Requested-With': 'fetch' },
                credentials: 'same-origin'
            })
                .then(function (res) {
                    if (res.redirected) { window.location.href = res.url; return null; }   // session expirée
                    if (!res.ok) throw new Error('HTTP ' + res.status);
                    return res.json();
                })
                .then(function (data) {
                    if (!data) return;
                    if (!data.ok) return showError(data.error);

                    // Pseudo enregistré : on reprend l'action demandée
                    var action = pending;
                    needsPseudo = false;
                    pending = null;
                    modal.close();
                    if (action && action.href) goTo(action.href);
                    else if (action && action.form) action.form.submit();          // envoi classique : la page se recharge
                    else window.location.reload();
                })
                .catch(function () { showError('Enregistrement impossible pour le moment. Réessayez.'); })
                .finally(function () { submit.disabled = false; });
        });

        // Formulaires qui demandent un pseudo (J'aime)
        document.addEventListener('submit', function (e) {
            if (!needsPseudo) return;
            var f = e.target;
            if (!f.matches || !f.matches('form[data-like-form]')) return;
            e.preventDefault();
            e.stopImmediatePropagation();
            open({ form: f });
        }, true);   // phase de capture : passe avant le « J'aime » en fetch ci-dessous
    }

    // Aller à une adresse. Si c'est la page actuelle avec une ancre (#commentaires), il faut recharger
    // pour afficher le formulaire de commentaire, car changer seulement l'ancre ne recharge pas la page.
    function goTo(href) {
        var url = new URL(href, location.href);
        if (url.pathname === location.pathname && url.search === location.search) {
            location.hash = url.hash;
            location.reload();
        } else {
            location.href = url.href;
        }
    }

    /* ---------- 4. Lien « commentaires » → curseur dans la zone de texte ---------- */
    function focusNewComment() {
        if (location.hash !== '#commentaires') return;
        var box = document.getElementById('newComment');
        if (box) box.focus({ preventScroll: true });
    }
    focusNewComment();                                   // arrivée depuis la liste (…/1#commentaires)
    window.addEventListener('hashchange', focusNewComment);
    document.addEventListener('click', function (e) {    // clic répété sur le lien alors que l'ancre est déjà là
        var link = e.target.closest ? e.target.closest('a[data-comment-link]') : null;
        if (link && !link.hasAttribute('data-needs-pseudo') && location.hash === '#commentaires') {
            setTimeout(focusNewComment, 0);
        }
    });

    /* ---------- 5. « Répondre » : curseur dans la zone de texte, à la fin (après « @pseudo ») ---------- */
    // « toggle » ne remonte pas : écoute en phase de capture, valable aussi pour les commentaires ajoutés par « Voir plus »
    document.addEventListener('toggle', function (e) {
        var box = e.target;
        if (!box.matches || !box.matches('details[data-reply]') || !box.open) return;
        var area = box.querySelector('textarea');
        if (!area) return;
        area.focus();
        var end = area.value.length;
        area.setSelectionRange(end, end);
    }, true);

    /* ---------- 6. Commentaires : « Voir plus » sur place + ancre vers une réponse repliée ---------- */
    // Arrivée sur …#commentaire-42 alors que la réponse 42 est dans « Voir les réponses précédentes » : on déplie.
    function revealHashTarget() {
        if (location.hash.indexOf('#commentaire-') !== 0) return;
        var target = document.getElementById(location.hash.slice(1));
        if (!target) return;
        var folded = target.closest('details[data-earlier-replies]');
        if (folded && !folded.open) {
            folded.open = true;
            target.scrollIntoView({ block: 'center' });
        }
    }
    revealHashTarget();
    window.addEventListener('hashchange', revealHashTarget);

    var list = document.getElementById('commentsList');
    if (list && window.fetch && window.DOMParser) {
        list.addEventListener('click', function (e) {
            var more = e.target.closest ? e.target.closest('a[data-more-comments]') : null;
            if (!more) return;
            e.preventDefault();
            if (more.getAttribute('aria-busy') === 'true') return;
            more.setAttribute('aria-busy', 'true');
            more.classList.add('opacity-60', 'pointer-events-none');

            var url = more.href.split('#')[0];
            fetch(url, { credentials: 'same-origin', headers: { 'Accept': 'text/html' } })
                .then(function (r) { return r.ok && !r.redirected ? r.text() : null; })
                .then(function (html) {
                    if (!html) { location.href = more.href; return; }
                    var fresh = new DOMParser().parseFromString(html, 'text/html').getElementById('commentsList');
                    if (!fresh) { location.href = more.href; return; }
                    // La liste reçue contient les commentaires déjà affichés + les suivants : le haut ne bouge pas.
                    // HTML produit par le serveur (contenu encodé par Razor).
                    list.innerHTML = fresh.innerHTML;
                    if (window.lucide) lucide.createIcons();
                    history.replaceState(null, '', url);   // un rafraîchissement garde les commentaires chargés
                })
                .catch(function () { location.href = more.href; });   // secours : navigation classique
        });
    }

    /* ---------- 3. Fenêtre « Signaler » (publication ou commentaire) ---------- */
    var reportModal = document.getElementById('reportModal');
    if (reportModal && typeof reportModal.showModal === 'function') {
        var reportForm = document.getElementById('reportModalForm');
        var reportWhat = document.getElementById('reportModalWhat');

        document.addEventListener('click', function (e) {
            var btn = e.target.closest ? e.target.closest('[data-report-url]') : null;
            if (!btn) return;
            reportForm.reset();
            reportForm.action = btn.dataset.reportUrl;
            reportWhat.textContent = btn.dataset.reportWhat || 'ce contenu';   // textContent : aucun HTML interprété
            reportModal.showModal();
        });
        document.getElementById('reportModalCancel').addEventListener('click', function () { reportModal.close(); });
        reportModal.addEventListener('click', function (e) { if (e.target === reportModal) reportModal.close(); });
        reportForm.addEventListener('submit', function () {
            var submitBtn = reportForm.querySelector('button[type="submit"]');
            if (submitBtn) submitBtn.disabled = true;   // évite un double envoi
        });
    }

    /* ---------- 2. J'aime sans rechargement ---------- */
    document.addEventListener('submit', function (e) {
        var form = e.target;
        if (!form.matches || !form.matches('form[data-like-form]')) return;
        e.preventDefault();

        var button = form.querySelector('button');
        if (button.disabled) return;
        button.disabled = true;

        fetch(form.action, {
            method: 'POST',
            body: new FormData(form),
            headers: { 'X-Requested-With': 'fetch' },
            credentials: 'same-origin'
        })
            .then(function (res) {
                if (res.redirected) { window.location.href = res.url; return null; }
                if (!res.ok) throw new Error('HTTP ' + res.status);
                return res.json();
            })
            .then(function (data) {
                if (!data) return;
                button.setAttribute('aria-pressed', data.liked ? 'true' : 'false');
                button.classList.toggle('is-liked', data.liked);
                var count = form.querySelector('[data-like-count]');
                if (count) count.textContent = data.count;
                var label = form.querySelector('[data-like-label]');
                if (label) label.textContent = data.liked ? "Je n'aime plus" : "J'aime";
            })
            .catch(function () {
                if (window.NbehniToast) window.NbehniToast.error('Action impossible pour le moment. Réessayez.', 'Erreur');
            })
            .finally(function () { button.disabled = false; });
    });
})();
