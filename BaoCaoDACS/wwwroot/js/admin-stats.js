(() => {
    "use strict";

    const ENDPOINT = "/Admin/ThongKe/SoNguoiThamGiaTheoThang";

    const canvas = document.getElementById("barChart");
    const loadingEl = document.getElementById("statsLoading");
    const errorEl = document.getElementById("statsError");
    const errorTextEl = document.getElementById("statsErrorText");
    const retryBtn = document.getElementById("statsRetryBtn");
    const emptyEl = document.getElementById("statsEmpty");
    const chartWrapEl = document.getElementById("statsChartWrap");
    const tableSectionEl = document.getElementById("statsTableSection");
    const tableBodyEl = document.getElementById("statsTableBody");
    const tableFootEl = document.getElementById("statsTableFoot");
    const summaryEl = document.getElementById("statsSummary");

    if (!canvas) {
        return;
    }

    let chartInstance = null;

    const readThemeTokens = () => {
        const styles = getComputedStyle(document.documentElement);
        const token = (name, fallback) => styles.getPropertyValue(name).trim() || fallback;

        return {
            primary: token("--ui-primary", "steelblue"),
            primaryHover: token("--ui-primary-hover", "darkslategray"),
            border: token("--ui-border", "lightgray"),
            muted: token("--ui-muted", "dimgray"),
            text: token("--ui-text", "black"),
            surface: token("--ui-surface", "white"),
            fontFamily: token("--ui-font-sans", "system-ui, sans-serif")
        };
    };

    const formatMonthLabel = (raw) => {
        const value = String(raw ?? "").trim();
        const match = /^(\d{4})-(\d{2})$/.exec(value);
        return match ? `${match[2]}/${match[1]}` : value;
    };

    const formatInteger = (value) => Number(value || 0).toLocaleString("vi-VN");

    const setState = (state) => {
        if (loadingEl) loadingEl.hidden = state !== "loading";
        if (errorEl) errorEl.hidden = state !== "error";
        if (emptyEl) emptyEl.hidden = state !== "empty";
        if (chartWrapEl) chartWrapEl.hidden = state !== "ready";
        if (tableSectionEl) tableSectionEl.hidden = state !== "ready";
    };

    // Custom bar renderer for Chart.js v2.9.4 to draw rounded top corners without mutating global prototypes.
    function drawRoundedTopBar() {
        const ctx = this._chart.ctx;
        const vm = this._view;
        if (!vm || vm.skip) {
            return;
        }

        const halfWidth = vm.width / 2;
        const left = vm.x - halfWidth;
        const right = vm.x + halfWidth;
        const top = Math.min(vm.y, vm.base);
        const bottom = Math.max(vm.y, vm.base);
        const width = right - left;
        const height = bottom - top;

        if (width <= 0 || height <= 0) {
            return;
        }

        const radius = Math.min(6, width / 2, height);

        ctx.save();
        ctx.beginPath();
        ctx.fillStyle = vm.backgroundColor;
        ctx.moveTo(left, bottom);
        ctx.lineTo(left, top + radius);
        ctx.quadraticCurveTo(left, top, left + radius, top);
        ctx.lineTo(right - radius, top);
        ctx.quadraticCurveTo(right, top, right, top + radius);
        ctx.lineTo(right, bottom);
        ctx.closePath();
        ctx.fill();
        ctx.restore();
    }

    const roundedBarPlugin = {
        beforeDatasetsDraw(chart) {
            const meta = chart.getDatasetMeta(0);
            if (!meta || !Array.isArray(meta.data)) {
                return;
            }
            meta.data.forEach((bar) => {
                bar.draw = drawRoundedTopBar;
            });
        }
    };

    const renderTable = (rows) => {
        if (!tableBodyEl || !tableFootEl) {
            return;
        }

        tableBodyEl.replaceChildren();
        tableFootEl.replaceChildren();

        const total = rows.reduce((sum, item) => sum + item.count, 0);

        rows.forEach((item) => {
            const tr = document.createElement("tr");

            const monthCell = document.createElement("th");
            monthCell.scope = "row";
            monthCell.textContent = item.label;

            const countCell = document.createElement("td");
            countCell.className = "ui-num";
            countCell.textContent = formatInteger(item.count);

            const shareCell = document.createElement("td");
            shareCell.className = "ui-num";
            const share = total > 0 ? ((item.count / total) * 100).toFixed(1) : "0.0";
            shareCell.textContent = `${share}%`;

            tr.append(monthCell, countCell, shareCell);
            tableBodyEl.appendChild(tr);
        });

        const footRow = document.createElement("tr");

        const totalLabel = document.createElement("th");
        totalLabel.scope = "row";
        totalLabel.textContent = "Tổng cộng";

        const totalCount = document.createElement("td");
        totalCount.className = "ui-num";
        totalCount.textContent = formatInteger(total);

        const totalShare = document.createElement("td");
        totalShare.className = "ui-num";
        totalShare.textContent = total > 0 ? "100%" : "0%";

        footRow.append(totalLabel, totalCount, totalShare);
        tableFootEl.appendChild(footRow);

        if (summaryEl) {
            summaryEl.textContent = `${rows.length} tháng · Tổng ${formatInteger(total)} lượt tham gia`;
        }
    };

    const buildChartOptions = (tokens) => {
        const reducedMotion = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;

        return {
            responsive: true,
            maintainAspectRatio: false,
            animation: {
                duration: reducedMotion ? 0 : 250
            },
            legend: {
                display: false
            },
            tooltips: {
                backgroundColor: tokens.surface,
                titleFontColor: tokens.text,
                titleFontFamily: tokens.fontFamily,
                titleFontSize: 12,
                bodyFontColor: tokens.text,
                bodyFontFamily: tokens.fontFamily,
                bodyFontSize: 12,
                borderColor: tokens.border,
                borderWidth: 1,
                displayColors: false,
                xPadding: 10,
                yPadding: 8,
                cornerRadius: 8,
                callbacks: {
                    title(items) {
                        return items.length ? `Tháng ${items[0].label}` : "";
                    },
                    label(item) {
                        return `Số người tham gia: ${formatInteger(item.yLabel)}`;
                    }
                }
            },
            scales: {
                xAxes: [{
                    barPercentage: 0.55,
                    categoryPercentage: 0.72,
                    maxBarThickness: 36,
                    gridLines: {
                        display: false,
                        drawBorder: true,
                        color: tokens.border
                    },
                    scaleLabel: {
                        display: true,
                        labelString: "Tháng",
                        fontColor: tokens.text,
                        fontFamily: tokens.fontFamily,
                        fontSize: 12,
                        fontStyle: "600",
                        padding: 8
                    },
                    ticks: {
                        fontColor: tokens.muted,
                        fontFamily: tokens.fontFamily,
                        fontSize: 12
                    }
                }],
                yAxes: [{
                    gridLines: {
                        color: tokens.border,
                        zeroLineColor: tokens.border,
                        drawBorder: false
                    },
                    scaleLabel: {
                        display: true,
                        labelString: "Số người tham gia",
                        fontColor: tokens.text,
                        fontFamily: tokens.fontFamily,
                        fontSize: 12,
                        fontStyle: "600",
                        padding: 8
                    },
                    ticks: {
                        beginAtZero: true,
                        precision: 0,
                        fontColor: tokens.muted,
                        fontFamily: tokens.fontFamily,
                        fontSize: 12,
                        callback(value) {
                            return Number.isInteger(value) ? formatInteger(value) : "";
                        }
                    }
                }]
            }
        };
    };

    const applyThemeToChart = () => {
        if (!chartInstance) {
            return;
        }

        const tokens = readThemeTokens();
        const dataset = chartInstance.data.datasets[0];
        if (dataset) {
            dataset.backgroundColor = tokens.primary;
            dataset.hoverBackgroundColor = tokens.primaryHover;
            dataset.borderColor = tokens.primary;
        }

        const xAxis = chartInstance.options.scales.xAxes[0];
        if (xAxis) {
            xAxis.gridLines.color = tokens.border;
            xAxis.scaleLabel.fontColor = tokens.text;
            xAxis.scaleLabel.fontFamily = tokens.fontFamily;
            xAxis.ticks.fontColor = tokens.muted;
            xAxis.ticks.fontFamily = tokens.fontFamily;
        }

        const yAxis = chartInstance.options.scales.yAxes[0];
        if (yAxis) {
            yAxis.gridLines.color = tokens.border;
            yAxis.gridLines.zeroLineColor = tokens.border;
            yAxis.scaleLabel.fontColor = tokens.text;
            yAxis.scaleLabel.fontFamily = tokens.fontFamily;
            yAxis.ticks.fontColor = tokens.muted;
            yAxis.ticks.fontFamily = tokens.fontFamily;
        }

        const tooltips = chartInstance.options.tooltips;
        if (tooltips) {
            tooltips.backgroundColor = tokens.surface;
            tooltips.titleFontColor = tokens.text;
            tooltips.bodyFontColor = tokens.text;
            tooltips.borderColor = tokens.border;
        }

        chartInstance.update(0);
    };

    const renderChart = (rows) => {
        const ctx = canvas.getContext("2d");
        if (!ctx || typeof window.Chart !== "function") {
            throw new Error("Không thể khởi tạo thư viện biểu đồ.");
        }

        const tokens = readThemeTokens();

        if (chartInstance) {
            chartInstance.destroy();
            chartInstance = null;
        }

        chartInstance = new window.Chart(ctx, {
            type: "bar",
            plugins: [roundedBarPlugin],
            data: {
                labels: rows.map((item) => item.label),
                datasets: [{
                    label: "Số người tham gia",
                    data: rows.map((item) => item.count),
                    backgroundColor: tokens.primary,
                    hoverBackgroundColor: tokens.primaryHover,
                    borderColor: tokens.primary,
                    borderWidth: 0
                }]
            },
            options: buildChartOptions(tokens)
        });
    };

    const loadStats = async () => {
        setState("loading");
        if (summaryEl) {
            summaryEl.textContent = "";
        }

        try {
            const response = await fetch(ENDPOINT, {
                headers: { Accept: "application/json" }
            });

            if (!response.ok) {
                throw new Error(`Máy chủ phản hồi mã lỗi ${response.status}.`);
            }

            const payload = await response.json();
            const rows = Array.isArray(payload)
                ? payload.map((item) => ({
                    rawMonth: item.thang ?? item.Thang ?? "",
                    label: formatMonthLabel(item.thang ?? item.Thang ?? ""),
                    count: Number(item.soNguoi ?? item.SoNguoi ?? 0)
                }))
                : [];

            if (rows.length === 0) {
                if (chartInstance) {
                    chartInstance.destroy();
                    chartInstance = null;
                }
                setState("empty");
                return;
            }

            setState("ready");
            renderTable(rows);
            renderChart(rows);
        } catch (error) {
            if (errorTextEl) {
                errorTextEl.textContent = "Không thể tải dữ liệu thống kê. Vui lòng thử lại.";
            }
            setState("error");
        }
    };

    const observer = new MutationObserver((mutations) => {
        if (mutations.some((m) => m.type === "attributes" && m.attributeName === "data-theme")) {
            window.requestAnimationFrame(applyThemeToChart);
        }
    });

    observer.observe(document.documentElement, {
        attributes: true,
        attributeFilter: ["data-theme"]
    });

    if (retryBtn) {
        retryBtn.addEventListener("click", loadStats);
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", loadStats, { once: true });
    } else {
        loadStats();
    }
})();
