(function () {
    'use strict';
    var dialog = document.getElementById('presentation-dialog');
    if (!dialog || typeof dialog.showModal !== 'function') return;
    var body = dialog.querySelector('[data-presentation-body]');
    var back = dialog.querySelector('[data-presentation-back]');
    var close = dialog.querySelector('[data-presentation-close]');
    var info = dialog.querySelector('[data-presentation-info]');
    var phone = window.matchMedia('(max-width: 767.98px), (pointer: coarse) and (max-height: 575.98px)');
    var history = [], current, opener, movePhoto;

    function updateCaption(expanded) {
        var caption = body.querySelector('[data-presentation-caption]');
        var mobilePhoto = phone.matches && dialog.classList.contains('is-photo-lightbox');
        info.hidden = !mobilePhoto || !caption || !caption.textContent.trim();
        info.setAttribute('aria-expanded', !info.hidden && expanded ? 'true' : 'false');
        if (caption) {
            caption.classList.toggle('presentation-mobile-caption', mobilePhoto);
            caption.hidden = !caption.textContent || (mobilePhoto && (info.hidden || !expanded));
        }
    }

    info.addEventListener('click', function () {
        updateCaption(info.getAttribute('aria-expanded') !== 'true');
    });
    phone.addEventListener('change', function () { updateCaption(false); });

    function gallery(index) {
        movePhoto = null;
        info.hidden = true;
        var source = body.querySelector('[data-presentation-sources]');
        if (!source) return;
        var links = Array.from(source.querySelectorAll('a[href]'));
        if (!links.length) return;
        var ui = document.getElementById('presentation-gallery-ui').content.cloneNode(true);
        var figure = ui.querySelector('figure');
        var image = figure.querySelector('img');
        var caption = figure.querySelector('[data-presentation-caption]');
        var position = figure.querySelector('[data-presentation-position]');
        var prev = figure.querySelector('[data-presentation-prev]');
        var next = figure.querySelector('[data-presentation-next]');
        source.after(ui);
        index = Math.max(0, Math.min(index || 0, links.length - 1));

        var thumbs = [];

        if (current.thumbnails && links.length > 1) {
            var strip = document.createElement('div');
            strip.className = 'layout-lightbox-thumbs';

            links.forEach(function (a, i) {
                var button = document.createElement('button');
                var thumb = document.createElement('img');

                button.type = 'button';
                button.setAttribute('aria-label',
                    (i + 1) + ' / ' + links.length + ' ' + (a.dataset.alt || ''));

                thumb.src = a.href;
                thumb.alt = '';
                if (a.dataset.imageTitle) thumb.title = a.dataset.imageTitle;
                thumb.loading = 'lazy';

                button.appendChild(thumb);

                button.addEventListener('click', function () {
                    index = i;
                    show();
                });

                strip.appendChild(button);
                thumbs.push(button);
            });

            figure.appendChild(strip);
        }

        function show() {
            var a = links[index];
            image.alt = a.dataset.alt || '';
            if (a.dataset.imageTitle) image.title = a.dataset.imageTitle;
            else image.removeAttribute('title');
            image.src = a.href;
            caption.textContent = a.dataset.caption || '';
            updateCaption(false);
            position.textContent = (index + 1) + ' / ' + links.length;
            prev.disabled = index === 0;
            next.disabled = index === links.length - 1;
            current.index = index;

            thumbs.forEach(function (button, i) {
                button.setAttribute('aria-pressed',
                    i === index ? 'true' : 'false');
            });
        }

        movePhoto = function (delta) {
            var nextIndex = index + delta;
            if (nextIndex >= 0 && nextIndex < links.length) {
                index = nextIndex;
                show();
            }
        };
        prev.addEventListener('click', function () { movePhoto(-1); });
        next.addEventListener('click', function () { movePhoto(1); });
        figure.querySelector('.presentation-gallery-controls').hidden = links.length < 2;
        var startX, startY;
        figure.addEventListener('touchstart', function (e) {
            startX = e.changedTouches[0].clientX;
            startY = e.changedTouches[0].clientY;
        }, {passive:true});
        figure.addEventListener('touchend', function (e) {
            var dx = e.changedTouches[0].clientX - startX;
            var dy = e.changedTouches[0].clientY - startY;
            if (Math.abs(dx) > 45 && Math.abs(dx) > Math.abs(dy)) movePhoto(dx < 0 ? 1 : -1);
        }, {passive:true});
        show();
    }

    function render(state) {
        var template = document.getElementById('presentation-' + state.key);
        var theme = document.getElementById('presentation-content-' + state.key);
        if (!theme && (!template || !template.content)) return false;
        current = state;
        dialog.classList.toggle('is-photo-lightbox', state.key === 'lightbox');

        if (theme) {
            var heading = document.createElement('h2');
            heading.id = 'presentation-dialog-title';
            heading.tabIndex = -1;
            heading.textContent = theme.dataset.title;

            var content = theme.cloneNode(true);
            content.removeAttribute('id');

            body.replaceChildren(heading, content);
        } else {
            body.replaceChildren(template.content.cloneNode(true));
        }
        if (state.photos) {
            var sources = body.querySelector('[data-presentation-sources]');
            state.photos.forEach(function (photo) {
                var a = document.createElement('a');
                a.href = photo.href;
                a.dataset.alt = photo.alt;
                a.dataset.caption = photo.caption || '';
                a.dataset.imageTitle = photo.imageTitle || '';
                sources.appendChild(a);
            });
        }
        back.hidden = history.length === 0;
        gallery(state.index);
        dialog.scrollTop = 0;
        return true;
    }

    function open(state, trigger) {
        if (!document.getElementById('presentation-' + state.key) &&
            !document.getElementById('presentation-content-' + state.key)) return false;
        if (dialog.open) history.push(current);
        else { opener = trigger; history = []; }
        if (!render(state)) return false;
        if (!dialog.open) {
            dialog.showModal();
            document.documentElement.classList.add('presentation-modal-open');
        }
        body.querySelector('h2').focus();
        return true;
    }

    document.addEventListener('click', function (e) {
        if (e.defaultPrevented || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey || e.button !== 0) return;
        var trigger = e.target.closest('[data-presentation-open],[data-presentation-lightbox]');
        if (!trigger) return;
        var state = { key: trigger.dataset.presentationOpen, index: 0 };
        if (trigger.dataset.presentationLightbox) {
            if (trigger.matches('a:not([href]):not([data-gallery-all])')) return;
            var group = trigger.closest('[data-house-gallery]');

            var links = Array.from(
                (group || document).querySelectorAll('[data-presentation-lightbox]')
            ).filter(function (a) {
                return a.dataset.presentationLightbox === trigger.dataset.presentationLightbox
                    && !a.hasAttribute('data-gallery-all') && a.hasAttribute('href');
            });

            state.key = 'lightbox';
            state.index = Math.max(0, links.indexOf(trigger));
            state.thumbnails = !!group;

            state.photos = links.map(function (a) {
                var image = a.querySelector('img');
                var title = image ? image.title : (a.dataset.imageTitle || '');
                return {
                    href: a.href,
                    alt: image ? image.alt : (a.dataset.alt || ''),
                    caption: a.dataset.caption || '',
                    imageTitle: title
                };
            });
        }
        if (open(state, trigger)) e.preventDefault();
    });
    close.addEventListener('click', function () { dialog.close(); });
    back.addEventListener('click', function () {
        if (history.length) { render(history.pop()); body.querySelector('h2').focus(); }
    });
    dialog.addEventListener('keydown', function (e) {
        if (!movePhoto) return;
        if (e.key === 'ArrowLeft' || e.key === 'ArrowRight') {
            e.preventDefault();
            movePhoto(e.key === 'ArrowLeft' ? -1 : 1);
        }
    });
    dialog.addEventListener('close', function () {
        document.documentElement.classList.remove('presentation-modal-open');
        body.replaceChildren();
        dialog.classList.remove('is-photo-lightbox');
        history = [];
        movePhoto = null;
        if (opener && opener.isConnected) opener.focus();
    });
})();
