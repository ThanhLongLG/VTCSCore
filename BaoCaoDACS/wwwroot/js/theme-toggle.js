(() => {
    "use strict";

    const storageKey = "vct-theme";
    const root = document.documentElement;

    const getSavedTheme = () => {
        try {
            const savedTheme = localStorage.getItem(storageKey);
            return savedTheme === "light" || savedTheme === "dark" ? savedTheme : null;
        } catch {
            return null;
        }
    };

    const updateControls = (theme) => {
        const nextThemeLabel = theme === "dark"
            ? "Chuyển sang giao diện sáng"
            : "Chuyển sang giao diện tối";

        document.querySelectorAll("[data-theme-toggle]").forEach((button) => {
            button.setAttribute("aria-label", nextThemeLabel);
            button.setAttribute("title", nextThemeLabel);
            button.setAttribute("aria-pressed", theme === "dark" ? "true" : "false");
        });

        const themeColor = document.getElementById("vctThemeColor");
        if (themeColor) {
            themeColor.setAttribute("content", theme === "dark" ? "#0F172A" : "#FFFFFF");
        }
    };

    const applyTheme = (theme, persist) => {
        const resolved = theme === "dark" ? "dark" : "light";
        root.dataset.theme = resolved;
        root.setAttribute("data-bs-theme", resolved);
        updateControls(resolved);

        if (persist) {
            try {
                localStorage.setItem(storageKey, resolved);
            } catch {
                // Keep theme applied for the current session when storage is unavailable.
            }
        }
    };

    const initialTheme = getSavedTheme() ?? "light";
    applyTheme(initialTheme, false);

    document.querySelectorAll("[data-theme-toggle]").forEach((button) => {
        button.addEventListener("click", () => {
            applyTheme(root.dataset.theme === "dark" ? "light" : "dark", true);
        });
    });

    requestAnimationFrame(() => root.classList.add("vct-theme-ready"));
})();
