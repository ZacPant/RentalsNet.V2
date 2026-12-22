(function(){
    "use strict";

    // The header can resize with the logo, fonts or responsive layout.
    // Measure it independently of the parallax (service pages have none).
    var action = document.querySelector("[data-story-sticky-action]");
    var header = document.querySelector(".layout-head, .story-header");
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

    var images = document.querySelectorAll(
        "[data-story-parallax] img");

    if (!images.length) return;

    var mobile = window.matchMedia("(max-width:760px)");
    var reduced = window.matchMedia(
        "(prefers-reduced-motion:reduce)");

    var pending = false;

    function update(){
        pending = false;

        Array.prototype.forEach.call(images,function(img){

            if(mobile.matches || reduced.matches){
                img.style.transform = "";
                return;
            }

            var r = img.parentNode.getBoundingClientRect();
            var vh = window.innerHeight;

            if(r.bottom < 0 || r.top > vh) return;

            var distance = (vh/2 - r.top - r.height/2)
                         / (vh/2 + r.height/2);

            distance = Math.max(-1,Math.min(1,distance));

            img.style.transform =
                "translateY(" + (distance * 6) + "%)";
        });
    }

    function requestUpdate(){
        if(pending) return;
        pending = true;
        window.requestAnimationFrame(update);
    }

    window.addEventListener("scroll",requestUpdate,
        {passive:true});

    window.addEventListener("resize",requestUpdate);
    requestUpdate();

})();