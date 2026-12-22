const today = new Date();
const formattedDate = today.toLocaleDateString('vi-VN');


// Hàm tạo thẻ section từ 1 trận đấu
function createMatchHtml(match) {
    return `
      <section class="match-info tab-match-info active" id="match-info-${escapeHtml(match.matchId)}">
          <div class="match-header">
              <h2 class="match-title">Trận đấu: Võ thuật - Hạng cân ${escapeHtml(match.hangcan ?? 'N/A')}</h2>
              <span class="match-id">Mã trận: ${escapeHtml(match.matchId)}</span>
          </div>
          <div class="match-details">
              <div class="match-detail">
                  <span class="detail-label">Giải đấu</span>
                  <span class="detail-value" id="match-tournament-value">${escapeHtml(match.tournament || '—')}</span>
              </div>
              <div class="match-detail">
                  <span class="detail-label">Vòng đấu</span>
                  <span class="detail-value">${escapeHtml(match.vongdau)}</span>
              </div>
              <div class="match-detail">
                  <span class="detail-label">Hạng cân</span>
                  <span class="detail-value">${escapeHtml(match.hangcan ?? 'N/A')}</span>
              </div>
              <div class="match-detail">
                  <span class="detail-label">Sân đấu</span>
                  <span class="detail-value">${escapeHtml(match.sanDau)}</span>
              </div>
              <div class="match-detail">
                  <span class="detail-label">Thời gian</span>
                  <span class="detail-value">${escapeHtml(match.date)}</span>
              </div>
              <div class="match-detail">
                  <span class="detail-label">Ngày chấm</span>
                  <span class="detail-value">${formattedDate}</span>
              </div>
              <div class="match-detail">
                  <span class="detail-label">Trọng tài chính</span>
                  <span class="detail-value">${escapeHtml(match.trongtai)}</span>
              </div>
          </div>
      </section>
      `;

}

// Gọi API khi trang tải xong
document.addEventListener("DOMContentLoaded", function () {
    // Lấy matchId từ URL
    const urlParams = new URLSearchParams(window.location.search);
    const matchId = urlParams.get('matchId');

    // Kiểm tra nếu không có matchId
    if (!matchId) {
        Swal.fire({
            icon: 'error',
            title: 'Lỗi',
            text: 'Không tìm thấy mã trận đấu',
            confirmButtonText: 'Quay lại'
        }).then(() => {
            window.location.href = '/Home/Index'; // Điều hướng về trang chủ
        });
        return;
    }

    // Gọi API với matchId cụ thể
    fetch(`/ChamDiem/GetMatch?matchId=${encodeURIComponent(matchId)}`)
        .then(response => {
            if (!response.ok) {
                throw new Error('Không thể tải thông tin trận đấu');
            }
            return response.json();
        })
        .then(match => {
            if (!match) {
                throw new Error('Không tìm thấy thông tin trận đấu');
            }

            const container = document.getElementById("match-container");

            // Xóa nội dung cũ (nếu có)
            container.innerHTML = '';

            // Render thẻ HTML cho trận đấu
            const html = createMatchHtml(match);
            container.innerHTML = html;

            // Có thể thêm các xử lý khác sau khi render
            console.log("Thông tin trận đấu đầy đủ:", match);

            setupMatchUI(match);
            fetchMatchParticipants(match);

        })
        .catch(error => {
            console.error("Lỗi khi tải thông tin trận đấu:", error);
            Swal.fire({
                icon: 'error',
                title: 'Lỗi',
                text: error.message,
                confirmButtonText: 'Đóng'
            });
        });
});
// Máy chủ không phân biệt hoa thường ("Đối kháng" và "Đối Kháng" là một), trang này cũng vậy.
function competitionType(match) {
    return (match.loaiHinhThiDau?.name ?? '').trim().toLowerCase();
}

function setupMatchUI(match) {
    // Lấy các tab
    const tabs = document.querySelectorAll('.scoring-tabs .tab');
    const tabContents = document.querySelectorAll('.tab-content');

    // Mặc định vô hiệu hóa tất cả các tab
    tabs.forEach(tab => {
        tab.classList.remove('active');
        tab.classList.add('disabled');
        tab.setAttribute('aria-selected', 'false');
        tab.setAttribute('aria-disabled', 'true');
        tab.setAttribute('tabindex', '-1');
    });

    // Ẩn tất cả nội dung tab
    tabContents.forEach(content => {
        content.classList.remove('active');
        content.style.display = 'none';
    });

    // Log thông tin để kiểm tra
    console.log("Loại hình thi đấu:", match.loaiHinhThiDau);
    console.log("Tên loại hình:", match.loaiHinhThiDau.name);

    // Danh sách các loại hình thi đấu
    const tabMapping = {
        'đối kháng': 'combat',
        'quyền pháp': 'performance',
        'binh khí': 'weapon',
        'đồng đội': 'team'
    };

    // Lấy tab tương ứng, mặc định là combat nếu không tìm thấy
    const activeTabName = tabMapping[competitionType(match)] || 'combat';

    // Kích hoạt tab
    const activeTab = document.querySelector(`.tab[data-tab="${activeTabName}"]`);
    const activeContent = document.getElementById(`${activeTabName}-scoring`);

    if (activeTab) {
        activeTab.classList.remove('disabled');
        activeTab.classList.add('active');
        activeTab.setAttribute('aria-selected', 'true');
        activeTab.setAttribute('aria-disabled', 'false');
        activeTab.setAttribute('tabindex', '0');
    }

    if (activeContent) {
        activeContent.classList.add('active');
        activeContent.style.display = 'block';
    }

    // Điền thông tin vận động viên nếu có
    if (match.vanDongVien1 && match.vanDongVien2) {
        // Điền thông tin cho tab Đối kháng
        if (activeTabName === 'combat') {
            document.querySelector('.athlete-card .athlete-header.blue-header .athlete-name').textContent = match.vanDongVien1.hoTen;
            document.querySelector('.athlete-card .athlete-header.blue-header .athlete-club').textContent = match.vanDongVien1.clb;

            document.querySelector('.athlete-card .athlete-header.red-header .athlete-name').textContent = match.vanDongVien2.hoTen;
            document.querySelector('.athlete-card .athlete-header.red-header .athlete-club').textContent = match.vanDongVien2.clb;

            // Điền thông tin chi tiết nếu có
            const blueInfoItems = document.querySelectorAll('.athlete-card:first-child .info-item .detail-value');
            const redInfoItems = document.querySelectorAll('.athlete-card:last-child .info-item .detail-value');

            if (blueInfoItems.length >= 4) {
                blueInfoItems[0].textContent = match.vanDongVien1.tuoi || 'N/A';
                blueInfoItems[1].textContent = match.vanDongVien1.canNang ? `${match.vanDongVien1.canNang} kg` : 'N/A';
                blueInfoItems[2].textContent = match.vanDongVien1.chieuCao ? `${match.vanDongVien1.chieuCao} cm` : 'N/A';
                blueInfoItems[3].textContent = match.vanDongVien1.tySoThang ? `${match.vanDongVien1.tySoThang}` : 'N/A';
            }

            if (redInfoItems.length >= 4) {
                redInfoItems[0].textContent = match.vanDongVien2.tuoi || 'N/A';
                redInfoItems[1].textContent = match.vanDongVien2.canNang ? `${match.vanDongVien2.canNang} kg` : 'N/A';
                redInfoItems[2].textContent = match.vanDongVien2.chieuCao ? `${match.vanDongVien2.chieuCao} cm` : 'N/A';
                redInfoItems[3].textContent = match.vanDongVien2.tySoThang ? `${match.vanDongVien2.tySoThang}` : 'N/A';
            }
        }
        // Thêm điền thông tin cho các tab khác nếu cần
        else if (activeTabName === 'performance') {
            document.querySelector('.performance-header .athlete-name').textContent = match.vanDongVien1.hoTen;
            document.querySelector('.performance-header .athlete-club').textContent = match.vanDongVien1.clb;
        }
        // Tương tự cho weapon và team
    }

    // Thêm sự kiện click và bàn phím cho các tab
    function activateScoringTab(selectedTab) {
        if (selectedTab.classList.contains('disabled')) return;

        // Loại bỏ active khỏi tất cả các tab
        tabs.forEach(t => {
            t.classList.remove('active');
            t.setAttribute('aria-selected', 'false');
            t.setAttribute('tabindex', '-1');
        });

        // Ẩn tất cả nội dung tab
        tabContents.forEach(content => {
            content.classList.remove('active');
            content.style.display = 'none';
        });

        // Kích hoạt tab được chọn
        selectedTab.classList.add('active');
        selectedTab.setAttribute('aria-selected', 'true');
        selectedTab.setAttribute('tabindex', '0');

        const tabName = selectedTab.getAttribute('data-tab');
        const activeContent = document.getElementById(`${tabName}-scoring`);

        if (activeContent) {
            activeContent.classList.add('active');
            activeContent.style.display = 'block';
        }
    }

    tabs.forEach(tab => {
        tab.addEventListener('click', function () {
            activateScoringTab(this);
        });
        tab.addEventListener('keydown', function (event) {
            if (event.key === 'Enter' || event.key === ' ') {
                event.preventDefault();
                activateScoringTab(this);
            }
        });
    });

    console.log('Đã thiết lập UI cho trận đấu:', match);
}


// them nguoi tham gia

    function fetchMatchParticipants(match) {

        return fetch(`/ChamDiem/GetMatchParticipants?matchId=${encodeURIComponent(match.matchId)}`)
            .then(response => {
                console.log('Response status:', response.status);
                console.log('Response headers:', Object.fromEntries(response.headers.entries()));
                if (!response.ok) {
                    return response.text().then(text => {
                        console.error('Error response text:', text);
                        throw new Error(`Không thể tải thông tin vận động viên: ${text}`);
                    });
                }
                return response.json();
            })
            .then(data => {
                console.log('Dữ liệu nhận được:', data);
                const tournamentEl = document.getElementById('match-tournament-value');
                if (tournamentEl && data.vanDongVien1?.giadau) {
                    tournamentEl.textContent = data.vanDongVien1.giadau;
                }
                const tabMapping = {
                    'đối kháng': {
                        selector: '.athlete-cards-container',
                        renderFunction: renderCombatAthletes
                    },
                    'quyền pháp': {
                        selector: '#performance-scoring-card',
                        renderFunction: renderPerformanceAthlete
                    },
                    'binh khí': {
                        selector: '#performance-weapon-scoring',
                        renderFunction: renderWeaponAthlete
                    },
                    'đồng đội': {
                        selector: '#performance-team-scoring',
                        renderFunction: renderTeamAthlete
                    }
                };

                const matchType = competitionType(match);
                const tabConfig = tabMapping[matchType] || tabMapping['đối kháng'];

                if (matchType === 'đối kháng') {
                    const blueContainer = document.querySelector('.athlete-cards-1-container');
                    const redContainer = document.querySelector('.athlete-cards-2-container');

                    const blueAthleteCard = createAthleteCard(data.vanDongVien1, 'blue');
                    const redAthleteCard = createAthleteCard(data.vanDongVien2, 'red');

                    blueContainer.innerHTML = blueAthleteCard;
                    redContainer.innerHTML = redAthleteCard;


                    blueParticipantId = data.vanDongVien1.participantId;
                    redParticipantId = data.vanDongVien2.participantId;
                    currentMatchId = data.vanDongVien1.matchid;
                    console.log('Dữ liệu nhận khác:', currentMatchId);
                    console.log('Dữ liệu nhận khác:', blueParticipantId);
                    console.log('Dữ liệu nhận khác:', redParticipantId);
                    window.liveScore?.start(currentMatchId);
                } else {
                    const container = document.querySelector(tabConfig.selector);
                    if (container) {
                        tabConfig.renderFunction(data, container);
                    }
                }
            })
            .catch(error => {
                console.error('Full error details:', {
                    message: error.message,
                    stack: error.stack,
                    name: error.name
                });
                if (typeof Swal !== 'undefined') {
                    Swal.fire({
                        icon: 'error',
                        title: 'Lỗi kết nối',
                        text: 'Không thể kết nối đến máy chủ',
                        confirmButtonText: 'Thử lại'
                    }).then(() => window.location.reload());
                } else {
                    uiNotify('Lỗi hệ thống! Vui lòng tải lại trang', 'error');
                }
            });
    }

function renderCombatAthletes(data, container) {
    const blueAthleteCard = createAthleteCard(data.vanDongVien1, 'blue');
    const redAthleteCard = createAthleteCard(data.vanDongVien2, 'red');

    container.innerHTML = `
                  <div class="athlete-card-">${blueAthleteCard}</div>
                  <div class="athlete-card">${redAthleteCard}</div>
              `;
}
//Quyền pháp
function renderPerformanceAthlete(data, container) {
    console.log('Dữ liệu VĐV:', data);
    const athlete = data.vanDongVien1; // Lấy thông tin VĐV
    console.log('Thông tin athlete:', athlete);
    const performanceAthleteHtml = createPerformanceAthlete(athlete, 'performance');
    container.innerHTML = performanceAthleteHtml;
    blueParticipantId = data.vanDongVien1.participantId;
    currentMatchId = data.vanDongVien1.matchid;
    console.log('Dữ liệu nhận khác:', currentMatchId);
    console.log('Dữ liệu nhận khác:', blueParticipantId);


    // Đợi một khung hình để chắc chắn DOM đã render
    requestAnimationFrame(() => {
        initPerformanceScoring()
        
    });
}
//BInh khí
    function renderWeaponAthlete(data, container) {
        const athlete = data.vanDongVien1; //  VĐV cho nội dung binh khí
        console.log('Thông tin athlete:', athlete);
        const performanceAthleteHtml = createweaponAthlete(athlete, 'weapon');
        container.innerHTML = performanceAthleteHtml;


        blueParticipantId = data.vanDongVien1.participantId;
        currentMatchId = data.vanDongVien1.matchid;
        console.log('Dữ liệu nhận khác:', currentMatchId);
        console.log('Dữ liệu nhận khác:', blueParticipantId);

        requestAnimationFrame(() => {

            initWeaponScoring()

        });
        
    }
    //chấm điểm đồng đội
function renderTeamAthlete(data, container) {
    // thông tin đội
    const athlete = data.vanDongVien1; 
    console.log('Thông tin athlete:', athlete);
    const performanceAthleteHtml = creatteamAthlete(athlete, 'team');
    container.innerHTML = performanceAthleteHtml;


    blueParticipantId = data.vanDongVien1.participantId;
    currentMatchId = data.vanDongVien1.matchid;
    console.log('Dữ liệu nhận khác:', currentMatchId);
    console.log('Dữ liệu nhận khác:', blueParticipantId);
    requestAnimationFrame(() => {

        initTeamScoring()

    });
}
function createAthleteCard(athlete, side) {
    const cornerText = side === 'blue' ? 'Xanh' : 'Đỏ';
    return `
              <div class="athlete-header ${side}-header">
                  <div class="athlete-header__top">
                      <span class="ui-corner ui-corner--${side} corner-label">${cornerText}</span>
                  </div>
                  <h3 class="athlete-name">${escapeHtml(athlete.hoTen || 'Chưa xác định')}</h3>
                  <span class="athlete-club">${escapeHtml(athlete.clb || 'Chưa xác định')}</span>
              </div>
              <div class="athlete-info">
                  <div class="info-grid">
                      <div class="info-item">
                          <span class="detail-label">Tuổi</span>
                          <span class="detail-value">${escapeHtml(athlete.tuoi || 'N/A')}</span>
                      </div>
                      <div class="info-item">
                          <span class="detail-label">Cân nặng</span>
                          <span class="detail-value">${athlete.canNang ? `${escapeHtml(athlete.canNang)} kg` : 'N/A'}</span>
                      </div>
                      <div class="info-item">
                          <span class="detail-label">Chiều cao</span>
                          <span class="detail-value">${athlete.chieuCao ? `${escapeHtml(athlete.chieuCao)} cm` : 'N/A'}</span>
                      </div>
                      <div class="info-item">
                          <span class="detail-label">Thắng / Thua</span>
                          <span class="detail-value">${escapeHtml(athlete.soTranThang ?? 0)}/${escapeHtml(athlete.soTranThua ?? 0)}</span>
                      </div>
                  </div>
              </div>
              <div class="athlete-score">
                  <div class="score-total ${side}-score" id="${side}-score" aria-live="polite">0</div>
                  <div class="scoring-buttons">
                      <div class="scoring-btn-group scoring-btn-group--add" role="group" aria-label="Cộng điểm góc ${cornerText}">
                          <span class="scoring-btn-group__label">Cộng điểm</span>
                          <div class="scoring-btn-row scoring-btn-row--points">
                              <button type="button" class="score-btn ${side}-btn" data-value="1" data-target="${side}">+1</button>
                              <button type="button" class="score-btn ${side}-btn" data-value="2" data-target="${side}">+2</button>
                              <button type="button" class="score-btn ${side}-btn" data-value="3" data-target="${side}">+3</button>
                          </div>
                      </div>
                      <div class="scoring-btn-group scoring-btn-group--penalty" role="group" aria-label="Trừ điểm và cảnh cáo góc ${cornerText}">
                          <span class="scoring-btn-group__label">Trừ điểm &amp; cảnh cáo</span>
                          <div class="scoring-btn-row scoring-btn-row--penalties">
                              <button type="button" class="score-btn penalty-btn" data-value="-1" data-target="${side}">-1</button>
                              <button type="button" class="score-btn penalty-btn" data-value="-2" data-target="${side}">-2</button>
                              <button type="button" class="score-btn penalty-btn caution-btn" data-value="caution" data-target="${side}">
                                  <i class="bi bi-exclamation-triangle-fill" aria-hidden="true"></i>
                                  <span>Cảnh cáo</span>
                              </button>
                          </div>
                      </div>
                  </div>
              </div>
          `;
}
function createPerformanceAthlete(athlete, side) {

    return `
                  <div class="performance-header">
                          <h3 class="athlete-name">${escapeHtml(athlete.hoTen)}</h3>
                          <span class="athlete-club">CLB ${escapeHtml(athlete.clb || 'N/A')}</span>
                      </div>
                      <div class="performance-body">
                          <div class="criteria-grid">
                              <div class="criteria-name">Kỹ thuật biểu diễn<span class="criteria-sub">(Demonstration Technique)</span></div>
                              <div class="criteria-score">
                                  <button type="button" class="score-dec" data-target="perf-tech-score" aria-label="Giảm điểm kỹ thuật biểu diễn">-</button>
                                  <div class="score-display" id="perf-tech-score">5.0</div>
                                  <button type="button" class="score-inc" data-target="perf-tech-score" aria-label="Tăng điểm kỹ thuật biểu diễn">+</button>
                              </div>
                          </div>
                          <div class="criteria-grid">
                              <div class="criteria-name">Sức mạnh/Nhịp điệu/Điểm dừng KT/Tốc độ<span class="criteria-sub">(Power/Movement Rhythm/Technical Pause/Speed)</span></div>
                              <div class="criteria-score">
                                  <button type="button" class="score-dec" data-target="perf-power-score" aria-label="Giảm điểm sức mạnh nhịp điệu">-</button>
                                  <div class="score-display" id="perf-power-score">3.0</div>
                                  <button type="button" class="score-inc" data-target="perf-power-score" aria-label="Tăng điểm sức mạnh nhịp điệu">+</button>
                              </div>
                          </div>
                          <div class="criteria-grid">
                              <div class="criteria-name">Thần thái/Thần khí<span class="criteria-sub">(Soulfulness)</span></div>
                              <div class="criteria-score">
                                  <button type="button" class="score-dec" data-target="perf-spirit-score" aria-label="Giảm điểm thần thái">-</button>
                                  <div class="score-display" id="perf-spirit-score">2.0</div>
                                  <button type="button" class="score-inc" data-target="perf-spirit-score" aria-label="Tăng điểm thần thái">+</button>
                              </div>
                          </div>
                          <div class="deduction-section">
                              <h4>Trừ điểm lỗi (Penalties)</h4>
                              <div class="deduction-grid">
                                  <div class="deduction-item">
                                      <span class="deduction-name">Sai kỹ thuật<span class="criteria-sub">(Faulty Technique)</span></span>
                                      <div class="deduction-actions">
                                          <button type="button" class="deduction-btn" data-deduction="-0.2" data-type="faulty" data-target="perf-faulty">-0.2</button>
                                          <span class="deduction-count" id="perf-faulty-count">0</span>
                                      </div>
                                  </div>
                                  <div class="deduction-item">
                                      <span class="deduction-name">Thừa thiếu động tác<span class="criteria-sub">(Left/Surplus Movement)</span></span>
                                      <div class="deduction-actions">
                                          <button type="button" class="deduction-btn" data-deduction="-0.2" data-type="surplus" data-target="perf-surplus">-0.2</button>
                                          <span class="deduction-count" id="perf-surplus-count">0</span>
                                      </div>
                                  </div>
                                  <div class="deduction-item">
                                      <span class="deduction-name">Thăng bằng/Chạm đất<span class="criteria-sub">(Balance/Ground-touching)</span></span>
                                      <div class="deduction-actions">
                                          <button type="button" class="deduction-btn" data-deduction="-0.2" data-type="balance" data-target="perf-balance">-0.2</button>
                                          <span class="deduction-count" id="perf-balance-count">0</span>
                                      </div>
                                  </div>
                              </div>
                          </div>
                          <div class="final-score-section">
                              <div class="final-score-title">Tổng điểm cuối cùng (Total Score)</div>
                              <div class="final-score-value" id="final-performance-score">10.0</div>
                          </div>
                      </div>
          `;
 
}


function createweaponAthlete(athlete, side) {

    return `<div class="performance-header">
                            <h3 class="athlete-name">${escapeHtml(athlete.hoTen)} - Binh khí </h3>
                            <span class="athlete-club">CLB ${escapeHtml(athlete.clb || 'N/A')}</span>
                        </div>
                        <div class="performance-body">
                            <div class="criteria-grid">
                                <div class="criteria-name">Kỹ thuật biểu diễn/Sử dụng binh khí<span class="criteria-sub">(Performance/Weapon Use)</span></div>
                                <div class="criteria-score">
                                    <button type="button" class="score-dec" data-target="weapon-tech-score" aria-label="Giảm điểm kỹ thuật binh khí">-</button>
                                    <div class="score-display" id="weapon-tech-score">5.0</div>
                                    <button type="button" class="score-inc" data-target="weapon-tech-score" aria-label="Tăng điểm kỹ thuật binh khí">+</button>
                                </div>
                            </div>
                            <div class="criteria-grid">
                                <div class="criteria-name">Kỹ năng sử dụng vũ khí<span class="criteria-sub">(Weapon Skill)</span></div>
                                <div class="criteria-score">
                                    <button type="button" class="score-dec" data-target="weapon-skill-score" aria-label="Giảm điểm kỹ năng vũ khí">-</button>
                                    <div class="score-display" id="weapon-skill-score">3.0</div>
                                    <button type="button" class="score-inc" data-target="weapon-skill-score" aria-label="Tăng điểm kỹ năng vũ khí">+</button>
                                </div>
                            </div>
                            <div class="criteria-grid">
                                <div class="criteria-name">Độ khó kỹ thuật<span class="criteria-sub">(Technical Difficulty)</span></div>
                                <div class="criteria-score">
                                    <button type="button" class="score-dec" data-target="weapon-difficulty-score" aria-label="Giảm điểm độ khó kỹ thuật">-</button>
                                    <div class="score-display" id="weapon-difficulty-score">2.0</div>
                                    <button type="button" class="score-inc" data-target="weapon-difficulty-score" aria-label="Tăng điểm độ khó kỹ thuật">+</button>
                                </div>
                            </div>
                            <div class="deduction-section">
                                <h4>Trừ điểm lỗi (Penalties)</h4>
                                <div class="deduction-grid">
                                    <div class="deduction-item">
                                        <span class="deduction-name">Sai kỹ thuật<span class="criteria-sub">(Faulty Technique)</span></span>
                                        <div class="deduction-actions">
                                            <button type="button" class="deduction-btn" data-deduction="-0.2" data-type="faulty" data-target="weapon-faulty">-0.2</button>
                                            <span class="deduction-count" id="weapon-faulty-count">0</span>
                                        </div>
                                    </div>
                                    <div class="deduction-item">
                                        <span class="deduction-name">Thừa thiếu động tác<span class="criteria-sub">(Left/Surplus Movement)</span></span>
                                        <div class="deduction-actions">
                                            <button type="button" class="deduction-btn" data-deduction="-0.2" data-type="surplus" data-target="weapon-surplus">-0.2</button>
                                            <span class="deduction-count" id="weapon-surplus-count">0</span>
                                        </div>
                                    </div>
                                    <div class="deduction-item">
                                        <span class="deduction-name">Thăng bằng/Chạm đất<span class="criteria-sub">(Balance/Ground-touching)</span></span>
                                        <div class="deduction-actions">
                                            <button type="button" class="deduction-btn" data-deduction="-0.2" data-type="balance" data-target="weapon-balance">-0.2</button>
                                            <span class="deduction-count" id="weapon-balance-count">0</span>
                                        </div>
                                    </div>
                                    <div class="deduction-item">
                                        <span class="deduction-name">Binh khí chạm đất<span class="criteria-sub">(Weapon dropped)</span></span>
                                        <div class="deduction-actions">
                                            <button type="button" class="deduction-btn" data-deduction="-0.5" data-type="ground" data-target="weapon-ground">-0.5</button>
                                            <span class="deduction-count" id="weapon-ground-count">0</span>
                                        </div>
                                    </div>
                                </div>
                            </div>
                            <div class="final-score-section">
                                <div class="final-score-title">Tổng điểm cuối cùng (Total Score)</div>
                                <div class="final-score-value" id="final-weapon-score">10.0</div>
                            </div>
                        </div>
          `;

}
function creatteamAthlete(athlete, side) {

    return `<div class="performance-header">
    <h3 class="athlete-name">HUTECH - Biểu diễn đồng đội</h3>
    <span class="athlete-club">CLB ${escapeHtml(athlete.clb)}</span>
</div>
<div class="performance-body">
    <div class="criteria-grid">
        <div class="criteria-name">Kỹ thuật biểu diễn<span class="criteria-sub">(Technique)</span></div>
        <div class="criteria-score">
            <button type="button" class="score-dec" data-target="team-tech-score" aria-label="Giảm điểm kỹ thuật biểu diễn">-</button>
            <div class="score-display" id="team-tech-score">4.0</div>
            <button type="button" class="score-inc" data-target="team-tech-score" aria-label="Tăng điểm kỹ thuật biểu diễn">+</button>
        </div>
    </div>
    <div class="criteria-grid">
        <div class="criteria-name">Phối hợp/Nhịp điệu<span class="criteria-sub">(Power/Rhythm)</span></div>
        <div class="criteria-score">
            <button type="button" class="score-dec" data-target="team-power-score" aria-label="Giảm điểm phối hợp nhịp điệu">-</button>
            <div class="score-display" id="team-power-score">2.0</div>
            <button type="button" class="score-inc" data-target="team-power-score" aria-label="Tăng điểm phối hợp nhịp điệu">+</button>
        </div>
    </div>
    <div class="criteria-grid">
        <div class="criteria-name">Thẩm mỹ/Thần thái<span class="criteria-sub">(Spirit)</span></div>
        <div class="criteria-score">
            <button type="button" class="score-dec" data-target="team-spirit-score" aria-label="Giảm điểm thẩm mỹ thần thái">-</button>
            <div class="score-display" id="team-spirit-score">2.0</div>
            <button type="button" class="score-inc" data-target="team-spirit-score" aria-label="Tăng điểm thẩm mỹ thần thái">+</button>
        </div>
    </div>
    <div class="criteria-grid">
        <div class="criteria-name">Điểm sáng tạo<span class="criteria-sub">(Creativity)</span></div>
        <div class="criteria-score">
            <button type="button" class="score-dec" data-target="team-creativity-score" aria-label="Giảm điểm sáng tạo">-</button>
            <div class="score-display" id="team-creativity-score">1.0</div>
            <button type="button" class="score-inc" data-target="team-creativity-score" aria-label="Tăng điểm sáng tạo">+</button>
        </div>
    </div>
    <div class="criteria-grid">
        <div class="criteria-name">Thời gian biểu diễn<span class="criteria-sub">(Time)</span></div>
        <div class="criteria-score">
            <button type="button" class="score-dec" data-target="team-time-score" aria-label="Giảm điểm thời gian biểu diễn">-</button>
            <div class="score-display" id="team-time-score">1.0</div>
            <button type="button" class="score-inc" data-target="team-time-score" aria-label="Tăng điểm thời gian biểu diễn">+</button>
        </div>
    </div>
    <div class="deduction-section">
        <h4>Trừ điểm lỗi (Penalties)</h4>
        <div class="deduction-grid">
            <div class="deduction-item">
                <span class="deduction-name">Sai kỹ thuật<span class="criteria-sub">(Faulty Technique)</span></span>
                <div class="deduction-actions">
                    <button type="button" class="deduction-btn" data-deduction="-0.2" data-type="faulty" data-target="team-faulty">-0.2</button>
                    <span class="deduction-count" id="team-faulty-count">0</span>
                </div>
            </div>
            <div class="deduction-item">
                <span class="deduction-name">Sai nhịp điệu<span class="criteria-sub">(Rhythm Error)</span></span>
                <div class="deduction-actions">
                    <button type="button" class="deduction-btn" data-deduction="-0.2" data-type="rhythm" data-target="team-rhythm">-0.2</button>
                    <span class="deduction-count" id="team-rhythm-count">0</span>
                </div>
            </div>
            <div class="deduction-item">
                <span class="deduction-name">Lố thời gian<span class="criteria-sub">(Overtime)</span></span>
                <div class="deduction-actions">
                    <button type="button" class="deduction-btn" data-deduction="-0.2" data-type="overtime" data-target="team-overtime">-0.2</button>
                    <span class="deduction-count" id="team-overtime-count">0</span>
                </div>
            </div>
            <div class="deduction-item">
                <span class="deduction-name">Lỗi trang phục<span class="criteria-sub">(Costume Error)</span></span>
                <div class="deduction-actions">
                    <button type="button" class="deduction-btn" data-deduction="-0.2" data-type="costume" data-target="team-costume">-0.2</button>
                    <span class="deduction-count" id="team-costume-count">0</span>
                </div>
            </div>
            <div class="deduction-item" id="team-direct-elim-item">
                <span class="deduction-name">Loại trực tiếp<span class="criteria-sub">(Direct Elimination)</span></span>
                <div class="deduction-actions">
                    <button type="button" class="deduction-btn deduction-btn--direct" id="team-direct-btn">Loại trực tiếp</button>
                    <span class="team-direct-status" id="team-direct-status"></span>
                </div>
            </div>
        </div>
    </div>
    <div class="final-score-section">
        <div class="final-score-title">Tổng điểm cuối cùng (Total Score)</div>
        <div class="final-score-value" id="final-team-score">10.0</div>
    </div>
</div>
          `;

}

