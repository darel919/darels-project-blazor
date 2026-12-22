(() => {
    const SUGGEST_DEBOUNCE_MS = 200;

    const initSearch = () => {
        const form = document.querySelector("form.search");
        const input = document.querySelector("[data-search-input]");
        const list = document.querySelector("[data-search-list]");
        if (!form || !input || !list) {
            return;
        }

        let timer = 0;
        let controller = null;
        let options = [];
        let activeIndex = -1;

        const close = () => {
            controller?.abort();
            list.replaceChildren();
            list.hidden = true;
            options = [];
            activeIndex = -1;
            input.setAttribute("aria-expanded", "false");
            input.removeAttribute("aria-activedescendant");
        };

        const go = (id) => {
            window.location.assign(`/watch?v=${encodeURIComponent(id)}`);
        };

        const setActive = (index) => {
            options.forEach((option, position) => {
                option.setAttribute("aria-selected", String(position === index));
            });
            activeIndex = index;
            if (index >= 0) {
                input.setAttribute("aria-activedescendant", options[index].id);
            } else {
                input.removeAttribute("aria-activedescendant");
            }
        };

        const createOption = (item, position) => {
            const option = document.createElement("li");
            option.id = `search-option-${position}`;
            option.setAttribute("role", "option");
            option.setAttribute("aria-selected", "false");
            option.textContent = item.title;
            option.dataset.id = item.id;
            option.addEventListener("mousedown", (event) => {
                event.preventDefault();
                go(item.id);
            });
            return option;
        };

        const render = (items) => {
            options = items.map(createOption);
            list.replaceChildren(...options);
            list.hidden = options.length === 0;
            input.setAttribute("aria-expanded", String(options.length > 0));
            activeIndex = -1;
        };

        const fetchSuggestions = async (term) => {
            controller?.abort();
            controller = new AbortController();
            try {
                const response = await fetch(`/api/search/suggest?q=${encodeURIComponent(term)}`, {
                    signal: controller.signal,
                    headers: { Accept: "application/json" },
                });
                if (!response.ok) {
                    close();
                    return;
                }
                const items = await response.json();
                render(Array.isArray(items) ? items : []);
            } catch (error) {
                if (error.name !== "AbortError") {
                    console.error("Search suggestions failed", error);
                    close();
                }
            }
        };

        const moveActive = (step) => {
            const next = (activeIndex + step + options.length) % options.length;
            setActive(next);
        };

        input.addEventListener("input", () => {
            clearTimeout(timer);
            const term = input.value.trim();
            if (term.length === 0) {
                close();
                return;
            }
            timer = setTimeout(() => fetchSuggestions(term), SUGGEST_DEBOUNCE_MS);
        });

        input.addEventListener("keydown", (event) => {
            const open = !list.hidden && options.length > 0;
            if (event.key === "Escape" && open) {
                event.preventDefault();
                close();
            } else if (event.key === "ArrowDown" && open) {
                event.preventDefault();
                moveActive(1);
            } else if (event.key === "ArrowUp" && open) {
                event.preventDefault();
                moveActive(-1);
            } else if (event.key === "Enter" && open && activeIndex >= 0) {
                event.preventDefault();
                go(options[activeIndex].dataset.id);
            }
        });

        form.addEventListener("focusout", (event) => {
            if (!form.contains(event.relatedTarget)) {
                close();
            }
        });
    };

    const announce = (status, message) => {
        if (status) {
            status.textContent = message;
        }
    };

    const share = async (button) => {
        const status = button.parentElement?.querySelector("[data-share-status]");
        const data = {
            title: button.dataset.shareTitle,
            text: button.dataset.shareText,
            url: button.dataset.shareUrl,
        };
        try {
            if (navigator.share) {
                await navigator.share(data);
            } else if (navigator.clipboard?.writeText) {
                await navigator.clipboard.writeText(data.url);
                announce(status, "Link copied.");
            } else {
                announce(status, "Sharing is not supported here. Copy the address from the address bar.");
            }
        } catch (error) {
            if (error.name !== "AbortError") {
                console.error("Sharing failed", error);
                announce(status, "Sharing failed. Copy the address from the address bar.");
            }
        }
    };

    const initShareButtons = () => {
        document.querySelectorAll("[data-share]").forEach((button) => {
            button.addEventListener("click", () => share(button));
        });
    };

    const initThumbnailFallback = () => {
        document.addEventListener("error", (event) => {
            if (event.target instanceof HTMLImageElement && event.target.matches("img[data-thumb]")) {
                event.target.hidden = true;
            }
        }, true);
        for (const image of document.querySelectorAll("img[data-thumb]")) {
            if (image.complete && image.naturalWidth === 0) {
                image.hidden = true;
            }
        }
    };

    const initTheaterMode = () => {
        const layout = document.querySelector("[data-watch-layout]");
        const toggle = document.querySelector("[data-theater]");
        if (!layout || !toggle) {
            return;
        }

        const apply = (on) => {
            layout.classList.toggle("is-theater", on);
            toggle.setAttribute("aria-pressed", String(on));
        };

        apply(document.cookie.split("; ").includes("theater=1"));
        toggle.hidden = false;
        toggle.addEventListener("click", () => {
            const on = !layout.classList.contains("is-theater");
            apply(on);
            document.cookie = `theater=${on ? 1 : 0}; path=/; max-age=31536000; samesite=lax`;
        });
    };

    initSearch();
    initTheaterMode();
    initShareButtons();
    initThumbnailFallback();
})();
