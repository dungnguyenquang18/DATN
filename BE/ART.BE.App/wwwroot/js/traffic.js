// Màn "Truy cập và bảo mật": 3 tab (quản lý lưu lượng, biểu đồ, chặn IP).
const Traffic = (() => {
    const TZ_MIN = -new Date().getTimezoneOffset();
    const PAGE_SIZE = 20;
    const num = n => Number(n || 0).toLocaleString('vi-VN');
    const tag = (txt, cls) => `<span class="tf-tag ${cls}">${txt}</span>`;
    let myIp = null, cfg = null;

    // Mỗi bảng có trạng thái phân trang riêng
    const lists = {
        manage: { div: 'list-manage', page: 1, rows: [], total: 0, pages: 1 },
        blocked: { div: 'list-blocked', page: 1, rows: [], total: 0, pages: 1 }
    };
    const timers = {};

    // ---------- cột ----------
    const ipColumns = [
        {
            key: 'ip', title: 'IP', changeByValue: r => ({
                type: 'text',
                value: esc(r.ip) + (r.isMe ? tag('bạn', 'ok') : '') + (r.isWhitelisted ? tag('danh sách trắng', 'ok') : '')
            })
        },
        { key: 'visits', title: 'Lượt truy cập', w: '130px', class: 'text-end', mapping: v => num(v) },
        { key: 'requests', title: 'Request', w: '110px', class: 'text-end', mapping: v => num(v) },
        {
            key: 'act', title: 'Chặn', w: '80px', class: 'text-center', changeByValue: r => (r.isWhitelisted || r.isMe)
                ? { type: 'text', class: 'text-center text-muted', value: '<i class="fa-solid fa-ban"></i>', title: r.isMe ? 'Không thể chặn IP của bạn' : 'IP trong danh sách trắng, không thể chặn' }
                : { type: 'action-block', class: 'action text-center cactiontext', title: 'Chặn IP này', value: 'Chặn' }
        }
    ];
    const pathColumns = [
        { key: 'path', title: 'URL', mapping: v => esc(v) },
        { key: 'requests', title: 'Request', w: '120px', class: 'text-end', mapping: v => num(v) }
    ];
    const limitOf = r => { const m = /Vượt\s+(\d+)/.exec(r.reason || ''); return m ? `${num(m[1])} request/phút` : '--'; };
    const blockedColumns = [
        { key: 'ip', title: 'IP', w: '150px', mapping: v => esc(v) },
        { key: 'source', title: 'Nguồn', w: '100px', mapping: v => v === 'Auto' ? 'Tự động' : 'Thủ công' },
        { key: 'limit', title: 'Giới hạn', w: '150px', changeByValue: r => ({ type: 'text', value: limitOf(r) }) },
        { key: 'reason', title: 'Lý do', mapping: v => esc(v || '') },
        { key: 'createdAt', title: 'Chặn lúc', w: '160px', mapping: v => esc(utcStringToLocalHHmm(v)) },
        { key: 'expiresAtUtc', title: 'Hết hạn', w: '160px', mapping: v => v ? esc(utcStringToLocalHHmm(v)) : 'Vĩnh viễn' },
        { type: 'action-unblock', key: 'unblock', title: 'Gỡ', actionIcon: '<i class="fa-solid fa-lock-open text-danger"></i>' }
    ];

    function draw(name, columns, onAction) {
        const l = lists[name];
        renderTable(l.div, columns, l.rows, l.page, PAGE_SIZE, l.pages, l.total,
            p => { l.page = p; load(name); }, () => { }, onAction);
    }

    // ---------- tải dữ liệu ----------
    const qs = o => Object.entries(o).filter(([, v]) => v != null && v !== '').map(([k, v]) => `${k}=${encodeURIComponent(v)}`).join('&');

    const mode = () => $('#tf-mode').val();

    async function load(name) {
        const l = lists[name];
        let url;
        if (name === 'manage') {
            const base = { range: $('#tf-range').val(), q: $('#tf-q').val().trim(), pageIndex: l.page, pageSize: PAGE_SIZE };
            url = (mode() === 'ips' ? '/api/traffic/top-ips?' : '/api/traffic/top-paths?') + qs(base);
        } else url = '/api/traffic/blocked?' + qs({ q: $('#tf-blk-q').val().trim(), pageIndex: l.page, pageSize: PAGE_SIZE });

        const res = await getData(url);
        if (!res || res === true) return;
        l.rows = (res.items || []).map(r => ({ ...r, id: r.id || r.ip || r.path }));
        l.total = res.totalItems; l.pages = res.totalPages; l.page = res.pageIndex;

        if (name === 'manage' && mode() === 'ips') draw(name, ipColumns, (i, type) => { if (type === 'action-block') showBlock(l.rows[i].ip); });
        else if (name === 'manage') draw(name, pathColumns, () => { });
        else draw(name, blockedColumns, (i, type) => { if (type === 'action-unblock') unblock(l.rows[i].id); });
    }

    function reloadManage() { lists.manage.page = 1; load('manage'); }
    function setMode() { $('#tf-q').val(''); reloadManage(); }

    function search(name) {
        clearTimeout(timers[name]);
        timers[name] = setTimeout(() => { lists[name].page = 1; load(name); }, 400);
    }

    async function loadChart() {
        const d = await getData(`/api/dashboard/traffic?range=${$('#tf-chart-range').val()}&tz=${TZ_MIN}`);
        if (!d || d === true) return;
        trafficChart('#tf-chart', {
            title: 'Lượt truy cập', yTitle: 'Lượt truy cập', xTitle: BUCKET_TITLE[d.bucket],
            points: d.series.map(b => ({ label: bucketLabel(b.tsUtc, d.bucket), value: b.total }))
        });
    }

    function tab(name) {
        $('.fc-tabs .tab').removeClass('active').filter(`[data-tab="${name}"]`).addClass('active');
        $('.tf-pane').removeClass('active');
        $(`#pane-${name}`).addClass('active');
        if (name === 'chart') loadChart();
        if (name === 'blocked') load('blocked');
        if (name === 'config') FeatureConfig.render('#pane-config', 'traffic');
    }

    // ---------- chặn / gỡ chặn ----------
    function showBlock(ip = '') {
        const dlg = showDialog('Chặn IP', `
            <div class="tf-form">
                <label>Địa chỉ IP <input id="bl-ip" class="cinput w-100" value="${esc(ip)}" placeholder="vd 1.2.3.4" /></label>
                <label>Thời gian chặn (phút, 0 = vĩnh viễn) <input id="bl-min" class="cinput w-100" type="number" min="0" value="60" /></label>
                <label>Lý do <input id="bl-reason" class="cinput w-100" placeholder="Không bắt buộc" /></label>
            </div>`, [
            {
                text: 'Chặn', onClick: async () => {
                    const addr = $('#bl-ip').val().trim();
                    if (!addr) { showMess('Nhập IP cần chặn', MsgStatus.ERROR); return; }
                    const res = await postJsonData('/api/traffic/blocked', { ip: addr, minutes: Number($('#bl-min').val()) || 0, reason: $('#bl-reason').val().trim() || null });
                    if (res) { dlg.remove(); showMess('Đã chặn IP', MsgStatus.SUCCESS); load('blocked'); load('manage'); }
                }
            },
            { text: 'Hủy', onClick: () => dlg.remove() }
        ]);
    }

    function unblock(id) {
        showConfirm('Gỡ chặn IP này?', async () => {
            const res = await deleteJsonData(`/api/traffic/blocked/${id}`, {});
            if (res) { load('blocked'); load('manage'); }
        });
    }

    // ---------- cấu hình ----------
    async function loadConfig() {
        const c = await getData('/api/traffic/config');
        if (!c || c === true) return;
        cfg = c; myIp = c.myIp;
        $('#tf-my-ip').text(myIp || '--');
        const inList = myIp && (c.whitelist || '').split(',').map(x => x.trim()).includes(myIp);
        $('#tf-my-state').html(!myIp ? '' : inList ? '<span style="color:#2b8a3e">(trong danh sách trắng)</span>'
            : '<a href="#" onclick="Traffic.whitelistMe();return false">Thêm vào danh sách trắng</a>');
    }

    async function saveConfig(values) {
        const res = await putJsonData('/api/traffic/config', values);
        if (res) { showMess('Đã lưu cấu hình (có hiệu lực trong vòng 10 giây)', MsgStatus.SUCCESS); await loadConfig(); }
        return !!res;
    }

    function whitelistMe() {
        const cur = (cfg.whitelist || '').trim();
        saveConfig({ trackingEnabled: cfg.trackingEnabled, ratePerMin: cfg.ratePerMin, autoBlockMinutes: cfg.autoBlockMinutes, whitelist: cur ? `${cur}, ${myIp}` : myIp });
    }

    $(document).ready(() => {
        loadConfig();
        reloadManage();
    });

    return { tab, search, reloadManage, setMode, loadChart, showBlock, whitelistMe };
})();
