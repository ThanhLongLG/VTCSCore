(() => {
    "use strict";

    const safeEscape = (value) => {
        if (typeof window.escapeHtml === "function") {
            return window.escapeHtml(value);
        }
        return String(value ?? "").replace(/[&<>"'`=/]/g, (ch) => `&#${ch.charCodeAt(0)};`);
    };

    // Progressive scroll reveal (skipped under prefers-reduced-motion; content stays visible without JS)
    const initReveal = () => {
        const reducedMotion = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
        if (reducedMotion || !("IntersectionObserver" in window)) {
            return;
        }

        const sections = Array.from(document.querySelectorAll(".ui-reveal"));
        if (sections.length === 0) {
            return;
        }

        document.documentElement.classList.add("js-motion");

        const observer = new IntersectionObserver((entries, obs) => {
            entries.forEach((entry) => {
                if (!entry.isIntersecting) {
                    return;
                }
                entry.target.classList.add("is-visible");
                obs.unobserve(entry.target);
            });
        }, {
            threshold: 0.08,
            rootMargin: "0px 0px -32px 0px"
        });

        sections.forEach((section) => observer.observe(section));
    };

    // Tournament countdown updater (runs every minute)
    const formatCountdown = (status, targetMs, nowMs) => {
        const diffMs = targetMs - nowMs;
        const isUpcoming = status === "Upcoming";
        const isOngoing = status === "Ongoing";
        if (!isUpcoming && !isOngoing) {
            return "";
        }

        if (diffMs <= 0) {
            return isUpcoming ? "Sắp bắt đầu" : "Sắp kết thúc";
        }

        const totalMinutes = Math.floor(diffMs / 60000);
        const days = Math.floor(totalMinutes / 1440);
        const hours = Math.floor((totalMinutes % 1440) / 60);
        const minutes = totalMinutes % 60;
        const prefix = isUpcoming ? "Còn" : "Kết thúc sau";

        if (days >= 1) {
            return hours > 0 ? `${prefix} ${days} ngày ${hours} giờ` : `${prefix} ${days} ngày`;
        }
        if (hours >= 1) {
            return minutes > 0 ? `${prefix} ${hours} giờ ${minutes} phút` : `${prefix} ${hours} giờ`;
        }
        return `${prefix} ${Math.max(1, minutes)} phút`;
    };

    const initCountdowns = () => {
        const items = Array.from(document.querySelectorAll("[data-countdown-target][data-countdown-status]"));
        if (items.length === 0) {
            return;
        }

        const updateAll = () => {
            const nowMs = Date.now();
            items.forEach((el) => {
                const targetIso = el.getAttribute("data-countdown-target");
                const status = el.getAttribute("data-countdown-status") || "";
                const targetMs = targetIso ? Date.parse(targetIso) : Number.NaN;
                if (Number.isNaN(targetMs)) {
                    return;
                }

                const text = formatCountdown(status, targetMs, nowMs);
                const textNode = el.querySelector("[data-countdown-text]") || el;
                if (text) {
                    textNode.textContent = text;
                }
            });
        };

        updateAll();
        window.setInterval(updateAll, 60000);
    };

    // Registration modal with focus trap, Escape/backdrop close, and PostParticipant submission
    const initRegistrationModal = () => {
        const modal = document.getElementById("register-tournament-modal");
        const dialog = modal?.querySelector("[role='dialog']");
        const form = document.getElementById("registrationForm");
        if (!modal || !dialog || !form) {
            return;
        }

        const nameInput = document.getElementById("register-name");
        const phoneInput = document.getElementById("register-phone");
        const clubInput = document.getElementById("register-club");
        const subtitleEl = modal.querySelector("[data-register-tournament-name]");
        const submitBtn = document.getElementById("register-submit");

        const focusableSelector = [
            "a[href]",
            "button:not([disabled])",
            "input:not([disabled]):not([type='hidden'])",
            "select:not([disabled])",
            "textarea:not([disabled])",
            "[tabindex]:not([tabindex='-1'])"
        ].join(", ");

        let previousFocus = null;
        let isSubmitting = false;

        const getFocusable = () =>
            Array.from(dialog.querySelectorAll(focusableSelector))
                .filter((el) => el instanceof HTMLElement && el.offsetParent !== null);

        const openModal = (tournamentId, tournamentName, trigger) => {
            previousFocus = trigger instanceof HTMLElement
                ? trigger
                : (document.activeElement instanceof HTMLElement ? document.activeElement : null);

            modal.dataset.tournamentId = String(tournamentId || "");
            if (subtitleEl) {
                subtitleEl.textContent = tournamentName
                    ? `Giải đấu: ${tournamentName}`
                    : "Điền thông tin bên dưới để tham gia giải đấu.";
            }

            modal.hidden = false;
            document.body.classList.add("modal-open");

            window.requestAnimationFrame(() => {
                (nameInput || dialog).focus();
            });
        };

        const closeModal = () => {
            if (modal.hidden) {
                return;
            }
            modal.hidden = true;
            document.body.classList.remove("modal-open");

            if (previousFocus instanceof HTMLElement && previousFocus.isConnected) {
                previousFocus.focus();
            }
            previousFocus = null;
        };

        document.querySelectorAll("[data-register-open]").forEach((button) => {
            button.addEventListener("click", (event) => {
                event.preventDefault();
                openModal(
                    button.getAttribute("data-tournament-id"),
                    button.getAttribute("data-tournament-name"),
                    button
                );
            });
        });

        modal.querySelectorAll("[data-register-close]").forEach((button) => {
            button.addEventListener("click", closeModal);
        });

        modal.addEventListener("click", (event) => {
            if (event.target === modal) {
                closeModal();
            }
        });

        document.addEventListener("keydown", (event) => {
            if (modal.hidden) {
                return;
            }

            if (event.key === "Escape") {
                event.preventDefault();
                closeModal();
                return;
            }

            if (event.key === "Tab") {
                const focusable = getFocusable();
                if (focusable.length === 0) {
                    event.preventDefault();
                    dialog.focus();
                    return;
                }

                const first = focusable[0];
                const last = focusable[focusable.length - 1];
                const active = document.activeElement;

                if (event.shiftKey) {
                    if (active === first || !dialog.contains(active)) {
                        event.preventDefault();
                        last.focus();
                    }
                } else if (active === last || !dialog.contains(active)) {
                    event.preventDefault();
                    first.focus();
                }
            }
        });

        form.addEventListener("submit", async (event) => {
            event.preventDefault();
            if (isSubmitting) {
                return;
            }

            const tournamentId = Number.parseInt(modal.dataset.tournamentId || "", 10);
            const fullName = (nameInput?.value || "").trim();
            const phone = (phoneInput?.value || "").trim();
            const club = (clubInput?.value || "").trim();

            if (!fullName || !Number.isInteger(tournamentId) || tournamentId <= 0) {
                if (window.Swal) {
                    Swal.fire("Lỗi", "Vui lòng nhập họ tên và chọn giải.", "warning");
                }
                nameInput?.focus();
                return;
            }

            if (!phone) {
                if (window.Swal) {
                    Swal.fire("Lỗi", "Vui lòng nhập số điện thoại.", "warning");
                }
                phoneInput?.focus();
                return;
            }

            const formData = {
                ParticipantID: `PART-${Date.now()}-${Math.floor(Math.random() * 1000)}`,
                FullName: fullName,
                Club: club || "Không có",
                sdt: phone,
                TournamentID: tournamentId,
                Score: 0
            };

            isSubmitting = true;
            if (submitBtn) {
                submitBtn.disabled = true;
            }

            try {
                const tokenInput = document.querySelector("input[name='__RequestVerificationToken']");
                const headers = { "Content-Type": "application/json" };
                if (tokenInput) {
                    headers["RequestVerificationToken"] = tokenInput.value;
                }

                const resp = await fetch("/Home/PostParticipant", {
                    method: "POST",
                    headers,
                    credentials: "same-origin",
                    body: JSON.stringify(formData)
                });

                const text = await resp.text();
                let payload = null;
                try {
                    payload = text ? JSON.parse(text) : null;
                } catch {
                    payload = text;
                }

                if (!resp.ok) {
                    let msg = "Đã có lỗi xảy ra.";
                    if (payload) {
                        if (typeof payload === "string") {
                            msg = payload;
                        } else if (payload.message) {
                            msg = payload.message;
                        } else if (payload.Message) {
                            msg = payload.Message;
                        } else {
                            msg = JSON.stringify(payload);
                        }
                    } else {
                        msg = `HTTP ${resp.status}`;
                    }

                    if (window.Swal) {
                        Swal.fire({
                            title: "Đăng ký thất bại",
                            html: `<pre class="home-swal-pre">${safeEscape(msg)}</pre>`,
                            icon: "error"
                        });
                    }
                    return;
                }

                closeModal();
                form.reset();

                if (window.Swal) {
                    await Swal.fire({
                        title: "Thành công!",
                        text: "Đăng ký thành công!",
                        icon: "success",
                        confirmButtonText: "OK"
                    });
                }
            } catch (err) {
                if (window.Swal) {
                    Swal.fire(
                        "Lỗi hệ thống",
                        safeEscape(err?.message || "Không thể kết nối tới server"),
                        "error"
                    );
                }
            } finally {
                isSubmitting = false;
                if (submitBtn) {
                    submitBtn.disabled = false;
                }
            }
        });
    };

    initReveal();
    initCountdowns();
    initRegistrationModal();
})();
