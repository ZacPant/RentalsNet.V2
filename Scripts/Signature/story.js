(function(){
    "use strict";

    // The header can resize with the logo, fonts or responsive layout.
    // Measure it independently of the parallax (service pages have none).
    var action = document.querySelector("[data-story-sticky-action]");
    var header = document.querySelector(".layout-head");
    if (action && header) {
        function updateActionOffset() {
            action.style.setProperty("--story-header-height",
                Math.ceil(header.getBoundingClientRect().height) + "px");
        }

        updateActionOffset();
        window.addEventListener("resize", updateActionOffset);
        window.addEventListener("load", updateActionOffset);
        if (typeof ResizeObserver !== "undefined") {
            var headerObserver = new ResizeObserver(updateActionOffset);
            headerObserver.observe(header);
        }
    }

    // CSS percentages cannot refer to a sibling's rendered height.
    if (typeof ResizeObserver !== "undefined") {
        var sizing = new ResizeObserver(function (entries) {
            entries.forEach(function (entry) {
                var element = entry.target;
                var style = element.closest(".story-spread").style;
                if (element.matches("img")) {
                    style.setProperty("--top-width", entry.contentRect.width + "px");
                    style.setProperty("--top-height", entry.contentRect.height + "px");
                } else {
                    style.setProperty("--copy-height", entry.contentRect.height + "px");
                }
            });
        });
        document.querySelectorAll(".story-spread .story-copy, .story-photo-stack > figure img")
            .forEach(function (element) { sizing.observe(element); });
    }

    // At a shared height, the combined width is height times the sum of the ratios.
    document.querySelectorAll(".story-secondary").forEach(function (row) {
        var photos = row.querySelectorAll("img");
        if (photos.length !== 2 || !row.parentElement.querySelector(":scope > figure img[src]")) return;

        function measurePair() {
            if (!photos[0].naturalHeight || !photos[1].naturalHeight) return;
            var ratio = photos[0].naturalWidth / photos[0].naturalHeight +
                        photos[1].naturalWidth / photos[1].naturalHeight;
            row.style.setProperty("--pair-ratio", ratio);
            row.classList.add("story-pair");
        }

        photos.forEach(function (photo) { photo.addEventListener("load", measurePair); });
        measurePair();
    });

    var frames = document.querySelectorAll(".story-parallax");
    if (!frames.length) return;

    var motion = window.matchMedia(
        "(max-width:760px) and (prefers-reduced-motion:no-preference), " +
        "(hover:none) and (prefers-reduced-motion:no-preference)");
    var pending = false;

    function update() {
        pending = false;
        if (!motion.matches) return;
        var vh = window.innerHeight;
        frames.forEach(function (frame) {
            var rect = frame.getBoundingClientRect();
            if (rect.bottom < 0 || rect.top > vh) return;

            // Limit travel to 12.8% of the frame inside a 14% bleed.
            var progress = (vh - rect.top - rect.bottom) / (vh + rect.height);
            frame.style.setProperty("--story-shift", (progress * 10) + "%");
        });
    }

    function requestUpdate() {
        if (pending) return;
        pending = true;
        window.requestAnimationFrame(update);
    }

    function syncMotion() {
        frames.forEach(function (frame) {
            frame.classList.toggle("motion-ready", motion.matches);
            if (!motion.matches) frame.style.removeProperty("--story-shift");
        });
        if (motion.matches) {
            window.addEventListener("scroll", requestUpdate, { passive: true });
            window.addEventListener("resize", requestUpdate);
            window.addEventListener("load", requestUpdate);
            requestUpdate();
        } else {
            window.removeEventListener("scroll", requestUpdate);
            window.removeEventListener("resize", requestUpdate);
            window.removeEventListener("load", requestUpdate);
        }
    }

    if (motion.addEventListener) motion.addEventListener("change", syncMotion);
    else motion.addListener(syncMotion);
    syncMotion();
})();