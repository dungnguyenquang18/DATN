// Tab "Cấu hình" riêng cho từng chức năng. Giá trị vẫn lưu ở bảng Settings (lõi cũ); mỗi chức năng khai báo
// một danh sách cố định các cấu hình cùng giao diện phù hợp. Thêm cấu hình mới = thêm một dòng vào DEFS.
// kind: bool | int | text | password | ips (danh sách IP) | pings (bảng host cần ping)
const FeatureConfig = (() => {
    const DEFS = {
        dashboard: {
            title: 'Cấu hình thống kê',
            fields: [
                { key: 'PING_TARGETS', label: 'Host cần đo ping', kind: 'pings', hint: 'Có cổng: đo thời gian kết nối TCP. Bỏ trống cổng: ping ICMP (có thể bị chặn trong Docker).' }
            ]
        },
        roles: { title: 'Cấu hình vai trò và quyền', fields: [] },
        jobs: { title: 'Cấu hình tác vụ', fields: [] },
        hosts: { title: 'Cấu hình host tác vụ', fields: [] },
        users: {
            title: 'Cấu hình xác thực',
            fields: [
                { key: 'ACCESS_TOKEN_TTL_MIN', label: 'Thời gian sống của access token', kind: 'int', unit: 'phút', min: 1 },
                { key: 'IS_ENABLE_REFRESH_TOKEN', label: 'Dùng refresh token', kind: 'bool' },
                { key: 'REFRESH_TOKEN_TTL_MIN', label: 'Thời gian sống của refresh token', kind: 'int', unit: 'phút', min: 1 },
                { key: 'NEW_ACCOUNT_EMAIL_TEMPLATE_KEY', label: 'Mẫu mail gửi cho tài khoản mới', kind: 'text', hint: 'Key của mail template ở trang Mail.' }
            ]
        },
        mails: {
            title: 'Cấu hình gửi mail (SMTP)',
            fields: [
                { key: 'SYSTEM_EMAIL_HOST', label: 'Máy chủ SMTP', kind: 'text' },
                { key: 'SYSTEM_EMAIL_PORT', label: 'Cổng', kind: 'int', min: 1, max: 65535 },
                { key: 'SYSTEM_EMAIL', label: 'Tài khoản gửi', kind: 'text' },
                { key: 'SYSTEM_EMAIL_PASS', label: 'Mật khẩu', kind: 'password' },
                { key: 'SYSTEM_EMAIL_NAME', label: 'Tên người gửi', kind: 'text' }
            ]
        },
        traffic: {
            title: 'Cấu hình giới hạn truy cập',
            fields: [
                { key: 'TRACKING_ENABLED', label: 'Bật thống kê lượt truy cập', kind: 'bool' },
                { key: 'RATE_LIMIT_PER_MIN', label: 'Số request tối đa mỗi phút trên một IP', kind: 'int', unit: 'request', min: 0, hint: '0 = không giới hạn.' },
                { key: 'AUTO_BLOCK_MINUTES', label: 'Tự khóa IP khi vượt giới hạn', kind: 'int', unit: 'phút', min: 0, hint: '0 = chỉ trả 429, không khóa.' },
                { key: 'IP_WHITELIST', label: 'Danh sách trắng', kind: 'ips', hint: 'IP không bao giờ bị giới hạn hay chặn, cách nhau bằng dấu phẩy.' }
            ]
        },
        logs: {
            title: 'Cấu hình nhật ký',
            fields: [
                { key: 'AUDIT_ENABLED', label: 'Ghi nhật ký thao tác (POST/PUT/PATCH/DELETE)', kind: 'bool' },
                { key: 'AUDIT_RETENTION_DAYS', label: 'Số ngày giữ nhật ký thao tác', kind: 'int', unit: 'ngày', min: 1 },
                { key: 'ERROR_LOG_MIN_STATUS', label: 'Ghi request có mã trạng thái từ', kind: 'int', min: 0, max: 599, hint: '0 = tắt, 400 = lỗi 4xx và 5xx, 500 = chỉ lỗi 5xx.' }
            ]
        }
    };

    const st = {};      // feature -> { container, byKey }

    const fieldId = (f, k) => `fc-${f}-${k}`;

    function pingRow(p = {}) {
        return `<div class="fc-ping d-flex gap-2 mb-1">
            <input class="cinput" data-p="name" style="width:160px" placeholder="Tên hiển thị" value="${esc(p.name || '')}" />
            <input class="cinput" data-p="host" style="flex:1" placeholder="Host hoặc IP" value="${esc(p.host || '')}" />
            <input class="cinput" data-p="port" style="width:100px" type="number" min="1" max="65535" placeholder="Cổng" value="${esc(p.port ?? '')}" />
            <span class="cactiontext" style="line-height:32px" onclick="$(this).closest('.fc-ping').remove()">Xóa</span></div>`;
    }

    function control(feature, f, value) {
        const id = fieldId(feature, f.key);
        switch (f.kind) {
            case 'bool':
                return `<label class="fc-chk"><input type="checkbox" id="${id}" ${value === true || String(value).toLowerCase() === 'true' ? 'checked' : ''} /> ${f.on || 'Bật'}</label>`;
            case 'int':
                return `<div class="d-flex align-items-center gap-2"><input id="${id}" class="cinput" style="width:160px" type="number" ${f.min != null ? `min="${f.min}"` : ''} ${f.max != null ? `max="${f.max}"` : ''} value="${esc(value ?? '')}" />${f.unit ? `<span class="text-muted">${f.unit}</span>` : ''}</div>`;
            case 'password':
                return `<input id="${id}" class="cinput" style="width:360px" type="password" autocomplete="new-password" value="${esc(value ?? '')}" />`;
            case 'pings': {
                let rows = []; try { rows = JSON.parse(value || '[]') || []; } catch { }
                return `<div id="${id}">${rows.map(pingRow).join('')}</div>
                    <span class="cactiontext" onclick="$('#${id}').append(FeatureConfig.pingRow())">+ Thêm host</span>`;
            }
            default:
                return `<input id="${id}" class="cinput" style="width:${f.kind === 'ips' ? '100%' : '360px'}" value="${esc(value ?? '')}" />`;
        }
    }

    function read(feature, f) {
        const id = fieldId(feature, f.key);
        if (f.kind === 'bool') return $(`#${id}`).prop('checked') ? 'true' : 'false';
        if (f.kind === 'pings') {
            const arr = $(`#${id} .fc-ping`).map((_, r) => {
                const g = k => $(r).find(`[data-p="${k}"]`).val().trim();
                const o = { name: g('name'), host: g('host') };
                if (g('port')) o.port = Number(g('port'));
                return o.host ? o : null;
            }).get();
            return JSON.stringify(arr);
        }
        return String($(`#${id}`).val() ?? '').trim();
    }

    async function render(container, feature) {
        const def = DEFS[feature];
        const $c = $(container);
        if (def.fields.length === 0) {
            $c.html(`<div class="fc-wrap"><div class="fc-title">${esc(def.title)}</div><div class="text-muted">Chưa có cấu hình nào cho chức năng này.</div></div>`);
            return;
        }
        const res = await getData('/api/settings');
        if (!res || res === true) return;
        const byKey = {};
        (res.groups || []).forEach(g => (g.fields || []).forEach(x => { byKey[x.key] = x; }));
        st[feature] = { container, byKey };

        $c.html(`<div class="fc-wrap">
            <div class="fc-title">${esc(def.title)}</div>
            ${def.fields.map(f => `<div class="fc-field">
                <div class="fc-label">${esc(f.label)}</div>
                ${byKey[f.key] ? control(feature, f, byKey[f.key].value) : '<div class="text-muted">Chưa khởi tạo (khởi động lại ứng dụng để tạo cấu hình mặc định)</div>'}
                ${f.hint ? `<div class="fc-hint">${esc(f.hint)}</div>` : ''}</div>`).join('')}
            <button class="cbtn mt-3" onclick="FeatureConfig.save('${feature}')">Lưu cấu hình</button></div>`);
    }

    async function save(feature) {
        const def = DEFS[feature], s = st[feature];
        const values = {};
        for (const f of def.fields) {
            if (!s.byKey[f.key]) continue;
            const v = read(feature, f);
            if (f.kind === 'int' && v === '') { showMess(`Nhập giá trị cho "${f.label}"`, MsgStatus.ERROR); return; }
            values[f.key] = v;
        }
        const res = await putJsonData('/api/settings/values', { values });
        if (res) showMess('Đã lưu cấu hình', MsgStatus.SUCCESS);
    }

    // Trang chưa có sẵn tab: bọc nội dung hiện có thành tab chính + thêm tab Cấu hình
    function mount(feature, mainLabel) {
        const root = $('#fc-root');
        const main = $('<div id="fc-main" style="display:flex;flex-direction:column;flex:1;min-height:0"></div>').append(root.children());
        const bar = $(`<div class="fc-tabs"><button class="tab active" data-t="main">${esc(mainLabel)}</button><button class="tab" data-t="cfg">Cấu hình</button></div>`);
        const cfg = $('<div id="fc-config" style="display:none;flex:1;min-height:0;overflow:auto"></div>');
        root.append(bar, main, cfg);
        bar.on('click', 'button', function () {
            const t = $(this).data('t');
            bar.find('button').removeClass('active'); $(this).addClass('active');
            main.toggle(t === 'main'); cfg.toggle(t === 'cfg');
            if (t === 'cfg') render('#fc-config', feature);
        });
    }

    return { mount, render, save, pingRow };
})();
