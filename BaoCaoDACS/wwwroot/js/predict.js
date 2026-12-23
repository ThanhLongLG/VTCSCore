(() => {
    "use strict";

    const esc = (value) =>
        typeof window.escapeHtml === "function"
            ? window.escapeHtml(value)
            : String(value ?? "").replace(/[&<>"'`=/]/g, (c) => `&#${c.charCodeAt(0)};`);

    // Apply probability bar widths from data-prob attributes
    document.querySelectorAll("[data-prob-width]").forEach((segment) => {
        const raw = Number.parseFloat(segment.getAttribute("data-prob-width") ?? "");
        if (!Number.isNaN(raw)) {
            const clamped = Math.max(0, Math.min(100, raw));
            segment.style.width = `${clamped}%`;
        }
    });

    const tournamentSelect = document.getElementById("tournamentSelect");
    const matchSelect = document.getElementById("matchSelect");
    const status = document.getElementById("matchSelectStatus");

    if (!tournamentSelect || !matchSelect || !status) return;

    tournamentSelect.addEventListener("change", async function () {
        const tournamentId = this.value;
        matchSelect.innerHTML = '<option value="">Chọn một trận đấu</option>';
        matchSelect.disabled = true;

        if (!tournamentId) {
            status.textContent = "Hãy chọn giải đấu trước.";
            return;
        }

        status.textContent = "Đang tải danh sách trận đấu...";

        try {
            const response = await fetch(
                `/Predict/GetMatchesByTournament?tournamentId=${encodeURIComponent(tournamentId)}`
            );
            if (!response.ok) {
                throw new Error("Không thể tải danh sách trận đấu.");
            }

            const matches = await response.json();
            if (Array.isArray(matches) && matches.length > 0) {
                const optionsHtml = matches
                    .map((match) => `<option value="${esc(match.id)}">${esc(match.text)}</option>`)
                    .join("");
                matchSelect.innerHTML = `<option value="">Chọn một trận đấu</option>${optionsHtml}`;
                matchSelect.disabled = false;
                status.textContent = `Đã tìm thấy ${matches.length} trận đấu.`;
            } else {
                status.textContent = "Giải đấu này chưa có trận phù hợp.";
            }
        } catch {
            status.textContent = "Không tải được danh sách trận. Vui lòng thử lại.";
        }
    });
})();
