// Lịch chạy thân thiện: người dùng chọn kiểu lặp (mỗi X phút, hằng ngày, hằng tuần...),
// hệ thống tự sinh biểu thức cron lưu xuống. Biểu thức cron có sẵn được đọc ngược lại thành lựa chọn dễ hiểu;
// biểu thức quá phức tạp thì rơi vào chế độ "Nâng cao".
const JobSchedule = (() => {
    const MINUTE_STEPS = [1, 2, 3, 4, 5, 6, 10, 12, 15, 20, 30];     // ước của 60: nhịp đều, không lệch ở đầu giờ
    const HOUR_STEPS = [1, 2, 3, 4, 6, 8, 12];                        // ước của 24
    const DAY_ORDER = [1, 2, 3, 4, 5, 6, 0];                          // Thứ 2 ... Chủ nhật (cron: 0 = Chủ nhật)
    const DAY_NAME = { 1: 'Thứ 2', 2: 'Thứ 3', 3: 'Thứ 4', 4: 'Thứ 5', 5: 'Thứ 6', 6: 'Thứ 7', 0: 'Chủ nhật' };
    const DAY_SHORT = { 1: 'T2', 2: 'T3', 3: 'T4', 4: 'T5', 5: 'T6', 6: 'T7', 0: 'CN' };

    const MODES = [
        ['manual', 'Không tự chạy (chỉ chạy khi bấm nút)'],
        ['interval-min', 'Lặp lại theo phút'],
        ['interval-hour', 'Lặp lại theo giờ'],
        ['daily', 'Hằng ngày'],
        ['weekly', 'Hằng tuần'],
        ['monthly', 'Hằng tháng'],
        ['advanced', 'Nâng cao (nhập biểu thức Cron)']
    ];

    let zoneName = 'UTC';       // múi giờ server dùng để hiểu giờ chạy
    let state = null;           // trạng thái của form đang mở

    const h = esc;
    const pad = n => String(n).padStart(2, '0');
    const hhmm = (hour, minute) => `${pad(hour)}:${pad(minute)}`;

    const defaults = () => ({
        mode: 'manual', minuteStep: 5, hourStep: 1, minute: 0,
        time: '08:00', days: [1, 2, 3, 4, 5], dom: '1', advanced: ''
    });

    // ---------- cron <-> mô hình ----------

    function splitTime(t) {
        const m = /^(\d{1,2}):(\d{2})/.exec(t || '');
        return m ? [parseInt(m[1]), parseInt(m[2])] : null;
    }

    // "1-5", "0,6", "1,3,5" -> [1,3,5]; sai định dạng -> null
    function expandDays(token) {
        const set = new Set();
        for (const part of token.split(',')) {
            const range = /^([0-7])-([0-7])$/.exec(part);
            if (range) {
                const a = +range[1], b = +range[2];
                if (a > b) return null;
                for (let d = a; d <= b; d++) set.add(d === 7 ? 0 : d);
            } else if (/^[0-7]$/.test(part)) {
                set.add(+part === 7 ? 0 : +part);
            } else return null;
        }
        return DAY_ORDER.filter(d => set.has(d));
    }

    function parse(cron) {
        const m = defaults();
        const c = (cron || '').trim().replace(/\s+/g, ' ');
        if (!c) return m;

        let r;
        if (c === '* * * * *') { m.mode = 'interval-min'; m.minuteStep = 1; return m; }
        if ((r = /^\*\/(\d+) \* \* \* \*$/.exec(c)) && MINUTE_STEPS.includes(+r[1])) {
            m.mode = 'interval-min'; m.minuteStep = +r[1]; return m;
        }
        if ((r = /^(\d{1,2}) \*\/(\d+) \* \* \*$/.exec(c)) && +r[1] < 60 && HOUR_STEPS.includes(+r[2])) {
            m.mode = 'interval-hour'; m.minute = +r[1]; m.hourStep = +r[2]; return m;
        }
        if ((r = /^(\d{1,2}) \* \* \* \*$/.exec(c)) && +r[1] < 60) {
            m.mode = 'interval-hour'; m.minute = +r[1]; m.hourStep = 1; return m;
        }
        if ((r = /^(\d{1,2}) (\d{1,2}) \* \* \*$/.exec(c)) && +r[1] < 60 && +r[2] < 24) {
            m.mode = 'daily'; m.time = hhmm(+r[2], +r[1]); return m;
        }
        if ((r = /^(\d{1,2}) (\d{1,2}) \* \* ([0-7](?:[-,][0-7])*)$/.exec(c)) && +r[1] < 60 && +r[2] < 24) {
            const days = expandDays(r[3]);
            if (days && days.length) { m.mode = 'weekly'; m.time = hhmm(+r[2], +r[1]); m.days = days; return m; }
        }
        if ((r = /^(\d{1,2}) (\d{1,2}) (\d{1,2}|L) \* \*$/.exec(c)) && +r[1] < 60 && +r[2] < 24 &&
            (r[3] === 'L' || (+r[3] >= 1 && +r[3] <= 31))) {
            m.mode = 'monthly'; m.time = hhmm(+r[2], +r[1]); m.dom = r[3]; return m;
        }

        m.mode = 'advanced';
        m.advanced = c;
        return m;
    }

    function build(m) {
        const t = splitTime(m.time);
        switch (m.mode) {
            case 'manual': return '';
            case 'interval-min':
                return m.minuteStep === 1 ? '* * * * *' : `*/${m.minuteStep} * * * *`;
            case 'interval-hour':
                return m.hourStep === 1 ? `${m.minute} * * * *` : `${m.minute} */${m.hourStep} * * *`;
            case 'daily':
                return t ? `${t[1]} ${t[0]} * * *` : '';
            case 'weekly': {
                if (!t || !m.days.length) return '';
                const days = DAY_ORDER.filter(d => m.days.includes(d));
                return `${t[1]} ${t[0]} * * ${days.length === 7 ? '*' : days.join(',')}`;
            }
            case 'monthly':
                return t ? `${t[1]} ${t[0]} ${m.dom} * *` : '';
            case 'advanced':
                return (m.advanced || '').trim();
        }
        return '';
    }

    // ---------- Mô tả bằng tiếng Việt ----------

    function describe(cron) {
        const m = parse(cron);
        const time = m.time;
        switch (m.mode) {
            case 'manual': return 'Chỉ chạy thủ công';
            case 'interval-min': return m.minuteStep === 1 ? 'Mỗi phút' : `Mỗi ${m.minuteStep} phút`;
            case 'interval-hour':
                return (m.hourStep === 1 ? 'Mỗi giờ' : `Mỗi ${m.hourStep} giờ`) + `, vào phút thứ ${m.minute}`;
            case 'daily': return `Hằng ngày lúc ${time}`;
            case 'weekly': {
                const key = m.days.join(',');
                if (m.days.length === 7) return `Hằng ngày lúc ${time}`;
                if (key === '1,2,3,4,5') return `Các ngày trong tuần (Thứ 2 – Thứ 6) lúc ${time}`;
                if (key === '6,0') return `Cuối tuần (Thứ 7, Chủ nhật) lúc ${time}`;
                return `Hằng tuần vào ${m.days.map(d => DAY_NAME[d]).join(', ')} lúc ${time}`;
            }
            case 'monthly':
                return m.dom === 'L'
                    ? `Ngày cuối mỗi tháng lúc ${time}`
                    : `Hằng tháng vào ngày ${m.dom} lúc ${time}`;
            default: return `Tùy chỉnh: ${m.advanced}`;
        }
    }

    // Thời điểm tuyệt đối hiển thị theo giờ trình duyệt (khớp các cột thời gian khác)
    function fmtLocal(utc) {
        return parseUtc(utc).toLocaleString('vi-VN', {
            day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit', hour12: false
        });
    }

    function fmtInZone(utc, withWeekday = false, withSecond = false) {
        const opts = {
            day: '2-digit', month: '2-digit', year: 'numeric',
            hour: '2-digit', minute: '2-digit', hour12: false
        };
        if (withWeekday) opts.weekday = 'short';
        if (withSecond) opts.second = '2-digit';
        try { return parseUtc(utc).toLocaleString('vi-VN', { ...opts, timeZone: zoneName }); }
        catch { return parseUtc(utc).toLocaleString('vi-VN', opts); }      // tên múi giờ lạ: dùng giờ trình duyệt
    }

    // Ô "Lịch chạy" trong bảng danh sách job: chỉ hiện lần chạy tiếp theo (mô tả lịch nằm ở tooltip)
    function renderCell(job) {
        if (!job.cronExpression) return '<span class="text-muted">Thủ công</span>';
        if (!job.isEnabled) return '<span class="text-muted">Đã tắt lịch</span>';
        if (!job.nextRunAtUtc) return '<span class="text-muted">--</span>';
        return `<span title="${h(describe(job.cronExpression))}">${h(fmtLocal(job.nextRunAtUtc))}</span>`;
    }

    // Lấy múi giờ server để hiển thị đúng giờ chạy
    async function init() {
        const res = await postJsonData('/api/jobs/cron-preview', { cron: '', count: 1 }, false);
        if (res && res.timeZone) zoneName = res.timeZone;
    }

    // ---------- Form chọn lịch ----------

    function detailHtml(m, disabled) {
        const dis = disabled ? 'disabled' : '';
        const style = 'style="width:auto"';
        const sel = (cls, options, value) =>
            `<select class="cinput ${cls}" ${style} ${dis}>${options.map(([v, t]) =>
                `<option value="${v}" ${String(v) === String(value) ? 'selected' : ''}>${t}</option>`).join('')}</select>`;

        switch (m.mode) {
            case 'interval-min':
                return `Mỗi ${sel('sch-minute-step', MINUTE_STEPS.map(n => [n, n]), m.minuteStep)} phút`;
            case 'interval-hour':
                return `Mỗi ${sel('sch-hour-step', HOUR_STEPS.map(n => [n, n]), m.hourStep)} giờ, vào phút thứ
                    <input type="number" min="0" max="59" class="cinput sch-minute" style="width:80px" value="${m.minute}" ${dis}/>`;
            case 'daily':
                return `Vào lúc <input type="time" class="cinput sch-time" ${style} value="${h(m.time)}" ${dis}/>`;
            case 'weekly':
                return `
                    <div class="d-flex flex-wrap gap-1 align-items-center">
                        ${DAY_ORDER.map(d => `
                            <label class="d-flex align-items-center gap-1" style="border:1px solid #ced4da;border-radius:14px;padding:2px 10px;cursor:pointer">
                                <input type="checkbox" class="sch-day" value="${d}" ${m.days.includes(d) ? 'checked' : ''} ${dis}/> ${DAY_SHORT[d]}
                            </label>`).join('')}
                    </div>
                    ${disabled ? '' : `
                    <div style="font-size:12px;width:100%">
                        Chọn nhanh:
                        <a href="#" class="sch-preset" data-days="1,2,3,4,5">Thứ 2 – Thứ 6</a> ·
                        <a href="#" class="sch-preset" data-days="6,0">Cuối tuần</a> ·
                        <a href="#" class="sch-preset" data-days="1,2,3,4,5,6,0">Mọi ngày</a>
                    </div>`}
                    <span>lúc</span> <input type="time" class="cinput sch-time" ${style} value="${h(m.time)}" ${dis}/>`;
            case 'monthly':
                return `Vào ngày ${sel('sch-dom',
                    [...Array.from({ length: 31 }, (_, i) => [String(i + 1), String(i + 1)]), ['L', 'cuối tháng']], m.dom)}
                    lúc <input type="time" class="cinput sch-time" ${style} value="${h(m.time)}" ${dis}/>
                    <div class="text-muted w-100" style="font-size:12px">Tháng nào không có ngày này thì bỏ qua tháng đó; chọn "cuối tháng" để chạy đúng ngày cuối mỗi tháng.</div>`;
            case 'advanced':
                return `<input class="cinput sch-adv" style="flex:1;min-width:220px;font-family:monospace" placeholder="Ví dụ: */5 * * * *" value="${h(m.advanced)}" ${dis}/>
                    <div class="text-muted w-100" style="font-size:12px">5 trường: <b>phút giờ ngày tháng thứ</b> (thêm 1 trường giây ở đầu nếu cần). Ví dụ <code>30 8 * * 1-5</code> = 08:30 từ Thứ 2 đến Thứ 6.</div>`;
            default:
                return '';
        }
    }

    function readControls() {
        const m = state.model;
        const box = state.container;
        const val = sel => box.find(sel).val();

        m.mode = val('.sch-mode');
        if (m.mode === 'interval-min') m.minuteStep = parseInt(val('.sch-minute-step')) || 1;
        if (m.mode === 'interval-hour') {
            m.hourStep = parseInt(val('.sch-hour-step')) || 1;
            const mi = parseInt(val('.sch-minute'));
            m.minute = Number.isFinite(mi) ? Math.min(59, Math.max(0, mi)) : 0;
        }
        if (['daily', 'weekly', 'monthly'].includes(m.mode)) m.time = val('.sch-time') || '';
        if (m.mode === 'weekly') {
            m.days = box.find('.sch-day:checked').map((_, el) => parseInt(el.value)).get();
        }
        if (m.mode === 'monthly') m.dom = val('.sch-dom') || '1';
        if (m.mode === 'advanced') m.advanced = val('.sch-adv') || '';
    }

    function localError(m) {
        if (['daily', 'weekly', 'monthly'].includes(m.mode) && !splitTime(m.time)) return 'Vui lòng chọn giờ chạy';
        if (m.mode === 'weekly' && !m.days.length) return 'Vui lòng chọn ít nhất một ngày trong tuần';
        if (m.mode === 'advanced') {
            const c = (m.advanced || '').trim();
            if (!c) return 'Vui lòng nhập biểu thức Cron, hoặc chọn "Không tự chạy"';
            const n = c.split(/\s+/).length;
            if (n < 5 || n > 6) return 'Biểu thức Cron cần 5 trường (ví dụ: */5 * * * *)';
        }
        return null;
    }

    function applyToJob() {
        const cron = build(state.model);
        state.job.cronExpression = cron || null;
    }

    let previewTimer = null;
    function schedulePreview() {
        clearTimeout(previewTimer);
        previewTimer = setTimeout(runPreview, 300);
    }

    function renderPreviewBase(extraHtml) {
        const m = state.model;
        const cron = build(m);
        state.container.find('.sch-preview').html(`
            <div><i class="fa-regular fa-calendar-check me-1"></i><b>${h(describe(cron))}</b>
                <span class="text-muted">(giờ ${h(zoneName)})</span></div>
            ${extraHtml || ''}`);
    }

    async function runPreview() {
        if (!state) return;
        const m = state.model;
        const box = state.container.find('.sch-preview');

        if (m.mode === 'manual') {
            state.invalid = false;
            box.html('<span class="text-muted"><i class="fa-regular fa-hand-pointer me-1"></i>Tác vụ chỉ chạy khi bạn bấm nút chạy.</span>');
            return;
        }
        const err = localError(m);
        if (err) {
            state.invalid = true;
            box.html(`<span class="text-danger">${h(err)}</span>`);
            return;
        }

        const cron = build(m);
        const seq = ++state.seq;
        renderPreviewBase('<div class="text-muted">Đang tính các lần chạy tiếp theo...</div>');

        const res = await postJsonData('/api/jobs/cron-preview', { cron, count: 5 }, false);
        if (!state || seq !== state.seq) return;          // đã đổi lựa chọn hoặc đóng form
        if (!res) { renderPreviewBase(''); return; }

        if (res.timeZone) zoneName = res.timeZone;
        if (!res.valid) {
            state.invalid = true;
            box.html(`<span class="text-danger"><i class="fa-solid fa-triangle-exclamation me-1"></i>Biểu thức Cron không hợp lệ: ${h(res.error || '')}</span>`);
            return;
        }
        state.invalid = false;

        const withSecond = cron.split(/\s+/).length === 6;
        const items = (res.next || []).map(t => `<li>${h(fmtInZone(t, true, withSecond))}</li>`).join('');
        renderPreviewBase(items
            ? `<div class="text-muted mt-1">Các lần chạy tiếp theo:</div><ul class="mb-0 ps-3">${items}</ul>`
            : '<div class="text-warning mt-1">Biểu thức này sẽ không chạy lần nào nữa.</div>');
    }

    function onChange(e) {
        const wasMode = state.model.mode;
        readControls();
        if (state.model.mode !== wasMode) {
            const m = state.model;
            if (m.mode === 'advanced' && !m.advanced) m.advanced = build({ ...m, mode: wasMode });   // giữ lại lịch vừa chọn để sửa tay
            state.container.find('.sch-detail').html(detailHtml(m, state.readOnly));
        }
        applyToJob();
        schedulePreview();
    }

    // Gắn bộ chọn lịch vào container; job.cronExpression được cập nhật liên tục theo lựa chọn
    function mount(container, job, readOnly = false) {
        state = {
            container, job, readOnly,
            model: parse(job.cronExpression),
            invalid: false,
            seq: 0
        };
        const m = state.model;

        container.html(`
            <div class="d-flex flex-column gap-2">
                <div class="d-flex align-items-center gap-2 flex-wrap">
                    <select class="cinput sch-mode" style="width:auto" ${readOnly ? 'disabled' : ''}>
                        ${MODES.map(([v, t]) => `<option value="${v}" ${v === m.mode ? 'selected' : ''}>${t}</option>`).join('')}
                    </select>
                </div>
                <div class="sch-detail d-flex align-items-center gap-2 flex-wrap">${detailHtml(m, readOnly)}</div>
                <div class="sch-preview p-2 rounded" style="background:#f6f8fa;font-size:13px"></div>
            </div>`);

        if (!readOnly) {
            container.on('change input', 'select, input', onChange);
            container.on('click', '.sch-preset', function (ev) {
                ev.preventDefault();
                const days = $(this).data('days').toString().split(',').map(Number);
                container.find('.sch-day').each((_, el) => { el.checked = days.includes(parseInt(el.value)); });
                onChange();
            });
        }
        runPreview();
    }

    // Trả về thông báo lỗi nếu lịch đang chọn chưa hợp lệ, ngược lại null
    function validate() {
        if (!state) return null;
        readControls();
        applyToJob();
        const err = localError(state.model);
        if (err) return err;
        if (state.invalid) return 'Biểu thức Cron không hợp lệ, vui lòng kiểm tra lại';
        return null;
    }

    return { init, mount, validate, describe, renderCell, parse, build };
})();
