// Accessible tabs with keyboard navigation and URL hash sync for tournament details.
(() => {
    "use strict";

    const tabList = document.querySelector("[data-tournament-tabs]");
    if (!tabList) {
        return;
    }

    const tabs = Array.from(tabList.querySelectorAll('[role="tab"]'));
    const panels = new Map(
        Array.from(document.querySelectorAll("[data-tab-panel]")).map((panel) => [
            panel.dataset.tabPanel,
            panel
        ])
    );

    if (!tabs.length) {
        return;
    }

    const validIds = new Set(tabs.map((tab) => tab.dataset.tab));

    const activate = (targetId, options = {}) => {
        const { focus = false, updateHash = false } = options;
        const resolvedId = validIds.has(targetId) ? targetId : tabs[0].dataset.tab;

        tabs.forEach((tab) => {
            const isSelected = tab.dataset.tab === resolvedId;
            tab.classList.toggle("is-active", isSelected);
            tab.setAttribute("aria-selected", isSelected ? "true" : "false");
            tab.tabIndex = isSelected ? 0 : -1;
            if (isSelected && focus) {
                tab.focus();
            }
        });

        panels.forEach((panel, id) => {
            panel.hidden = id !== resolvedId;
        });

        if (updateHash && window.location.hash !== `#${resolvedId}`) {
            history.replaceState(null, "", `#${resolvedId}`);
        }
    };

    tabs.forEach((tab, index) => {
        tab.addEventListener("click", () => {
            activate(tab.dataset.tab, { updateHash: true });
        });

        tab.addEventListener("keydown", (event) => {
            let nextIndex = null;
            if (event.key === "ArrowRight") {
                nextIndex = (index + 1) % tabs.length;
            } else if (event.key === "ArrowLeft") {
                nextIndex = (index - 1 + tabs.length) % tabs.length;
            } else if (event.key === "Home") {
                nextIndex = 0;
            } else if (event.key === "End") {
                nextIndex = tabs.length - 1;
            }

            if (nextIndex === null) {
                return;
            }

            event.preventDefault();
            activate(tabs[nextIndex].dataset.tab, { focus: true, updateHash: true });
        });
    });

    const hashTarget = () => window.location.hash.replace(/^#/, "");

    window.addEventListener("hashchange", () => {
        const id = hashTarget();
        if (validIds.has(id)) {
            activate(id);
        }
    });

    activate(hashTarget());
})();
