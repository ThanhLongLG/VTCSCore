// Bảng điểm cho khán giả: nhận điểm qua SignalR và tự đếm đồng hồ giữa hai lần cập nhật.
(() => {
    const labels = { waiting: 'Chưa bắt đầu', live: 'Đang đấu', finished: 'Kết thúc' };
    const boards = new Map([...document.querySelectorAll('[data-live-match]')].map(el => [el.dataset.liveMatch, el]));
    const offline = document.querySelector('[data-live-offline]');
    const deadlines = new Map();

    document.querySelector('[data-live-fullscreen]')?.addEventListener('click', () => {
        if (document.fullscreenElement) document.exitFullscreen();
        else document.documentElement.requestFullscreen();
    });
    if (!boards.size) return;

    const part = (board, name) => board.querySelector(`[data-live="${name}"]`);

    function setClock(board, seconds) {
        const text = [Math.floor(seconds / 60), seconds % 60].map(n => String(n).padStart(2, '0')).join(':');
        const clock = part(board, 'clock');
        if (clock.textContent !== text) clock.textContent = text;
    }

    function render(score) {
        const board = score && boards.get(score.matchId);
        if (!board) return;

        board.dataset.state = score.finished ? 'finished' : 'live';
        board.dataset.winner = score.winner ?? '';
        part(board, 'state').textContent = labels[board.dataset.state];
        for (const name of ['blueScore', 'redScore', 'blueCautions', 'redCautions']) {
            const element = part(board, name);
            if (element.textContent === String(score[name])) continue;
            element.textContent = score[name];
            element.classList.remove('is-changed');
            void element.offsetWidth; // chạy lại hiệu ứng khi điểm đổi liên tiếp
            element.classList.add('is-changed');
        }

        setClock(board, score.remainingSeconds);
        if (score.timerRunning) deadlines.set(board, Date.now() + score.remainingSeconds * 1000);
        else deadlines.delete(board);
    }

    setInterval(() => {
        for (const [board, deadline] of deadlines) {
            setClock(board, Math.max(0, Math.ceil((deadline - Date.now()) / 1000)));
        }
    }, 200);

    const connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/live-score')
        .withAutomaticReconnect({ nextRetryDelayInMilliseconds: c => Math.min(1000 * 2 ** c.previousRetryCount, 10000) })
        .configureLogging(signalR.LogLevel.None)
        .build();
    const watchAll = document.querySelector('[data-live-all]') !== null;

    async function watch() {
        const scores = watchAll
            ? await connection.invoke('WatchAll')
            : [await connection.invoke('Watch', boards.keys().next().value)];
        scores.forEach(render);
        offline.hidden = true;
    }

    async function start() {
        try {
            await connection.start();
            await watch();
        } catch {
            offline.hidden = false;
            if (connection.state === signalR.HubConnectionState.Connected) await connection.stop();
            setTimeout(start, 3000);
        }
    }

    connection.on('score', render);
    connection.onreconnecting(() => { offline.hidden = false; });
    connection.onreconnected(() => watch().catch(() => { offline.hidden = false; }));
    start();
})();
