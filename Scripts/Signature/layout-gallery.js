(function () {
    "use strict";

    var mobile = window.matchMedia("(max-width: 760px)");
    var reduced = window.matchMedia("(prefers-reduced-motion: reduce)");

    // The muted Atelier introduction becomes colorful once, as it enters view.
    var colorMedia = document.querySelectorAll(
        '[data-presentation-theme="aegean"] .editorial-introduction-media'
    );

    if (!reduced.matches && "IntersectionObserver" in window && colorMedia.length) {
        var colorObserver = new IntersectionObserver(function (entries) {
            entries.forEach(function (entry) {
                if (!entry.isIntersecting) return;
                entry.target.classList.add("is-color-revealed");
                colorObserver.unobserve(entry.target);
            });
        }, { threshold: 0.15 });

        colorMedia.forEach(function (media) {
            media.classList.add("is-color-reveal-ready");
            colorObserver.observe(media);
        });
    }

    document.querySelectorAll("[data-inline-gallery]").forEach(function (section) {

        var grid = section.querySelector("[data-inline-grid]");
        var host = section.querySelector("[data-inline-host]");

        if (!grid || !host) return;

        var activeCard = null;
        var wantedCard = null;
        var busy = false;
        var restoreFocus = false;
        var scrollPending = false;

        function placeHost() {
            if (mobile.matches && activeCard)
                grid.insertBefore(host, activeCard.nextSibling);
            else
                grid.parentNode.insertBefore(host, grid.nextSibling);
        }

        function outsideSection() {
            var r = section.getBoundingClientRect();
            return r.bottom <= 0 ||
                   r.top >= window.innerHeight;
        }

        function animateHost(open, done) {

            if (reduced.matches || !host.animate) {
                done();
                return;
            }

            var h = host.getBoundingClientRect().height + "px";
            var style = window.getComputedStyle(host);

            var expanded = {
                height: h,
                opacity: 1,
                marginTop: style.marginTop,
                marginBottom: style.marginBottom
            };

            var collapsed = {
                height: "0px",
                opacity: 0,
                marginTop: "0px",
                marginBottom: "0px"
            };

            var previousOverflow = host.style.overflow;
            host.style.overflow = "hidden";

            var animation = host.animate(
                open ? [collapsed, expanded] : [expanded, collapsed],
                {
                    duration: open ? 360 : 300,
                    easing: "cubic-bezier(.22,.61,.36,1)"
                }
            );

            animation.onfinish = function () {
                host.style.overflow = previousOverflow;
                done();
            };
        }

        function pump() {

            if (busy) return;

            if (activeCard && activeCard !== wantedCard) {

                var previous = activeCard;
                busy = true;

                previous.setAttribute("aria-expanded", "false");

                animateHost(false, function () {

                    var focusInside = host.contains(document.activeElement);

                    host.hidden = true;

                    host.querySelectorAll("[data-inline-panel]")
                        .forEach(function (panel) {
                            panel.hidden = true;
                        });

                    activeCard = null;
                    placeHost();

                    if (!wantedCard && (restoreFocus || focusInside)) {

                        previous.focus({preventScroll:true});

                        if (restoreFocus)
                            previous.scrollIntoView({
                                block:"nearest",
                                behavior:reduced.matches ? "auto" : "smooth"
                            });
                    }

                    restoreFocus = false;
                    busy = false;
                    pump();
                });

                return;
            }

            if (!activeCard && wantedCard) {

                var card = wantedCard;

                var panel = document.getElementById(
                    card.getAttribute("aria-controls")
                );

                if (!panel || !host.contains(panel)) {
                    wantedCard = null;
                    return;
                }

                busy = true;
                activeCard = card;

                placeHost();

                host.hidden = false;
                panel.hidden = false;

                card.setAttribute("aria-expanded", "true");

                animateHost(true, function () {

                    busy = false;

                    if (wantedCard === card && outsideSection()) {
                        wantedCard = null;
                        restoreFocus = false;
                    }

                    if (wantedCard === card) {

                        var heading =
                            panel.querySelector("[data-inline-heading]");

                        if (heading)
                            heading.focus({preventScroll:true});

                        panel.scrollIntoView({
                            block:"start",
                            behavior:reduced.matches ? "auto" : "smooth"
                        });
                    }

                    pump();
                });
            }
        }

        section.addEventListener("click", function (event) {

            var thumb = event.target.closest("[data-story-thumb]");

            if (thumb) {

                var story = thumb.closest("[data-photo-story]");
                if (!story) return;

                var image = story.querySelector("[data-story-image]");
                var caption = story.querySelector("[data-story-caption]");

                if (!image) return;

                image.src = thumb.dataset.storyThumb;
                image.alt = thumb.dataset.alt || "";
                if (thumb.dataset.imageTitle) image.title = thumb.dataset.imageTitle;
                else image.removeAttribute("title");

                if (caption)
                    caption.textContent = thumb.dataset.caption || "";

                story.querySelectorAll("[data-story-thumb]")
                    .forEach(function (button) {
                        button.setAttribute(
                            "aria-pressed",
                            button === thumb ? "true" : "false"
                        );
                    });

                return;
            }

            if (event.target.closest("[data-inline-close]")) {

                wantedCard = null;
                restoreFocus = true;
                pump();
                return;
            }

            var card = event.target.closest("[data-inline-card]");

            if (!card || event.ctrlKey || event.metaKey ||
                event.shiftKey || event.altKey || event.button !== 0)
                return;

            var panel = document.getElementById(
                card.getAttribute("aria-controls")
            );

            if (!panel || !host.contains(panel)) return;

            event.preventDefault();

            wantedCard = wantedCard === card ? null : card;
            restoreFocus = !wantedCard;

            pump();
        });

        window.addEventListener("scroll", function () {

            if (scrollPending || busy || !activeCard) return;

            scrollPending = true;

            window.requestAnimationFrame(function () {

                scrollPending = false;

                if (activeCard && !busy && outsideSection()) {

                    wantedCard = null;
                    restoreFocus = false;
                    pump();
                }
            });

        }, {passive:true});

        if (mobile.addEventListener)
            mobile.addEventListener("change", placeHost);
        else
            mobile.addListener(placeHost);
    });
})();

(function () {

    "use strict";

    document.querySelectorAll("[data-review-rotator]")
        .forEach(function (root) {

            var slides = Array.from(
                root.querySelectorAll("[data-review-slide]")
            );

            if (slides.length < 2) return;

            var index = 0;
            var paused = false;
            var hovered = false;

            var prev = root.querySelector("[data-review-prev]");
            var next = root.querySelector("[data-review-next]");
            var pause = root.querySelector("[data-review-pause]");
            var count = root.querySelector("[data-review-count]");
            var all = root.querySelector("[data-all-reviews]");

            var reduced = window.matchMedia(
                "(prefers-reduced-motion: reduce)"
            );

            function show(n) {

                index = (n + slides.length) % slides.length;

                slides.forEach(function (slide, i) {
                    slide.classList.toggle("is-current", i === index);
                    slide.setAttribute(
                        "aria-hidden", i === index ? "false" : "true"
                    );
                });

                if (count)
                    count.textContent =
                        (index + 1) + " / " + slides.length;
            }

            prev.addEventListener("click", function () {
                show(index - 1);
            });

            next.addEventListener("click", function () {
                show(index + 1);
            });

            pause.addEventListener("click", function () {

                paused = !paused;

                pause.textContent = paused
                    ? root.dataset.reviewPlayLabel
                    : root.dataset.reviewPauseLabel;

                pause.setAttribute(
                    "aria-pressed", paused ? "true" : "false"
                );
            });

            root.addEventListener("mouseenter", function () {
                hovered = true;
            });

            root.addEventListener("mouseleave", function () {
                hovered = false;
            });

            if (reduced.matches)
                pause.hidden = true;

            window.setInterval(function () {

                var rect = root.getBoundingClientRect();

                if (paused || hovered || reduced.matches ||
                    document.hidden ||
                    root.contains(document.activeElement) ||
                    (all && all.open) ||
                    rect.bottom <= 0 ||
                    rect.top >= window.innerHeight)
                    return;

                show(index + 1);

            }, 9000);

        });

})();
