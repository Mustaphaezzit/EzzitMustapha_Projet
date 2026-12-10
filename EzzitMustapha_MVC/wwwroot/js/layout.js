(function () {
    'use strict';

    if (window.lucide) window.lucide.createIcons();

    // ---------- Menu mobile ----------
    var btn = document.getElementById('mobileMenuBtn');
    var menu = document.getElementById('mobileMenu');
    var iconOpen = document.getElementById('menuIconOpen');
    var iconClose = document.getElementById('menuIconClose');

    function setMenu(open) {
        if (!btn || !menu) return;
        menu.classList.toggle('hidden', !open);
        btn.setAttribute('aria-expanded', String(open));
        btn.setAttribute('aria-label', open ? 'Fermer le menu' : 'Ouvrir le menu');
        iconOpen.classList.toggle('hidden', open);
        iconClose.classList.toggle('hidden', !open);
    }

    if (btn && menu) {
        btn.addEventListener('click', function () {
            setMenu(menu.classList.contains('hidden'));
        });
        menu.querySelectorAll('a').forEach(function (a) {
            a.addEventListener('click', function () { setMenu(false); });
        });
        document.addEventListener('keydown', function (e) {
            if (e.key === 'Escape') setMenu(false);
        });
    }

    // ---------- Ombre du header au défilement ----------
    var header = document.getElementById('mainHeader');
    if (header) {
        var onScroll = function () {
            header.classList.toggle('shadow-sm', window.scrollY > 12);
        };
        onScroll();
        window.addEventListener('scroll', onScroll, { passive: true });
    }
})();