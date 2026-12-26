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

// While adding, the results follow the search as it is typed. Each change to the search asks
// the server for the results alone and swaps them in, and the page's address keeps the search,
// so a reload after an add shows the same results. Text that only differs by spaces at its
// ends asks for nothing, and a new request cancels the one still waiting. If the answer is not
// the results, such as the sign-in page after the session ends, the search is sent as a normal
// page load instead.
(function () {
    "use strict";

    const searchBox = document.querySelector(".shelf-add input[name=search]");
    if (searchBox === null) {
        return;
    }
    const form = searchBox.form;
    const results = document.getElementById("search-results");
    let shownSearch = searchBox.value.trim();
    let waiting = null;

    searchBox.addEventListener("input", showResults);

    async function showResults() {
        const search = searchBox.value.trim();
        if (search === shownSearch) {
            return;
        }
        shownSearch = search;
        if (waiting !== null) {
            waiting.abort();
        }
        const request = new AbortController();
        waiting = request;
        const resultsUrl = new URL(form.dataset.resultsUrl, location.href);
        resultsUrl.searchParams.set("search", search);
        let html;
        try {
            const response = await fetch(resultsUrl, { signal: request.signal });
            if (!response.ok || response.redirected) {
                form.submit();
                return;
            }
            html = await response.text();
        } catch (error) {
            if (error.name !== "AbortError") {
                form.submit();
            }
            return;
        }
        waiting = null;
        results.innerHTML = html;
        const pageUrl = new URL(location.href);
        pageUrl.searchParams.set("search", search);
        history.replaceState(null, "", pageUrl);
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
