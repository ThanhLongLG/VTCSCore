(() => {
    "use strict";

    const modal = document.getElementById("tournamentModal");
    const dialog = modal?.querySelector("[role='dialog']");
    const select = modal?.querySelector("select");
    const spinner = modal?.querySelector(".loading-spinner");
    const confirmButton = modal?.querySelector(".btn-confirm");
    const cancelButton = modal?.querySelector(".btn-cancel");
    const closeButton = modal?.querySelector(".btn-close");
    const launcherButton = document.getElementById("chamDiemBtn");
    let previousFocus = null;

    const focusPrimaryControl = () => {
        const customTrigger = modal?.querySelector(".vct-custom-select__trigger");
        if (customTrigger && !customTrigger.disabled) {
            customTrigger.focus();
            return;
        }
        if (select && !select.disabled && !select.classList.contains("vct-native-select")) {
            select.focus();
            return;
        }
        (dialog || cancelButton || closeButton)?.focus();
    };

    const closeScoringModal = () => {
        if (!modal) return;
        modal.style.display = "none";
        document.body.classList.remove("modal-open");
        if (previousFocus instanceof HTMLElement && previousFocus.isConnected) {
            previousFocus.focus();
        }
        previousFocus = null;
    };

    const formatMatchLabel = (match) => {
        const details = [
            match.tournamentName,
            match.loaiHinhThiDau,
            match.vongdau,
            match.date,
            match.sanDau ? (/^s[àâ]n/i.test(match.sanDau) ? match.sanDau : `Sàn ${match.sanDau}`) : null
        ].filter(Boolean);

        return `${match.matchId} — ${details.join(" · ")}`;
    };

    window.hienThiDanhSachGiaiDau = async () => {
        if (!modal || !select || !spinner) return;

        previousFocus = document.activeElement instanceof HTMLElement ? document.activeElement : null;
        modal.style.display = "flex";
        document.body.classList.add("modal-open");
        spinner.style.display = "block";
        select.disabled = true;
        select.replaceChildren(new Option("Đang tải danh sách trận đấu...", ""));
        (dialog || cancelButton)?.focus();

        try {
            const response = await fetch("/Home/GetMatches", {
                headers: { Accept: "application/json" },
                credentials: "same-origin"
            });

            if (!response.ok) {
                throw new Error(`Không thể tải danh sách trận đấu (HTTP ${response.status}).`);
            }

            const matches = await response.json();
            select.replaceChildren(new Option("Chọn trận đấu", ""));

            matches.forEach((match) => {
                select.add(new Option(formatMatchLabel(match), match.matchId));
            });

            if (matches.length === 0) {
                select.replaceChildren(new Option("Hiện không có trận đấu cần chấm điểm", ""));
            }
        } catch (error) {
            console.error("Lỗi tải danh sách trận đấu:", error);
            select.replaceChildren(new Option("Không thể tải danh sách trận đấu", ""));
            if (window.Swal) {
                Swal.fire("Lỗi", error.message, "error");
            }
        } finally {
            spinner.style.display = "none";
            select.disabled = false;
            select.dispatchEvent(new Event("change", { bubbles: true }));
            if (modal.style.display === "flex") {
                requestAnimationFrame(focusPrimaryControl);
            }
        }
    };

    launcherButton?.addEventListener("click", () => {
        window.hienThiDanhSachGiaiDau();
    });

    confirmButton?.addEventListener("click", () => {
        const matchId = select?.value;
        if (!matchId) {
            if (window.Swal) {
                Swal.fire("Cảnh báo", "Vui lòng chọn một trận đấu.", "warning");
            }
            return;
        }

        window.location.href = `/ChamDiem/Index?matchId=${encodeURIComponent(matchId)}`;
    });

    cancelButton?.addEventListener("click", closeScoringModal);
    closeButton?.addEventListener("click", closeScoringModal);

    modal?.addEventListener("click", (event) => {
        if (event.target === modal) {
            closeScoringModal();
        }
    });

    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape" && modal?.style.display === "flex") {
            closeScoringModal();
        }
    });
})();
