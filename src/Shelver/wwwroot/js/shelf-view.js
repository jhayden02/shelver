// This keeps one tile at most selected in the shelf view while it is not being edited, so
// selecting a tile closes the one that was open. Tapping the open tile again closes it, which
// the checkbox does by itself. Without this script, several tiles can be open at once.
(function () {
    "use strict";

    const peekInputs = Array.from(document.querySelectorAll(".variant-peek input"));
    for (const input of peekInputs) {
        input.addEventListener("change", function () {
            if (!input.checked) {
                return;
            }
            for (const other of peekInputs) {
                if (other !== input) {
                    other.checked = false;
                }
            }
        });
    }
})();

// A form marked with data-confirm is sent only if the user confirms its question. A cancelled
// form stops here, so nothing else on the page, such as saving the scroll position, treats it
// as sent.
(function () {
    "use strict";

    for (const form of document.querySelectorAll("form[data-confirm]")) {
        form.addEventListener("submit", function (event) {
            if (!confirm(form.dataset.confirm)) {
                event.preventDefault();
                event.stopPropagation();
            }
        });
    }
})();
