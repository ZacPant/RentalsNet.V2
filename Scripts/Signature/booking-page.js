(function () {
    "use strict";

    var page = document.querySelector("[data-booking-page]");
    if (!page) return;

    var labels = page.dataset;
    var search = document.getElementById("booking-date-search");
    var arrival = document.getElementById("booking-arrival");
    var departure = document.getElementById("booking-departure");
    var status = document.getElementById("booking-status");
    var checkButton = document.getElementById("booking-check");
    var continueButton = document.getElementById("booking-continue");
    var calendarToggle = document.getElementById("booking-calendar-toggle");
    var calendarPanel = document.getElementById("Calend");
    var reservePanel = document.getElementById("Reserve");
    var area = $("#AreaPartial");
    var request = null;
    var generation = 0;
    var checkedDates = null;

    function collapse(element) {
        return bootstrap.Collapse.getOrCreateInstance(element, { toggle: false });
    }

    function showCalendar() {
        collapse(calendarPanel).show();
    }

    function updateDepartureMin() {
        var date = new Date(arrival.value + "T00:00:00Z");
        if (!isNaN(date.getTime())) {
            date.setUTCDate(date.getUTCDate() + 1);
            departure.min = date.toISOString().slice(0, 10);
            if (departure.value && departure.value < departure.min) departure.value = "";
        } else {
            departure.min = arrival.min;
        }
    }

    function invalidate() {
        generation++;
        if (request) request.abort();
        request = null;
        checkedDates = null;
        continueButton.hidden = true;
        continueButton.disabled = false;
        checkButton.disabled = false;
        status.textContent = "";
        collapse(reservePanel).hide();
        $("#headingOne").hide();
        area.empty();
    }

    arrival.addEventListener("change", function () { updateDepartureMin(); invalidate(); });
    departure.addEventListener("change", invalidate);
    calendarToggle.addEventListener("click", function () { collapse(calendarPanel).toggle(); });
    calendarPanel.addEventListener("show.bs.collapse", function () {
        calendarToggle.setAttribute("aria-expanded", "true");
    });
    calendarPanel.addEventListener("hide.bs.collapse", function () {
        calendarToggle.setAttribute("aria-expanded", "false");
    });

    function searchDates() {
        invalidate();
        if (!search.reportValidity()) return;
        var current = generation;
        var dates = { from: arrival.value, to: departure.value };
        checkButton.disabled = true;
        status.textContent = labels.checking;

        request = $.ajax({
            url: page.dataset.checkUrl,
            data: dates,
            cache: false,
            dataType: "json"
        }).done(function (result) {
            if (current !== generation) return;
            if (result.status === "available") {
                checkedDates = dates;
                var formatted = new Intl.NumberFormat(page.dataset.language, {
                    style: "currency", currency: "EUR"
                }).format(result.amount);
                status.textContent = labels.available.replace("{0}", result.nights).replace("{1}", formatted);
                continueButton.hidden = false;
            } else if (result.status === "minimum") {
                status.textContent = labels.minimumStay.replace("{0}", result.minimum);
                showCalendar();
            } else if (result.status === "unavailable") {
                status.textContent = labels.datesUnavailable;
                showCalendar();
            } else {
                status.textContent = labels.checkDates;
            }
        }).fail(function (_, reason) {
            if (current !== generation || reason === "abort") return;
            status.textContent = labels.checkFailed;
        }).always(function () {
            if (current === generation) {
                request = null;
                checkButton.disabled = false;
            }
        });
    }

    search.addEventListener("submit", function (event) {
        event.preventDefault();
        searchDates();
    });

    // The full calendar is a second way to select the same dates.
    window.selectBookingDates = function (from, to) {
        arrival.value = from;
        departure.value = to;
        updateDepartureMin();
        searchDates();
        search.scrollIntoView({ behavior: "smooth", block: "center" });
    };

    continueButton.addEventListener("click", function () {
        if (!checkedDates) return;
        var current = generation;
        continueButton.disabled = true;
        request = $.ajax({
            url: page.dataset.prepareUrl,
            data: checkedDates,
            cache: false,
            dataType: "html"
        }).done(function (html) {
            if (current !== generation) return;
            area.html(html);
            if ($.validator && $.validator.unobtrusive) {
                $.validator.unobtrusive.parse(area);
            }
            $("#headingOne").show();
            collapse(reservePanel).show();
            continueButton.hidden = true;
        }).fail(function (xhr, reason) {
            if (current !== generation || reason === "abort") return;
            if (xhr.status === 409) {
                continueButton.hidden = true;
                checkedDates = null;
                status.textContent = labels.datesChanged;
                showCalendar();
            } else {
                status.textContent = labels.bookingFailed;
            }
        }).always(function () {
            if (current === generation) {
                request = null;
                continueButton.disabled = false;
            }
        });
    });

    var policy = document.getElementById("Name");
    if (policy) {
        policy.addEventListener("shown.bs.collapse", function () {
            policy.scrollIntoView({ behavior: "smooth", block: "start" });
        });
    }

    var contact = document.getElementById("booking-contact-form");
    if (contact) {
        var contactStatus = document.getElementById("contact-status");
        var send = contact.querySelector("button[type=submit]");
        contact.addEventListener("submit", function (event) {
            event.preventDefault();
            if (send.disabled || !contact.reportValidity()) return;
            document.getElementById("contact-from").value = arrival.value;
            document.getElementById("contact-to").value = departure.value;
            send.disabled = true;
            contactStatus.textContent = labels.sending;
            $.ajax({
                url: contact.action,
                type: "POST",
                data: $(contact).serialize(),
                dataType: "json"
            }).done(function (result) {
                if (result.status === "sent") {
                    contact.reset();
                    contactStatus.textContent = labels.messageSent;
                } else if (result.status === "invalid") {
                    contactStatus.textContent = labels.checkMessage;
                } else if (result.status === "wait") {
                    contactStatus.textContent = labels.messageWait;
                } else {
                    contactStatus.textContent = labels.messageFailed;
                }
            }).fail(function () {
                contactStatus.textContent = labels.messageFailed;
            }).always(function () {
                send.disabled = false;
            });
        });
    }
})();
