(() => {
    "use strict";

    // Bootstrap form validation helper
    const initValidation = () => {
        document.querySelectorAll("form.needs-validation").forEach((form) => {
            form.addEventListener("submit", (event) => {
                if (!form.checkValidity()) {
                    event.preventDefault();
                    event.stopPropagation();
                }
                form.classList.add("was-validated");
            }, false);
        });
    };

    // Tournament date range validation (EndDate >= StartDate)
    const initDateRangeValidation = () => {
        const startDateInput = document.getElementById("StartDate");
        const endDateInput = document.getElementById("EndDate");
        if (!startDateInput || !endDateInput) return;

        const validateDates = () => {
            if (startDateInput.value && endDateInput.value) {
                const startDate = new Date(startDateInput.value);
                const endDate = new Date(endDateInput.value);
                if (endDate < startDate) {
                    endDateInput.setCustomValidity("Ngày kết thúc phải sau ngày bắt đầu");
                    return;
                }
            }
            endDateInput.setCustomValidity("");
        };

        endDateInput.addEventListener("change", validateDates);
        startDateInput.addEventListener("change", validateDates);
    };

    // Image file input preview for tournament forms
    const initImagePreview = () => {
        const fileInput = document.getElementById("imageInput");
        const previewContainer = document.getElementById("imagePreviewContainer");
        if (!fileInput || !previewContainer) return;

        fileInput.addEventListener("change", () => {
            const file = fileInput.files && fileInput.files[0];
            if (!file) return;

            const reader = new FileReader();
            reader.onload = (event) => {
                const img = document.createElement("img");
                img.src = String(event.target?.result ?? "");
                img.alt = file.name;
                previewContainer.replaceChildren(img);
            };
            reader.readAsDataURL(file);
        });
    };

    // Lazy-loaded accordion panels for TranDau ([data-load-url]) and KetQua ([data-results-url])
    const initLazyAccordions = () => {
        const bindPanels = (selector, urlAttr, errorMessage, bodyClass) => {
            document.querySelectorAll(selector).forEach((panel) => {
                panel.addEventListener("show.bs.collapse", async () => {
                    if (panel.dataset.loaded === "true" || panel.dataset.loading === "true") {
                        return;
                    }

                    const url = panel.getAttribute(urlAttr);
                    if (!url) return;

                    panel.dataset.loading = "true";

                    try {
                        const response = await fetch(url, {
                            headers: { "X-Requested-With": "XMLHttpRequest" }
                        });

                        if (!response.ok) {
                            throw new Error(`HTTP ${response.status}`);
                        }

                        panel.innerHTML = await response.text();
                        panel.dataset.loaded = "true";
                    } catch {
                        panel.innerHTML = `
                            <div class="admin-group__state admin-group__state--error ${bodyClass}" role="alert">
                                <i class="bi bi-exclamation-circle" aria-hidden="true"></i>
                                <span>${errorMessage}</span>
                            </div>`;
                    } finally {
                        panel.dataset.loading = "false";
                    }
                });
            });
        };

        bindPanels(
            "[data-load-url]",
            "data-load-url",
            "Không thể tải danh sách trận. Hãy đóng nhóm và mở lại để thử lại.",
            "match-tournament-group__body"
        );

        bindPanels(
            "[data-results-url]",
            "data-results-url",
            "Không thể tải danh sách kết quả. Hãy đóng nhóm và mở lại để thử lại.",
            "result-tournament-group__body"
        );
    };

    // KetQua/Add: cascade dropdowns and opponent suggestion list
    const initScoreAddHelpers = () => {
        const tournamentSelect = document.getElementById("TournamentId");
        const matchSelect = document.getElementById("MatchId");
        const participantSelect = document.getElementById("ParticipantId");

        if (tournamentSelect && matchSelect && participantSelect && window.jQuery) {
            window.jQuery(tournamentSelect).on("change", function () {
                const tid = window.jQuery(this).val();
                window.jQuery(matchSelect).load(
                    "/Admin/KetQua/GetMatchesByTournament?tournamentId=" + encodeURIComponent(tid ?? ""),
                    () => {
                        if (matchSelect.options.length === 0) {
                            matchSelect.add(new Option("-- Giải đấu này chưa có trận đấu --", ""));
                        }
                    }
                );
                window.jQuery(participantSelect).load(
                    "/Admin/KetQua/GetParticipantsByTournament?tournamentId=" + encodeURIComponent(tid ?? ""),
                    () => {
                        if (participantSelect.options.length === 0) {
                            participantSelect.add(new Option("-- Chưa có người tham gia --", ""));
                        }
                    }
                );
            });
        }

        const firstId = document.getElementById("firstParticipantId")?.value;
        const matchId = document.getElementById("matchId")?.value;
        const box = document.getElementById("suggestBox");
        const list = document.getElementById("suggestList");
        const hint = document.getElementById("suggestHint");

        if (!firstId || !matchId || !box || !list || !hint) return;

        const escapeText = typeof window.escapeHtml === "function"
            ? window.escapeHtml
            : (v) => String(v ?? "").replace(/[&<>"'`=/]/g, (c) => `&#${c.charCodeAt(0)};`);

        (async () => {
            try {
                const url = `/Admin/KetQua/SuggestSecondParticipant?matchId=${encodeURIComponent(matchId)}&firstParticipantId=${encodeURIComponent(firstId)}&take=8`;
                const res = await fetch(url);

                if (!res.ok) throw new Error("Không tải được gợi ý đối thủ");
                const data = await res.json();

                if (!Array.isArray(data) || data.length === 0) {
                    hint.textContent = "Không có đối thủ phù hợp (hoặc giải chỉ có 1 người).";
                    box.hidden = false;
                    return;
                }

                list.innerHTML = data.map((x) => {
                    const weight = x.canNang ?? "—";
                    const height = x.chieuCao ?? "—";
                    const age = x.tuoi ?? "—";
                    const score = Number(x.matchScore ?? 0).toFixed(2);
                    const club = x.club ? ` (${escapeText(x.club)})` : "";
                    return `
                        <button type="button" class="list-group-item list-group-item-action"
                                data-id="${escapeText(x.participantId)}">
                            <div class="admin-suggest-item__top">
                                <div class="admin-suggest-item__name">${escapeText(x.fullName)}${club}</div>
                                <span class="admin-suggest-item__score">Độ phù hợp: ${escapeText(score)}</span>
                            </div>
                            <div class="admin-suggest-item__meta">
                                Elo: ${escapeText(x.rating)} · Cân nặng: ${escapeText(weight)} kg · Chiều cao: ${escapeText(height)} cm · Tuổi: ${escapeText(age)}
                            </div>
                            <div class="admin-suggest-item__reason">${escapeText(x.reason)}</div>
                        </button>
                    `;
                }).join("");

                hint.textContent = "Nhấn vào một vận động viên để tự động chọn vào biểu mẫu.";
                box.hidden = false;

                list.querySelectorAll("button[data-id]").forEach((btn) => {
                    btn.addEventListener("click", () => {
                        const pid = btn.getAttribute("data-id");
                        const select = document.querySelector("select[name='ParticipantId'], #ParticipantId");
                        list.querySelectorAll("button[data-id]").forEach((b) => b.classList.remove("is-selected"));
                        btn.classList.add("is-selected");
                        if (select && pid !== null) {
                            select.value = pid;
                            select.dispatchEvent(new Event("change", { bubbles: true }));
                        }
                    });
                });
            } catch {
                hint.textContent = "Có lỗi khi tải gợi ý.";
                box.hidden = false;
            }
        })();
    };

    // Bracket/Index: auto-calculate weight range from selected participants
    const initBracketWeightRange = () => {
        const participantInputs = document.querySelectorAll('input[name="Request.ParticipantIds"]');
        const weightInput = document.getElementById("Request_Hangcan");
        if (!weightInput || participantInputs.length === 0) return;

        const formatWeight = (value) => Number(value).toLocaleString("vi-VN", { maximumFractionDigits: 1 });
        const updateWeight = () => {
            const selected = Array.from(participantInputs).filter((input) => input.checked);
            const weights = selected.map((input) => Number.parseFloat(input.dataset.weight ?? ""));
            if (selected.length === 0) {
                weightInput.value = "";
                return;
            }
            if (weights.some((weight) => !Number.isFinite(weight) || weight <= 0)) {
                weightInput.value = "Thiếu dữ liệu cân nặng";
                return;
            }
            const min = Math.min(...weights);
            const max = Math.max(...weights);
            weightInput.value = Math.abs(max - min) < 0.01
                ? `${formatWeight(min)} kg`
                : `${formatWeight(min)}–${formatWeight(max)} kg`;
        };

        participantInputs.forEach((input) => input.addEventListener("change", updateWeight));
        updateWeight();
    };

    document.addEventListener("DOMContentLoaded", () => {
        initValidation();
        initDateRangeValidation();
        initImagePreview();
        initLazyAccordions();
        initScoreAddHelpers();
        initBracketWeightRange();
    });
})();
