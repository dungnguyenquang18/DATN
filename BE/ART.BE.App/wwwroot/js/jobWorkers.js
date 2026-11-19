// Chọn Worker khi tạo/sửa tác vụ. Danh sách do các runner khai báo lúc chạy (GET /api/jobs/workers):
// mỗi worker có tên, mô tả và (tùy chọn) danh sách tham số. Có tham số thì dựng form nhập thay vì gõ JSON tay;
// giá trị được ghi vào job.payloadJson (ô JSON ở mục "Nâng cao" luôn phản ánh kết quả).
const JobWorkers = (function () {
    let catalog = [];
    let st = null;          // { job, box, isView, custom, extra }

    const typeOf = p => String(p.type || 'string').toLowerCase();
    const UNITS = [['m', 'phút'], ['h', 'giờ'], ['d', 'ngày']];

    async function mount(box, job, isView) {
        st = { job, box, isView, custom: false, extra: {} };
        box.html('<div class="text-muted" style="font-size:12px">Đang tải danh sách worker...</div>');
        const res = await callApi('/api/jobs/workers', 'GET');
        catalog = Array.isArray(res) ? res : [];
        if (!$.contains(document.documentElement, box[0])) return;      // dialog đã đóng
        render(false);
    }

    function currentWorker() {
        return catalog.find(w => w.name === st.job.jobType) || null;
    }

    function payloadObject(job) {
        try {
            const o = JSON.parse(job.payloadJson || '');
            return o && typeof o === 'object' && !Array.isArray(o) ? o : {};
        } catch { return {}; }
    }

    // ---------- khung chính ----------
    function render(applyDefaults) {
        const { job, box, isView } = st;
        const worker = currentWorker();
        const noCatalog = catalog.filter(w => w.online).length === 0;
        const unknownType = job.jobType && !worker;                      // loại cũ không còn trong danh mục
        const showCustom = st.custom || (unknownType && !isView) || (noCatalog && !worker && !isView);

        const options = catalog.map(w => {
            const label = (w.displayName && w.displayName !== w.name ? `${w.displayName} (${w.name})` : w.name) + (w.online ? '' : ' - chưa có runner');
            return `<option value="${esc(w.name)}" ${w.name === job.jobType && !showCustom ? 'selected' : ''}>${esc(label)}</option>`;
        }).join('');

        // Xem chi tiết mà loại worker không có trong danh mục (vd không tải được danh mục): vẫn hiện tên đã lưu
        const fallbackOption = isView && job.jobType && !worker
            ? `<option value="${esc(job.jobType)}" selected>${esc(job.jobType)}</option>` : '';

        box.html(`
            <select class="cselect w-100 jw-select" ${isView ? 'disabled' : ''}>
                <option value="">-- Chọn worker --</option>
                ${options}${fallbackOption}
                ${isView ? '' : `<option value="__custom" ${showCustom ? 'selected' : ''}>Khác (nhập tên tay)...</option>`}
            </select>
            ${showCustom ? `<input class="cinput w-100 mt-1 jw-custom" placeholder="Tên worker, ví dụ: TestWorker" value="${esc(job.jobType)}" ${isView ? 'disabled' : ''}/>` : ''}
            <div class="jw-info text-muted mt-1" style="font-size:12px"></div>
            <div class="jw-params"></div>`);

        renderInfo(worker, showCustom);
        renderParams(worker, applyDefaults);

        box.find('.jw-select').on('change', function () {
            const v = $(this).val();
            const prev = job.jobType;
            if (v === '__custom') { st.custom = true; job.jobType = ''; }
            else { st.custom = false; job.jobType = v; }
            if (prev !== job.jobType) setPayload(null);                    // đổi worker: bỏ tham số của worker cũ
            render(true);
        });
        box.find('.jw-custom').on('input', function () { job.jobType = this.value.trim(); });
    }

    function renderInfo(worker, showCustom) {
        const info = st.box.find('.jw-info');
        if (worker) {
            const lines = [];
            if (worker.description) lines.push(esc(worker.description));
            lines.push(worker.online
                ? `Runner: ${esc((worker.hosts || []).join(', '))}`
                : '<span class="text-danger">Chưa có runner nào đang khai báo worker này, tác vụ sẽ lỗi nếu chạy.</span>');
            info.html(lines.join('<br>'));
        } else if (showCustom && !st.isView) {
            info.html('Chưa có runner nào khai báo worker, nhập tên worker bằng tay. Danh sách tự cập nhật khi runner chạy.');
        } else {
            info.empty();
        }
    }

    // ---------- tham số ----------
    function setPayload(value) {
        st.job.payloadJson = value;
        st.box.closest('.dialog').find('textarea[name="payloadJson"]').val(value ?? '');
    }

    function coerce(p, raw) {
        if (raw === undefined || raw === null || raw === '') return undefined;
        const t = typeOf(p);
        if (t === 'number') { const n = Number(raw); return Number.isFinite(n) ? n : undefined; }
        if (t === 'bool') return raw === true || String(raw).toLowerCase() === 'true';
        return raw;
    }

    function parseDuration(v) {
        const m = /^(\d+)\s*([mhd])$/i.exec(String(v ?? '').trim());
        return m ? { num: m[1], unit: m[2].toLowerCase() } : { num: '', unit: 'd' };
    }

    function renderParams(worker, applyDefaults) {
        const host = st.box.find('.jw-params').empty();
        const params = worker?.parameters || [];
        if (params.length === 0) return;

        const current = payloadObject(st.job);
        const names = new Set(params.map(p => p.name));
        st.extra = {};
        Object.keys(current).forEach(k => { if (!names.has(k)) st.extra[k] = current[k]; });

        const dis = st.isView ? 'disabled' : '';
        const rows = params.map(p => {
            const t = typeOf(p);
            let v = current[p.name];
            if (v === undefined) v = coerce(p, p.default);
            const req = p.required ? ' <span class="text-danger">*</span>' : '';
            const help = p.help ? `<div class="text-muted" style="font-size:11px">${esc(p.help)}</div>` : '';
            let field = '';

            if (t === 'bool') {
                return `<label class="d-flex gap-2 align-items-center mt-1"><input type="checkbox" data-p="${esc(p.name)}" ${v ? 'checked' : ''} ${dis}/> ${esc(p.label)}</label>${help}`;
            }
            if (t === 'select') {
                const opts = (p.options || []).map(o => `<option value="${esc(o.value)}" ${String(v) === o.value ? 'selected' : ''}>${esc(o.label)}</option>`).join('');
                field = `<select class="cselect w-100" data-p="${esc(p.name)}" ${dis}><option value="">--</option>${opts}</select>`;
            } else if (t === 'duration') {
                const d = parseDuration(v);
                field = `<div class="d-flex gap-1">
                    <input type="number" min="1" class="cinput" style="width:110px" data-p="${esc(p.name)}" data-part="num" value="${esc(d.num)}" ${dis}/>
                    <select class="cselect" data-p="${esc(p.name)}" data-part="unit" ${dis}>
                        ${UNITS.map(([u, l]) => `<option value="${u}" ${d.unit === u ? 'selected' : ''}>${l}</option>`).join('')}
                    </select></div>`;
            } else if (t === 'number') {
                field = `<input type="number" step="any" class="cinput w-100" data-p="${esc(p.name)}" ${p.min != null ? `min="${p.min}"` : ''} ${p.max != null ? `max="${p.max}"` : ''} value="${esc(v ?? '')}" ${dis}/>`;
            } else {
                field = `<input class="cinput w-100" data-p="${esc(p.name)}" value="${esc(v ?? '')}" ${dis}/>`;
            }
            return `<div class="mt-1"><label>${esc(p.label)}${req}</label>${field}${help}</div>`;
        }).join('');

        host.html(`<div class="border-start ps-2 mt-2"><div class="fw-bold" style="font-size:13px">Tham số</div>${rows}</div>`);
        host.find('[data-p]').on('input change', () => collect(worker));

        // Chọn worker mới: ghi giá trị mặc định vào payload. Mở lại job cũ thì giữ nguyên payload đã lưu.
        if (applyDefaults) collect(worker);
    }

    // Đọc các ô nhập -> object -> job.payloadJson
    function readValues(worker) {
        const out = {};
        for (const p of worker.parameters || []) {
            const els = st.box.find(`[data-p="${CSS.escape(p.name)}"]`);
            if (els.length === 0) continue;
            const t = typeOf(p);
            let v;
            if (t === 'bool') v = els.prop('checked');
            else if (t === 'duration') {
                const num = els.filter('[data-part="num"]').val();
                const unit = els.filter('[data-part="unit"]').val();
                v = num ? `${num}${unit}` : undefined;
            }
            else v = coerce(p, els.val());
            if (v !== undefined) out[p.name] = v;
        }
        return out;
    }

    function collect(worker) {
        const obj = { ...st.extra, ...readValues(worker) };
        setPayload(Object.keys(obj).length ? JSON.stringify(obj) : null);
    }

    // Kiểm tra trước khi lưu: tham số bắt buộc, giới hạn số. Trả về thông báo lỗi hoặc null.
    function validate() {
        if (!st || st.isView) return null;
        const worker = currentWorker();
        if (!worker) return null;
        const values = readValues(worker);
        for (const p of worker.parameters || []) {
            const v = values[p.name];
            if (p.required && (v === undefined || v === '')) return `Vui lòng nhập "${p.label}"`;
            if (typeOf(p) === 'number' && v !== undefined) {
                if (p.min != null && v < p.min) return `"${p.label}" phải từ ${p.min} trở lên`;
                if (p.max != null && v > p.max) return `"${p.label}" không được vượt quá ${p.max}`;
            }
        }
        return null;
    }

    return { mount, validate };
})();
