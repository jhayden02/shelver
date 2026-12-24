// This keeps scroll positions across a change that reloads the same page, such as adding a
// variant from the bottom of the search results. Each posted form, and each script that
// reloads the page, saves the page's scroll position and that of every element marked with
// data-keep-scroll. The next page restores them only if it is the same page, and only once,
// so arriving at a page any other way starts at the top.
(function () {
    "use strict";

    const storageKey = "kept-scroll";

    function saveScroll() {
        const positions = {};
        for (const element of document.querySelectorAll("[data-keep-scroll]")) {
            positions[element.dataset.keepScroll] = element.scrollTop;
        }
        sessionStorage.setItem(storageKey, JSON.stringify({ path: location.pathname, page: window.scrollY, positions: positions }));
    }

    // Scripts that reload the page call this first.
    window.saveScroll = saveScroll;

    // A search is a form sent with get, and its new results should start at the top.
    document.addEventListener("submit", (event) => {
        if (event.target.method === "post") {
            saveScroll();
        }
    });

    const saved = JSON.parse(sessionStorage.getItem(storageKey));
    sessionStorage.removeItem(storageKey);
    if (saved !== null && saved.path === location.pathname) {
        for (const element of document.querySelectorAll("[data-keep-scroll]")) {
            element.scrollTop = saved.positions[element.dataset.keepScroll] ?? 0;
        }
        window.scrollTo(0, saved.page);
    }
}());
