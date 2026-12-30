// Reloads the planner when another tournament is picked, to prefill its start time.
(() => {
    "use strict";

    const form = document.querySelector("[data-plan-form]");
    const tournament = document.getElementById("Request_TournamentId");
    if (!form || !tournament) return;

    tournament.addEventListener("change", () => {
        // Never discard names or a preview the admin already has on screen.
        const typed = ["Request_Courts", "Request_Referees"]
            .some((id) => document.getElementById(id)?.value.trim());
        if (typed || form.dataset.hasPreview === "true") return;

        const url = new URL(form.dataset.planUrl, window.location.origin);
        if (tournament.value) url.searchParams.set("tournamentId", tournament.value);
        window.location.assign(url);
    });
})();
