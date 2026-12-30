// Cập nhật sơ đồ thi đấu, lịch giờ và bảng xếp hạng theo thời gian thực qua SignalR.
(() => {
    const root = document.querySelector('[data-tournament-live]');
    const contents = root ? [...root.querySelectorAll('[data-tournament-content]')] : [];
    const notice = root?.querySelector('[data-tournament-notice]');
    const tournamentId = Number(root?.dataset.tournamentLive);
    if (!root || contents.length === 0 || !Number.isInteger(tournamentId) || typeof signalR === 'undefined') return;

    let timer = null;
    let refreshing = false;
    let dirty = false;
    let maxMoved = 0;
    let showNotice = false;

    function scheduleRefresh(moved, withNotice, jitter) {
        dirty = true;
        if (withNotice) {
            showNotice = true;
            if (moved > maxMoved) maxMoved = moved;
        }
        if (refreshing || timer !== null) return;
        const delay = jitter ? Math.floor(Math.random() * 1500) : 0;
        timer = setTimeout(runRefresh, delay);
    }

    async function runRefresh() {
        timer = null;
        if (!dirty || refreshing) return;
        const moved = maxMoved;
        const shouldNotify = showNotice;
        dirty = false;
        maxMoved = 0;
        showNotice = false;
        refreshing = true;

        try {
            const response = await fetch(window.location.href, {
                headers: { 'X-Requested-With': 'fetch' },
                cache: 'no-store'
            });
            if (response.ok) {
                const html = await response.text();
                const doc = new DOMParser().parseFromString(html, 'text/html');
                // Chỉ thay nội dung bên trong từng tab nên tab đang mở không bị đổi.
                const updates = contents
                    .map(content => [content, doc.querySelector(`[data-tournament-content="${content.dataset.tournamentContent}"]`)])
                    .filter(([, next]) => next);
                if (updates.length > 0) {
                    const scrollPositions = [...root.querySelectorAll('.vct-bracket')].map(el => el.scrollLeft);
                    updates.forEach(([content, next]) => content.replaceChildren(...next.childNodes));
                    root.querySelectorAll('.vct-bracket').forEach((el, index) => {
                        if (index < scrollPositions.length) el.scrollLeft = scrollPositions[index];
                    });
                    if (shouldNotify && notice) {
                        notice.textContent = moved > 0
                            ? `Lịch vừa cập nhật: ${moved} trận dời giờ.`
                            : 'Kết quả vừa được cập nhật.';
                        notice.hidden = false;
                    }
                }
            }
        } catch {
            // Giữ nguyên trang hiện tại nếu tải lại thất bại.
        } finally {
            refreshing = false;
            if (dirty && timer === null) {
                timer = setTimeout(runRefresh, Math.floor(Math.random() * 1500));
            }
        }
    }

    const connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/live-score')
        .withAutomaticReconnect({ nextRetryDelayInMilliseconds: c => Math.min(1000 * 2 ** c.previousRetryCount, 10000) })
        .configureLogging(signalR.LogLevel.None)
        .build();

    async function watch() {
        await connection.invoke('WatchTournament', tournamentId);
    }

    async function start() {
        try {
            await connection.start();
            await watch();
        } catch {
            if (connection.state === signalR.HubConnectionState.Connected) await connection.stop();
            setTimeout(start, 3000);
        }
    }

    connection.on('tournament', payload => {
        const moved = Number(payload?.moved) || 0;
        scheduleRefresh(moved, true, true);
    });
    connection.onreconnected(() => {
        watch().then(() => scheduleRefresh(0, false, false)).catch(() => {});
    });
    start();
})();
