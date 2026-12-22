// Trang chấm điểm: gửi điểm và đồng hồ cho khán giả sau mỗi thay đổi, khôi phục điểm khi tải lại trang.
// Dùng các biến chung timeRemaining, timerInterval (Chamdiem.js) và cautionState (Hamxuly4.js).
(() => {
    const status = document.getElementById('live-status');
    let matchId = null;
    let changed = false;
    let lastError = null;
    const connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/live-score')
        .withAutomaticReconnect({ nextRetryDelayInMilliseconds: c => Math.min(1000 * 2 ** c.previousRetryCount, 10000) })
        .configureLogging(signalR.LogLevel.None)
        .build();

    const score = side => document.getElementById(`${side}-score`);

    function showStatus(online) {
        status.hidden = false;
        status.href = `/Live/Board/${encodeURIComponent(matchId)}`;
        status.classList.toggle('is-offline', !online);
        status.querySelector('span').textContent = online
            ? 'Khán giả đang xem trực tiếp được'
            : 'Mất kết nối trực tiếp, vẫn chấm điểm bình thường';
    }

    async function publish() {
        if (!matchId) return;
        changed = true;
        // Khi mất kết nối, điểm mới nhất được gửi lại sau khi nối lại.
        if (connection.state !== signalR.HubConnectionState.Connected) return;
        try {
            await connection.invoke('Publish', {
                matchId,
                blueScore: parseInt(score('blue').textContent) || 0,
                redScore: parseInt(score('red').textContent) || 0,
                blueCautions: cautionState.blue,
                redCautions: cautionState.red,
                remainingSeconds: timeRemaining,
                timerRunning: timerInterval !== null
            });
            lastError = null;
        } catch (error) {
            const message = error.message.split('HubException: ')[1];
            if (message && message !== lastError) uiNotify(message, 'warning');
            lastError = message ?? lastError;
        }
    }

    function restore(saved) {
        if (changed || !saved || saved.finished) return;
        score('blue').textContent = saved.blueScore;
        score('red').textContent = saved.redScore;
        cautionState.blue = saved.blueCautions;
        cautionState.red = saved.redCautions;
        timeRemaining = saved.remainingSeconds;
        updateTimerDisplay();
        if (saved.timerRunning) startTimer();
        uiNotify('Đã khôi phục điểm đang chấm của trận này.', 'info');
    }

    async function connect() {
        try {
            await connection.start();
            restore(await connection.invoke('Watch', matchId));
            if (changed) await publish();
            showStatus(true);
        } catch {
            if (!matchId) return;
            showStatus(false);
            if (connection.state === signalR.HubConnectionState.Connected) await connection.stop();
            setTimeout(connect, 3000);
        }
    }

    connection.onreconnecting(() => { if (matchId) showStatus(false); });
    connection.onreconnected(async () => {
        if (changed) await publish();
        showStatus(true);
    });

    window.liveScore = {
        start(id) {
            matchId = id;
            return connect();
        },
        publish,
        // Gọi sau khi đã lưu kết quả: máy chủ tự gửi kết quả cuối cho khán giả.
        stop() {
            matchId = null;
            return connection.stop();
        }
    };
})();
