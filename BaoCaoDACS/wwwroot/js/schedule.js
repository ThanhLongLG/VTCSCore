// Client-side filtering and referee scoring actions for the schedule page.
(() => {
    "use strict";

    const safeEscapeHtml = (value) => {
        if (typeof window.escapeHtml === "function") {
            return window.escapeHtml(value);
        }
        return String(value ?? "").replace(/[&<>"'`=/]/g, (c) => `&#${c.charCodeAt(0)};`);
    };

    const normalizeText = (value) => String(value ?? "")
        .toLowerCase()
        .normalize("NFD")
        .replace(/[\u0300-\u036f]/g, "")
        .replace(/đ/g, "d")
        .trim();

    // Filtering
    const statusButtons = Array.from(document.querySelectorAll("[data-filter-status]"));
    const tournamentSelect = document.getElementById("scheduleTournamentFilter");
    const searchInput = document.getElementById("scheduleSearch");
    const resultCount = document.getElementById("scheduleResultCount");
    const emptyState = document.getElementById("scheduleFilterEmpty");
    const resetButton = document.getElementById("scheduleResetFilters");
    const dayGroups = Array.from(document.querySelectorAll("[data-day-group]"));
    const matchItems = Array.from(document.querySelectorAll("[data-match-item]"));

    const indexedItems = matchItems.map((el) => ({
        el,
        status: el.dataset.status || "",
        tournament: el.dataset.tournament || "",
        rawSearch: (el.dataset.search || "").toLowerCase(),
        foldedSearch: normalizeText(el.dataset.search || "")
    }));

    const state = {
        status: "all",
        tournament: "",
        query: ""
    };

    const applyFilters = () => {
        if (!matchItems.length) {
            return;
        }

        const rawQuery = state.query.toLowerCase().trim();
        const foldedQuery = normalizeText(state.query);
        let visibleTotal = 0;

        for (const item of indexedItems) {
            const statusOk = state.status === "all" || item.status === state.status;
            const tournamentOk = !state.tournament || item.tournament === state.tournament;
            const queryOk = !rawQuery
                || item.rawSearch.includes(rawQuery)
                || item.foldedSearch.includes(foldedQuery);
            const visible = statusOk && tournamentOk && queryOk;
            item.el.hidden = !visible;
            if (visible) {
                visibleTotal += 1;
            }
        }

        for (const group of dayGroups) {
            const visibleInGroup = group.querySelectorAll("[data-match-item]:not([hidden])").length;
            group.hidden = visibleInGroup === 0;
            const dayCount = group.querySelector("[data-day-count]");
            if (dayCount) {
                dayCount.textContent = `${visibleInGroup} trận`;
            }
        }

        if (emptyState) {
            emptyState.hidden = visibleTotal > 0;
        }

        if (resultCount) {
            const isFiltered = state.status !== "all" || Boolean(state.tournament) || Boolean(rawQuery);
            resultCount.textContent = isFiltered
                ? `Hiển thị ${visibleTotal} / ${indexedItems.length} trận đấu`
                : `Hiển thị ${indexedItems.length} trận đấu`;
        }
    };

    statusButtons.forEach((button) => {
        button.addEventListener("click", () => {
            state.status = button.dataset.filterStatus || "all";
            statusButtons.forEach((btn) => {
                const active = btn === button;
                btn.classList.toggle("is-active", active);
                btn.setAttribute("aria-pressed", active ? "true" : "false");
            });
            applyFilters();
        });
    });

    tournamentSelect?.addEventListener("change", () => {
        state.tournament = tournamentSelect.value || "";
        applyFilters();
    });

    searchInput?.addEventListener("input", () => {
        state.query = searchInput.value || "";
        applyFilters();
    });

    resetButton?.addEventListener("click", () => {
        state.status = "all";
        state.tournament = "";
        state.query = "";

        statusButtons.forEach((btn) => {
            const active = btn.dataset.filterStatus === "all";
            btn.classList.toggle("is-active", active);
            btn.setAttribute("aria-pressed", active ? "true" : "false");
        });

        if (tournamentSelect) {
            tournamentSelect.value = "";
            tournamentSelect.dispatchEvent(new Event("change", { bubbles: true }));
        }

        if (searchInput) {
            searchInput.value = "";
        }

        applyFilters();
    });

    // Referee scoring action (same endpoints and confirmation flow as previous inline script)
    async function handleScoreMatch(matchId) {
        try {
            if (!matchId || matchId === "undefined") {
                Swal.fire("Cảnh báo", "Vui lòng chọn trận đấu hợp lệ", "warning");
                return;
            }

            const response = await fetch(`/ChamDiem/GetMatchParticipants?matchId=${encodeURIComponent(matchId)}`, {
                method: "GET",
                headers: {
                    Accept: "application/json"
                }
            });

            if (!response.ok) {
                throw new Error(`Lỗi kiểm tra trạng thái: ${response.status}`);
            }

            const data = await response.json();
            const vdv1 = data.vanDongVien1 || data.VanDongVien1;

            if (vdv1 && vdv1.trangthai === 1) {
                const { isConfirmed } = await Swal.fire({
                    title: "Cảnh báo",
                    html: "<div class=\"text-center\"><p>Trận đấu này đã được chấm điểm.</p><p>Bạn có muốn xem lại kết quả không?</p></div>",
                    icon: "warning",
                    showCancelButton: true,
                    confirmButtonText: "Xem kết quả",
                    cancelButtonText: "Đóng"
                });

                if (isConfirmed) {
                    window.location.href = "/Home/Index";
                }
                return;
            }

            const safeMatchId = safeEscapeHtml(matchId);
            const { isConfirmed } = await Swal.fire({
                title: "Xác nhận chấm điểm",
                html: `<p>Bạn có chắc muốn chấm điểm cho trận đấu <b>${safeMatchId}</b> không?</p>`,
                icon: "question",
                showCancelButton: true,
                confirmButtonText: "Đồng ý",
                cancelButtonText: "Hủy"
            });

            if (isConfirmed) {
                const searchParams = new URLSearchParams({ matchId });
                window.location.href = `/ChamDiem/Index?${searchParams.toString()}`;
            }
        } catch (error) {
            console.error("Chi tiết lỗi:", error);
            Swal.fire("Lỗi hệ thống", error.message, "error");
        }
    }

    window.xuLyChonGiaiDau2 = handleScoreMatch;

    document.addEventListener("click", (event) => {
        const button = event.target.closest("[data-score-match]");
        if (!button || button.disabled) {
            return;
        }
        handleScoreMatch(button.dataset.scoreMatch);
    });
})();
