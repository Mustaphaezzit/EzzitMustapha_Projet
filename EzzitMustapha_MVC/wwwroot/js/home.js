(function () {
    'use strict';

    var root = document.documentElement;
    var reduce = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    var hasIO = 'IntersectionObserver' in window;

    /* ---------- 2. Apparition douce au scroll ---------- */
    function initReveal() {
        var groups = [
            '.hero-stagger', '.hero-scene', '.video-header', '.video-frame',
            '#fonctionnement .lg\\:col-span-5', '#avantages .h-header',
            '.h-card', '#faq details', '.cta-box'
        ];
        var els = [];
        groups.forEach(function (sel) {
            document.querySelectorAll(sel).forEach(function (el, i) {
                el.classList.add('reveal');
                el.style.transitionDelay = Math.min(i * 80, 400) + 'ms';
                els.push(el);
            });
        });

        var io = new IntersectionObserver(function (entries) {
            entries.forEach(function (e) {
                if (!e.isIntersecting) return;
                var el = e.target;
                el.classList.add('is-visible');
                el.addEventListener('transitionend', function () { el.style.transitionDelay = ''; }, { once: true });
                io.unobserve(el);
            });
        }, { threshold: 0.12, rootMargin: '0px 0px -6% 0px' });

        els.forEach(function (el) { io.observe(el); });
    }

    /* ---------- 3. Timeline : l'étape traversée s'allume, la ligne se remplit ---------- */
    function initSteps() {
        var items = Array.prototype.slice.call(document.querySelectorAll('.step-item'));
        if (!items.length) return;
        items[0].classList.add('is-reached');

        function update() {
            items.forEach(function (it, i) {
                var next = items[i + 1];
                it.classList.toggle('is-filled', !!next && next.classList.contains('is-reached'));
            });
        }

        var io = new IntersectionObserver(function (entries) {
            entries.forEach(function (e) {
                var passed = e.boundingClientRect.top < window.innerHeight / 2;
                e.target.classList.toggle('is-reached', e.isIntersecting || passed);
            });
            items[0].classList.add('is-reached');
            update();
        }, { rootMargin: '-45% 0px -45% 0px' });

        items.forEach(function (it) { io.observe(it); });
        update();
    }

    /* ---------- 3 bis. Timeline pilotée par GSAP (cette section uniquement) ---------- */
    var pinST = null;

    function initStepsGsap() {
        var gsap = window.gsap, ScrollTrigger = window.ScrollTrigger;
        var section = document.getElementById('fonctionnement');
        var items = gsap.utils.toArray('.step-item');
        if (!section || items.length < 2) return false;

        gsap.registerPlugin(ScrollTrigger);
        section.classList.add('gsap');   // désactive les états CSS de la version sans GSAP
        var dim = 0.2;

        function prime() {
            items.forEach(function (it, i) {
                gsap.set(it, { opacity: i === 0 ? 1 : dim, x: i === 0 ? 0 : 16 });
                gsap.set(it.querySelector('.step-core'), { scale: i === 0 ? 1 : 0 });
                gsap.set(it.querySelector('.step-dot'), { borderColor: i === 0 ? '#0a0a0a' : '#d4d4d4' });
                var fill = it.querySelector('.step-fill');
                if (fill) gsap.set(fill, { scaleY: 0 });
            });
        }

        var mm = gsap.matchMedia();

        // Desktop : section épinglée, la timeline avance avec le scroll
        mm.add('(min-width: 1024px)', function () {
            section.classList.add('gsap-pin');
            prime();

            var tl = gsap.timeline({
                defaults: { ease: 'none' },
                scrollTrigger: {
                    trigger: section,
                    start: 'top 72px',
                    end: '+=' + items.length * 70 + '%',
                    pin: true,
                    scrub: 0.8,
                    anticipatePin: 1
                }
            });
            pinST = tl.scrollTrigger;

            for (var i = 1; i < items.length; i++) {
                var at = i - 1, prev = items[i - 1], cur = items[i];
                tl.to(prev.querySelector('.step-fill'), { scaleY: 1, duration: 0.6 }, at)
                  .to(prev, { opacity: 0.45, duration: 0.4 }, at + 0.4)
                  .to(cur, { opacity: 1, x: 0, duration: 0.4 }, at + 0.6)
                  .to(cur.querySelector('.step-core'), { scale: 1, duration: 0.3 }, at + 0.6)
                  .to(cur.querySelector('.step-dot'), { borderColor: '#0a0a0a', duration: 0.3 }, at + 0.6);
            }

            return function () { section.classList.remove('gsap-pin'); pinST = null; };
        });

        // Mobile / tablette : pas d'épinglage, chaque étape s'allume quand elle arrive
        mm.add('(max-width: 1023px)', function () {
            prime();
            function toggle(i, on) {
                var cur = items[i], prev = items[i - 1];
                gsap.to(prev.querySelector('.step-fill'), { scaleY: on ? 1 : 0, duration: 0.5, overwrite: 'auto' });
                gsap.to(cur, { opacity: on ? 1 : dim, x: on ? 0 : 16, duration: 0.4, overwrite: 'auto' });
                gsap.to(cur.querySelector('.step-core'), { scale: on ? 1 : 0, duration: 0.3, overwrite: 'auto' });
                gsap.to(cur.querySelector('.step-dot'), { borderColor: on ? '#0a0a0a' : '#d4d4d4', duration: 0.3, overwrite: 'auto' });
            }
            items.forEach(function (it, i) {
                if (i === 0) return;
                ScrollTrigger.create({
                    trigger: it, start: 'top 65%',
                    onEnter: function () { toggle(i, true); },
                    onLeaveBack: function () { toggle(i, false); }
                });
            });
        });

        window.addEventListener('load', function () { ScrollTrigger.refresh(); });
        return true;
    }

    /* ---------- Ancres : défilement fluide en JS (compatible avec l'épinglage) ---------- */
    function initAnchors() {
        document.addEventListener('click', function (e) {
            var a = e.target.closest ? e.target.closest('a[href*="#"]') : null;
            if (!a) return;
            var url = new URL(a.href, window.location.href);
            if (url.pathname !== window.location.pathname || !url.hash) return;
            var id = decodeURIComponent(url.hash.slice(1));
            var el = document.getElementById(id);
            if (!el) return;
            e.preventDefault();
            var top = (id === 'fonctionnement' && pinST)
                ? pinST.start
                : el.getBoundingClientRect().top + window.scrollY - 72;
            window.scrollTo({ top: top, behavior: reduce ? 'auto' : 'smooth' });
            history.replaceState(null, '', url.hash);
        });
    }

    /* ---------- 4. Macaron 3D du hero : inclinaison + reflet qui suivent la souris ---------- */
    function initTilt() {
        var scene = document.querySelector('.hero-scene');
        var stage = document.querySelector('.sticker-stage');
        if (!scene || !stage || !window.matchMedia('(hover: hover)').matches) return;

        var rest = { rx: 6, ry: -14, gx: 30, gy: 20 };   // position au repos (identique au CSS)
        var cur = Object.assign({}, rest), raf = 0;

        function apply() {
            stage.style.setProperty('--rx', cur.rx.toFixed(2) + 'deg');
            stage.style.setProperty('--ry', cur.ry.toFixed(2) + 'deg');
            stage.style.setProperty('--gx', cur.gx.toFixed(1) + '%');
            stage.style.setProperty('--gy', cur.gy.toFixed(1) + '%');
            raf = 0;
        }
        function schedule() { if (!raf) raf = requestAnimationFrame(apply); }

        scene.addEventListener('pointermove', function (e) {
            var r = scene.getBoundingClientRect();
            var px = (e.clientX - r.left) / r.width - 0.5;    // -0.5 .. 0.5
            var py = (e.clientY - r.top) / r.height - 0.5;
            cur.ry = px * 34;
            cur.rx = -py * 24;
            cur.gx = 50 + px * 80;
            cur.gy = 50 + py * 80;
            schedule();
        });
        scene.addEventListener('pointerleave', function () { cur = Object.assign({}, rest); schedule(); });
    }

    /* ---------- 5. Barre de progression + menu qui suit la section visible ---------- */
    function initProgress() {
        var bar = document.createElement('div');
        bar.className = 'scroll-progress';
        bar.setAttribute('aria-hidden', 'true');
        document.body.appendChild(bar);

        var raf = 0;
        function update() {
            var max = document.documentElement.scrollHeight - window.innerHeight;
            bar.style.transform = 'scaleX(' + (max > 0 ? Math.min(1, window.scrollY / max) : 0) + ')';
            raf = 0;
        }
        window.addEventListener('scroll', function () { if (!raf) raf = requestAnimationFrame(update); }, { passive: true });
        update();
    }

    function initScrollSpy() {
        var links = Array.prototype.slice.call(document.querySelectorAll('#mainHeader nav a[href*="#"]'));
        if (!links.length) return;
        var ids = [];
        links.forEach(function (a) {
            var u = new URL(a.href, window.location.href);
            if (u.pathname === window.location.pathname && u.hash && ids.indexOf(u.hash.slice(1)) === -1) ids.push(u.hash.slice(1));
        });

        var io = new IntersectionObserver(function (entries) {
            entries.forEach(function (e) {
                if (!e.isIntersecting) return;
                links.forEach(function (a) {
                    var on = new URL(a.href, window.location.href).hash === '#' + e.target.id;
                    if (on) a.setAttribute('aria-current', 'true'); else a.removeAttribute('aria-current');
                });
            });
        }, { rootMargin: '-40% 0px -55% 0px' });

        ids.forEach(function (id) {
            var el = document.getElementById(id);
            if (el) io.observe(el);
        });
    }

    /* ---------- Démarrage ---------- */
    initAnchors();
    if (hasIO && !reduce) {
        root.classList.add('anim');
        initReveal();
        if (!(window.gsap && window.ScrollTrigger && initStepsGsap())) initSteps();
        initTilt();
        initProgress();
    }
    if (hasIO) initScrollSpy();
})();