(function () {
    "use strict";
    var greek = document.documentElement.lang === "el";
    function t(el, en) { return greek ? el : en; }

    // Native details/name handles this in current browsers. Keep the same
    // exclusive behavior on clients which do not support named details.
    document.querySelectorAll("[data-exclusive-details]").forEach(function (group) {
        group.addEventListener("toggle", function (event) {
            var opened = event.target;
            if (opened.tagName !== "DETAILS" || !opened.open ||
                opened.parentElement !== group) return;

            Array.prototype.forEach.call(group.children, function (item) {
                if (item !== opened && item.tagName === "DETAILS" && item.open)
                    item.open = false;
            });
        }, true);
    });

    var openers = new WeakMap();
    var dialogs = document.querySelectorAll(".operation-dialog");
    dialogs.forEach(function (dialog) {
        dialog.addEventListener("close", function () {
            if (!document.querySelector(".operation-dialog[open]"))
                document.documentElement.classList.remove("operation-modal-open");
            var opener = openers.get(dialog);
            if (opener && opener.isConnected) opener.focus();
        });
        dialog.addEventListener("click", function (event) {
            if (event.target !== dialog) return;
            var bounds = dialog.getBoundingClientRect();
            if (event.clientX < bounds.left || event.clientX > bounds.right ||
                event.clientY < bounds.top || event.clientY > bounds.bottom) dialog.close();
        });
    });

    document.addEventListener("click", function (event) {
        var open = event.target.closest("[data-operation-open]");
        if (open) {
            var dialog = document.getElementById(open.dataset.operationOpen);
            if (!dialog || typeof dialog.showModal !== "function" || dialog.open) return;
            event.preventDefault();
            openers.set(dialog, open);
            dialog.querySelectorAll("[data-operation-src]").forEach(function (img) {
                img.src = img.dataset.operationSrc;
                img.removeAttribute("data-operation-src");
            });
            dialog.showModal();
            document.documentElement.classList.add("operation-modal-open");
            return;
        }
        var close = event.target.closest("[data-operation-close]");
        if (close) close.closest("dialog").close();
    });

    document.querySelectorAll("[data-service-request]").forEach(function (form) {
        var send = form.querySelector("button[type=submit]");
        var status = form.querySelector("[data-service-status]");
        var book = form.querySelector("[data-service-book]");
        var pending = false;
        form.addEventListener("submit", function (event) {
            event.preventDefault();
            if (pending || !form.reportValidity()) return;
            if (book) book.hidden = true;
            if (!form.querySelector('input[name="serviceIds"]:checked')) {
                status.textContent = t("Επιλέξτε τουλάχιστον μία υπηρεσία.", "Select at least one service.");
                return;
            }
            send.disabled = true;
            pending = true;
            status.textContent = t("Αποστολή…", "Sending…");
            fetch(form.action, {
                method: "POST",
                credentials: "same-origin",
                body: new URLSearchParams(new FormData(form)),
                headers: { "Accept": "application/json" }
            }).then(function (response) {
                if (!response.ok) throw new Error("Request failed");
                return response.json();
            }).then(function (result) {
                switch (result.status) {
                    case "sent":
                        form.reset();
                        status.textContent = t("Το αίτημά σας εστάλη. Ευχαριστούμε!", "Your request has been sent. Thank you!");
                        break;
                    case "not-eligible":
                        status.textContent = t("Δεν βρέθηκε ενεργή κράτηση με αυτό το email.", "No active reservation was found for this email.");
                        if (book) book.hidden = false;
                        break;
                    case "invalid":
                        status.textContent = t("Ελέγξτε τις επιλογές και το email σας.", "Please check your selections and email.");
                        break;
                    case "wait":
                        status.textContent = t("Περιμένετε λίγο πριν στείλετε νέο αίτημα.", "Please wait before sending another request.");
                        break;
                    default:
                        throw new Error("Request failed");
                }
            }).catch(function () {
                status.textContent = t("Η αποστολή απέτυχε. Δοκιμάστε ξανά.", "The request could not be sent. Please try again.");
            }).finally(function () {
                pending = false;
                send.disabled = false;
            });
        });
    });
})();
