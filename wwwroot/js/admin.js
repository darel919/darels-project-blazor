(function () {
    "use strict";

    var list = document.querySelector("[data-refresh-seconds]");
    if (!list || list.getAttribute("data-active") !== "true") {
        return;
    }

    var seconds = Number(list.getAttribute("data-refresh-seconds"));
    var maxRefreshes = Number(list.getAttribute("data-refresh-max"));
    var url = new URL(window.location.href);
    var refreshes = Number(url.searchParams.get("refresh") || "0");

    if (!(seconds > 0) || !(refreshes < maxRefreshes)) {
        return;
    }

    window.setTimeout(function () {
        url.searchParams.set("refresh", String(refreshes + 1));
        window.location.replace(url.toString());
    }, seconds * 1000);
})();
