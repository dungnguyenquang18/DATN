// Trang tạm theo dõi luồng dữ liệu: số liệu MongoDB, kết quả chu kỳ suy luận realtime (SignalR) và quản lý thiết bị/khóa API.
const Monitor = (() => {
    const $ = id => document.getElementById(id);
    const num = n => Number(n || 0).toLocaleString('vi-VN');
    const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
    const fmt = iso => iso ? new Date(iso).toLocaleString('vi-VN') : '-';
    let page = 1;

    async function api(method, url, body) {
        const r = await fetch(url, {
            method, credentials: 'same-origin',
            headers: body ? { 'Content-Type': 'application/json' } : {},
            body: body ? JSON.stringify(body) : undefined
        });
        const text = await r.text();
        let data = null; try { data = text ? JSON.parse(text) : null; } catch { data = text; }
        if (!r.ok) throw new Error((data && (data.userMsg || data.devMsg)) || `HTTP ${r.status}`);
        return data;
    }

    // ---------- 1. luồng dữ liệu vào ----------
    async function loadIngest() {
        try {
            const d = await api('GET', '/api/monitor/ingest');
            $('mn-ing-state').textContent = d.configured ? '' : '(chưa cấu hình MONGO_CONNECTION)';
            $('c1').textContent = num(d.last1Min); $('c5').textContent = num(d.last5Min); $('c15').textContent = num(d.last15Min);
            $('ctotal').textContent = num(d.total);
            const server = new Date(d.serverTimeUtc).getTime();
            const age = d.latestEventUtc ? Math.round((server - new Date(d.latestEventUtc).getTime()) / 1000) : null;
            $('clatest').innerHTML = age == null ? '-' : `<span class="${age > 120 ? 'bad' : 'ok'}">${age}s trước</span>`;
            $('cdevs').textContent = num(d.devices.length);
            $('mn-ing-body').innerHTML = d.devices.map(x => {
                const a = Math.round((server - new Date(x.lastEventUtc).getTime()) / 1000);
                return `<tr><td>${esc(x.ip)}</td><td>${esc(x.hostname)}</td><td>${num(x.events15Min)}</td><td>${fmt(x.lastEventUtc)}</td><td class="${a > 120 ? 'bad' : 'ok'}">${a}s</td></tr>`;
            }).join('') || '<tr><td colspan="5">Chưa có thiết bị nào gửi dữ liệu trong 15 phút qua</td></tr>';
        } catch (e) { $('mn-ing-state').textContent = '(lỗi: ' + e.message + ')'; }
    }

    // ---------- 2. chu kỳ suy luận ----------
    async function loadRun() {
        try {
            const o = await api('GET', '/api/monitor/overview');
            const r = o.latestRun;
            $('mn-run').textContent = r
                ? `Chu kỳ gần nhất: cửa sổ ${fmt(r.windowEndUtc)} - ${r.status} - ${r.alertCount ?? '?'} cảnh báo. Thiết bị: ${o.monitored}/${o.devices} đang giám sát.`
                : `Chưa có chu kỳ nào. Thiết bị: ${o.monitored}/${o.devices} đang giám sát.`;
        } catch (e) { $('mn-run').textContent = 'Lỗi: ' + e.message; }
    }

    async function runNow() {
        $('mn-run').textContent = 'Đang chạy chu kỳ suy luận...';
        try { const r = await api('POST', '/api/inference/run'); feed(`Chạy tay xong: ${r.predicted} dự báo, ${r.alerts} cảnh báo, ${r.missingLog} mất log`); }
        catch (e) { feed('Chạy tay lỗi: ' + e.message, true); }
        loadRun();
    }

    function feed(text, bad, when) {
        const box = $('mn-feed');
        if (box.dataset.empty !== '0') { box.innerHTML = ''; box.dataset.empty = '0'; }
        const row = document.createElement('div');
        row.className = bad ? 'bad' : '';
        row.textContent = `[${(when ? new Date(when) : new Date()).toLocaleTimeString('vi-VN')}] ${text}`;
        box.prepend(row);
    }

    // Nạp lại lịch sử khi mở/tải lại trang: danh sách chu kỳ gần đây và bảng thiết bị của chu kỳ mới nhất.
    // (Trước đây hai phần này chỉ có khi nhận sự kiện SignalR nên tải lại trang là mất.)
    async function loadHistory() {
        try {
            const d = await api('GET', '/api/runs?pageIndex=1&pageSize=20');
            const runs = (d.items || []).slice().reverse(); // cũ trước, feed() chèn lên đầu nên mới nhất nằm trên cùng
            runs.forEach(r => {
                const when = r.finishedAtUtc || r.startedAtUtc;
                if (r.status === 'Failed') feed(`Chu kỳ ${fmt(r.windowEndUtc)} LỖI: ${r.error || ''}`, true, when);
                else feed(`Chu kỳ ${fmt(r.windowEndUtc)} (${r.status}): ${r.predictionCount} dự báo, ${r.alertCount} cảnh báo`, false, when);
            });
        } catch (e) { feed('Không nạp được lịch sử chu kỳ: ' + e.message, true); }

        try {
            const a = await api('GET', '/api/alerts?onlyAlerts=false');
            showTop({ topAlerts: (a.items || []).slice(0, Math.max(10, a.run ? a.run.alertCount : 0)) });
        } catch (e) { /* bảng sẽ có khi có sự kiện mới */ }
    }

    function showTop(ev) {
        $('mn-top-body').innerHTML = (ev.topAlerts || []).map(a =>
            `<tr><td>${esc(a.hostname)}</td><td>${esc(a.ip)}</td><td>${(a.pCombined * 100).toFixed(2)}%</td><td class="${a.isAlert ? 'bad' : ''}">${a.isAlert ? 'CẢNH BÁO' : '-'}</td></tr>`).join('');
    }

    function startHub() {
        if (typeof signalR === 'undefined') { $('mn-hub').textContent = 'Hub: không tải được thư viện SignalR'; return; }
        const hub = new signalR.HubConnectionBuilder().withUrl('/hubs/monitor')
            .withAutomaticReconnect([0, 2000, 5000, 10000, 30000]).build();
        hub.on('RunCompleted', ev => {
            feed(`Chu kỳ ${fmt(ev.windowEndUtc)}: ${ev.predicted} dự báo, ${ev.alerts} cảnh báo, ${ev.missingLog} mất log`);
            showTop(ev); loadRun(); loadIngest();
        });
        hub.on('RunFailed', ev => { feed(`Chu kỳ LỖI: ${ev.error}`, true); loadRun(); });
        const state = (t, ok) => { $('mn-hub').textContent = 'Hub: ' + t; $('mn-hub').className = ok ? 'ok' : 'bad'; };
        hub.onreconnecting(() => state('đang kết nối lại...', false));
        hub.onreconnected(() => state('đã kết nối', true));
        hub.onclose(() => { state('mất kết nối', false); setTimeout(() => hub.start().then(() => state('đã kết nối', true)).catch(() => { }), 10000); });
        hub.start().then(() => state('đã kết nối', true)).catch(e => state('lỗi ' + e.message, false));
    }

    // ---------- 3. thiết bị & khóa ----------
    async function loadDevices() {
        const q = encodeURIComponent($('d-search').value || '');
        try {
            const d = await api('GET', `/api/devices?pageIndex=${page}&pageSize=15&search=${q}`);
            $('mn-dev-body').innerHTML = d.items.map(x => `<tr>
                <td>${esc(x.ip)}</td><td>${esc(x.hostname)}</td><td>${x.externalId}</td>
                <td><input type="checkbox" ${x.isMonitored ? 'checked' : ''} onchange="Monitor.setMonitored('${x.id}', this.checked)"></td>
                <td><button onclick="Monitor.newKey('${x.id}')">Tạo khóa</button>
                    <button onclick="Monitor.listKeys('${x.id}')">Xem khóa</button></td></tr>`).join('')
                || '<tr><td colspan="5">Không có thiết bị</td></tr>';
            $('mn-dev-page').innerHTML = `Trang ${d.pageIndex}/${d.totalPages} (${d.totalItems} thiết bị) ` +
                `<button ${d.pageIndex <= 1 ? 'disabled' : ''} onclick="Monitor.go(${d.pageIndex - 1})">Trước</button> ` +
                `<button ${d.pageIndex >= d.totalPages ? 'disabled' : ''} onclick="Monitor.go(${d.pageIndex + 1})">Sau</button>`;
        } catch (e) { $('mn-dev-body').innerHTML = `<tr><td colspan="5" class="bad">${esc(e.message)}</td></tr>`; }
    }

    async function createDevice() {
        try {
            await api('POST', '/api/devices', { externalId: Number($('d-ext').value), ip: $('d-ip').value.trim(), hostname: $('d-host').value.trim() });
            $('d-ext').value = $('d-ip').value = $('d-host').value = ''; loadDevices();
        } catch (e) { alert(e.message); }
    }

    async function setMonitored(id, on) {
        try { await api('PATCH', `/api/devices/${id}`, { isMonitored: on }); } catch (e) { alert(e.message); loadDevices(); }
    }

    async function newKey(id) {
        const name = prompt('Tên gợi nhớ cho khóa (ví dụ simulator-1):', 'simulator');
        if (name === null) return;
        try {
            const k = await api('POST', `/api/devices/${id}/keys`, { name });
            const box = $('mn-key-box');
            box.style.display = 'block';
            box.innerHTML = `Khóa mới (CHỈ HIỆN MỘT LẦN, hãy sao chép ngay):<br><b>${esc(k.key)}</b>`;
        } catch (e) { alert(e.message); }
    }

    async function listKeys(id) {
        try {
            const ks = await api('GET', `/api/devices/${id}/keys`);
            const box = $('mn-key-box');
            box.style.display = 'block';
            box.innerHTML = ks.length
                ? ks.map(k => `${esc(k.prefix)}… ${esc(k.name)} - ${k.isActive ? '<span class="ok">hoạt động</span>' : '<span class="bad">đã thu hồi/hết hạn</span>'}` +
                    ` - dùng lần cuối ${fmt(k.lastUsedAtUtc)} ` +
                    (k.isActive ? `<button onclick="Monitor.revoke('${id}','${k.id}')">Thu hồi</button>` : '')).join('<br>')
                : 'Chưa có khóa nào';
        } catch (e) { alert(e.message); }
    }

    async function revoke(id, keyId) {
        if (!confirm('Thu hồi khóa này? Thiết bị dùng khóa sẽ không gửi được log nữa.')) return;
        try { await api('DELETE', `/api/devices/${id}/keys/${keyId}`); listKeys(id); } catch (e) { alert(e.message); }
    }

    function go(p) { page = p; loadDevices(); }

    document.addEventListener('DOMContentLoaded', () => {
        loadIngest(); loadRun(); loadHistory(); loadDevices(); startHub();
        setInterval(() => { if (!document.hidden) loadIngest(); }, 5000);
    });

    return { runNow, createDevice, setMonitored, newKey, listKeys, revoke, loadDevices, go };
})();
