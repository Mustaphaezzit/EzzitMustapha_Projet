// Liste déroulante personnalisée (Nbehni), en JavaScript natif.
// Transforme chaque <select> simple de la page (sauf data-native ou multiple) en bouton + liste stylés.
// Le <select> d'origine reste dans le formulaire (caché visuellement) : c'est lui qui est envoyé,
// donc la validation serveur et le model binding ne changent pas. Sans JavaScript, le <select> classique s'affiche.
// Accessibilité : motif « combobox + listbox » (flèches, Entrée, Échap, Début/Fin, saisie de la première lettre).
(function () {
    'use strict';

    var SEARCH_FROM = 9;   // champ de recherche dans la liste à partir de 9 choix (ex. villes)
    var uid = 0;
    var chevronSvg = '<svg class="nb-select-chevron" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>';
    var checkSvg = '<svg class="nb-select-check" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M20 6 9 17l-5-5"/></svg>';

    function enhance(select) {
        if (select.dataset.nbEnhanced || select.multiple || select.hasAttribute('data-native')) return;
        select.dataset.nbEnhanced = '1';
        uid += 1;

        var id = select.id || ('nbsel-' + uid);
        var listId = id + '-list';

        var wrap = document.createElement('div');
        wrap.className = 'nb-select';
        select.parentNode.insertBefore(wrap, select);
        wrap.appendChild(select);
        select.classList.add('nb-select-native');
        select.tabIndex = -1;
        select.setAttribute('aria-hidden', 'true');

        // Bouton visible (reçoit le focus et l'étiquette du <label for=…>)
        var button = document.createElement('button');
        button.type = 'button';
        button.className = 'nb-select-button';
        button.id = id + '-button';
        button.setAttribute('role', 'combobox');
        button.setAttribute('aria-haspopup', 'listbox');
        button.setAttribute('aria-expanded', 'false');
        button.setAttribute('aria-controls', listId);
        button.disabled = select.disabled;
        var valueSpan = document.createElement('span');
        valueSpan.className = 'nb-select-value';
        button.appendChild(valueSpan);
        button.insertAdjacentHTML('beforeend', chevronSvg);
        wrap.appendChild(button);

        var label = select.id ? document.querySelector('label[for="' + CSS.escape(select.id) + '"]') : null;
        if (label) {
            if (!label.id) label.id = id + '-label';
            label.htmlFor = button.id;
            button.setAttribute('aria-labelledby', label.id + ' ' + button.id);
        } else if (select.getAttribute('aria-label')) {
            button.setAttribute('aria-label', select.getAttribute('aria-label'));
        }

        // Menu
        var menu = document.createElement('div');
        menu.className = 'nb-select-menu';
        menu.hidden = true;
        var search = null;
        if (select.options.length >= SEARCH_FROM) {
            search = document.createElement('input');
            search.type = 'text';
            search.className = 'nb-select-search';
            search.placeholder = 'Rechercher…';
            search.setAttribute('aria-label', 'Filtrer la liste');
            search.autocomplete = 'off';
            menu.appendChild(search);
        }
        var list = document.createElement('ul');
        list.className = 'nb-select-list';
        list.id = listId;
        list.setAttribute('role', 'listbox');
        if (label) list.setAttribute('aria-labelledby', label.id);
        menu.appendChild(list);
        var empty = document.createElement('p');
        empty.className = 'nb-select-empty';
        empty.textContent = 'Aucun résultat';
        empty.hidden = true;
        menu.appendChild(empty);
        wrap.appendChild(menu);

        var items = [];
        var active = -1;

        function build() {
            list.innerHTML = '';
            items = Array.prototype.map.call(select.options, function (opt, i) {
                var li = document.createElement('li');
                li.className = 'nb-select-option';
                li.id = id + '-opt-' + i;
                li.setAttribute('role', 'option');
                if (opt.disabled) li.setAttribute('aria-disabled', 'true');
                var text = document.createElement('span');
                text.textContent = opt.textContent;   // textContent : aucun HTML interprété
                li.appendChild(text);
                li.insertAdjacentHTML('beforeend', checkSvg);
                li.addEventListener('mousedown', function (e) { e.preventDefault(); });   // garde le focus
                li.addEventListener('click', function () { if (!opt.disabled) { choose(i); close(true); } });
                li.addEventListener('mousemove', function () { setActive(i, false); });
                list.appendChild(li);
                return { li: li, opt: opt, text: opt.textContent.toLowerCase() };
            });
            sync();
        }

        // Le bouton affiche le choix courant ; une option vide = texte d'invite (« Toutes », « Choisir… »)
        function sync() {
            var opt = select.options[select.selectedIndex];
            valueSpan.textContent = opt ? opt.textContent : '';
            valueSpan.classList.toggle('is-placeholder', !opt || opt.value === '');
            items.forEach(function (it, i) { it.li.setAttribute('aria-selected', i === select.selectedIndex ? 'true' : 'false'); });
            wrap.classList.toggle('is-invalid', select.classList.contains('input-validation-error') || select.getAttribute('aria-invalid') === 'true');
        }

        function visibleIndexes() {
            return items.map(function (it, i) { return it.li.hidden || it.opt.disabled ? -1 : i; }).filter(function (i) { return i >= 0; });
        }

        function setActive(i, scroll) {
            if (active >= 0 && items[active]) items[active].li.classList.remove('is-active');
            active = i;
            if (i >= 0 && items[i]) {
                items[i].li.classList.add('is-active');
                button.setAttribute('aria-activedescendant', items[i].li.id);
                if (scroll !== false) items[i].li.scrollIntoView({ block: 'nearest' });
            } else {
                button.removeAttribute('aria-activedescendant');
            }
        }

        function choose(i) {
            if (select.selectedIndex === i) return;
            select.selectedIndex = i;
            select.dispatchEvent(new Event('change', { bubbles: true }));   // les scripts de la page sont prévenus
            sync();
        }

        function open() {
            if (button.disabled || !menu.hidden) return;
            closeOthers(wrap);
            menu.hidden = false;
            wrap.classList.add('is-open');
            button.setAttribute('aria-expanded', 'true');
            // Ouvrir vers le haut s'il n'y a pas la place en dessous
            var rect = button.getBoundingClientRect();
            wrap.classList.toggle('opens-up', window.innerHeight - rect.bottom < 280 && rect.top > 280);
            if (search) { search.value = ''; filter(''); search.focus(); }
            setActive(select.selectedIndex >= 0 ? select.selectedIndex : (visibleIndexes()[0] ?? -1));
        }

        function close(focusButton) {
            if (menu.hidden) return;
            menu.hidden = true;
            wrap.classList.remove('is-open');
            button.setAttribute('aria-expanded', 'false');
            setActive(-1);
            if (focusButton) button.focus();
        }
        wrap._nbClose = close;

        function move(step) {
            var vis = visibleIndexes();
            if (!vis.length) return;
            var pos = vis.indexOf(active);
            pos = pos < 0 ? 0 : Math.min(vis.length - 1, Math.max(0, pos + step));
            setActive(vis[pos]);
        }

        function filter(term) {
            term = term.trim().toLowerCase();
            var shown = 0;
            items.forEach(function (it) {
                var match = !term || it.text.indexOf(term) !== -1;
                it.li.hidden = !match;
                if (match) shown++;
            });
            empty.hidden = shown > 0;
            var vis = visibleIndexes();
            setActive(vis.indexOf(active) >= 0 ? active : (vis[0] ?? -1));
        }

        // Saisie de lettres sur le bouton fermé ou ouvert : va à la première option qui commence par ces lettres
        var typed = '', typedTimer = null;
        function typeahead(ch) {
            typed += ch.toLowerCase();
            clearTimeout(typedTimer);
            typedTimer = setTimeout(function () { typed = ''; }, 600);
            var found = items.findIndex(function (it) { return !it.opt.disabled && it.text.indexOf(typed) === 0; });
            if (found < 0) return;
            if (menu.hidden) choose(found); else setActive(found);
        }

        function onKey(e) {
            switch (e.key) {
                case 'ArrowDown': e.preventDefault(); if (menu.hidden) open(); else move(1); break;
                case 'ArrowUp': e.preventDefault(); if (menu.hidden) open(); else move(-1); break;
                case 'Home': if (!menu.hidden) { e.preventDefault(); setActive(visibleIndexes()[0] ?? -1); } break;
                case 'End': if (!menu.hidden) { e.preventDefault(); var v = visibleIndexes(); setActive(v[v.length - 1] ?? -1); } break;
                case 'Enter':
                    e.preventDefault();
                    if (menu.hidden) open(); else { if (active >= 0) choose(active); close(true); }
                    break;
                case ' ':
                    if (e.target === search) return;   // espace dans la recherche
                    e.preventDefault();
                    if (menu.hidden) open(); else { if (active >= 0) choose(active); close(true); }
                    break;
                case 'Escape': if (!menu.hidden) { e.preventDefault(); close(true); } break;
                case 'Tab': close(false); break;
                default:
                    if (e.target !== search && e.key.length === 1 && !e.ctrlKey && !e.metaKey && !e.altKey) typeahead(e.key);
            }
        }

        button.addEventListener('click', function () { if (menu.hidden) open(); else close(true); });
        button.addEventListener('keydown', onKey);
        if (search) {
            search.addEventListener('keydown', onKey);
            search.addEventListener('input', function () { filter(search.value); });
        }
        select.addEventListener('change', sync);                     // changement fait par un autre script
        if (select.form) select.form.addEventListener('reset', function () { setTimeout(sync, 0); });

        build();
    }

    function closeOthers(except) {
        document.querySelectorAll('.nb-select.is-open').forEach(function (w) { if (w !== except && w._nbClose) w._nbClose(false); });
    }

    // Clic en dehors : on ferme
    document.addEventListener('mousedown', function (e) {
        if (!e.target.closest || !e.target.closest('.nb-select')) closeOthers(null);
    });

    function init(root) {
        (root || document).querySelectorAll('select').forEach(enhance);
    }

    window.NbehniSelect = { init: init };   // pour un contenu ajouté plus tard
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', function () { init(); });
    else init();
})();
