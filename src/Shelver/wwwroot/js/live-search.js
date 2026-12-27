// A search form marked with data-results-url shows its results as the search is typed, in the
// shelf view's Add and on Products. Each change to the search asks the server for the results
// alone and swaps them in, and the page's address keeps the search, so a reload or the back
// button shows the same results. Text that only differs by spaces at its ends asks for
// nothing, and a new request cancels the one still waiting. If the answer is not the results,
// such as the sign-in page after the session ends, the search is sent as a normal page load
// instead.
(function () {
    "use strict";

    const searchBox = document.querySelector("form[data-results-url] input[name=search]");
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
