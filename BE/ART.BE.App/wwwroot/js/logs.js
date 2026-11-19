// Màn "Nhật ký hệ thống": xem log App / nhật ký thao tác / log runner, nhảy tới thời điểm từ các trang thống kê,
// theo dõi trực tiếp, tải về, xem dung lượng và dọn log cũ.
const LogPage = (() => {
    const MAX_ROWS = 3000;
    const st = {
        sources: [], source: 'app', files: [], file: null,
        startOffset: 0, hasMore: false, nextOffset: 0, focusOffset: null, focusKey: null,
        hasNewer: false, busy: false, gen: 0
    };
    const num = n => Number(n || 0).toLocaleString('vi-VN');
    const fmtDt = utc => utc ? parseUtc(utc).toLocaleString('vi-VN', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit', hour12: false }) : '--';

    const levels = () => $('.lg-level:checked').map((_, e) => e.value).get();
    const levelParam = () => { const l = levels(); return l.length === 3 || l.length === 0 ? '' : l.join(','); };
    const qs = obj => Object.entries(obj).filter(([, v]) => v !== '' && v != null).map(([k, v]) => `${k}=${encodeURIComponent(v)}`).join('&');

    // ---------------- hiển thị (bảng, mới nhất ở trên cùng) ----------------
    const isAudit = () => st.source === 'audit';
    const COLS = () => isAudit()
        ? ['Thời gian', 'Mức', 'Người dùng', 'IP', 'Yêu cầu', 'Mã', 'ms']
        : ['Thời gian', 'Mức', 'Nguồn', 'Nội dung'];

    function timeText(e) {
        if (!e.time) return '';
        return isAudit() ? parseUtc(e.time).toLocaleString('vi-VN', { hour12: false }) : e.time;
    }

    function rowHtml(e) {
        const key = (e.time || '').substring(0, 19);
        const head = `<tr class="${e.level}${e.focus ? ' focus' : ''}" data-key="${esc(key)}"><td class="t">${esc(timeText(e))}</td><td class="lv-${e.level}"><span class="lg-lv-${e.level}">${e.level}</span></td>`;
        if (isAudit()) {
            let j = null; try { j = JSON.parse(e.raw); } catch { }
            if (j) return head + `<td>${esc(j.user || '')}</td><td>${esc(j.ip || '')}</td><td class="m">${esc(j.method || '')} ${esc(j.path || '')}${j.error ? ` <span class="lg-lv-ERR">${esc(j.error)}</span>` : ''}</td><td>${esc(j.status ?? '')}</td><td>${esc(j.ms ?? '')}</td></tr>`;
            return head + `<td colspan="5" class="m">${esc(e.message)}</td></tr>`;
        }
        const lines = e.message.split('\n');
        const msg = lines.length > 1
            ? `<details><summary>${esc(lines[0])}</summary><pre>${esc(lines.slice(1).join('\n'))}</pre></details>`
            : esc(lines[0]);
        return head + `<td>${esc(e.source || '')}</td><td class="m">${msg}</td></tr>`;
    }

    // entries: thứ tự cũ -> mới (từ máy chủ); hiển thị đảo lại để mới nhất ở trên
    function setRows(entries, where) {
        const html = [...entries].reverse().map(rowHtml).join('');
        const $tb = $('#lg-tbody'), el = $('#lg-log')[0];
        if (where === 'top') {
            const prevH = el.scrollHeight, prevTop = el.scrollTop;
            $tb.prepend(html);
            if (prevTop > 30) el.scrollTop = prevTop + (el.scrollHeight - prevH);   // đang đọc phía dưới: giữ nguyên vị trí
        } else {
            $tb.append(html);
        }
        while ($tb.children().length > MAX_ROWS) $tb.children().last().remove();
    }

    function frame() {
        $('#lg-log').html(`<div class="lg-more lg-top"></div>
            <table class="lg-t"><thead><tr>${COLS().map(c => `<th>${c}</th>`).join('')}</tr></thead><tbody id="lg-tbody"></tbody></table>
            <div class="lg-more lg-bottom"></div>`);
        updateMore();
    }

    function updateMore() {
        $('#lg-log .lg-top').html(st.hasNewer ? '<a onclick="LogPage.newer()">▲ Tải thêm bản ghi mới hơn</a>' : '');
        $('#lg-log .lg-bottom').html(st.hasMore ? '<a onclick="LogPage.older()">▼ Tải thêm bản ghi cũ hơn</a>' : '<span>— hết (đầu file) —</span>');
    }

    // ---------------- tải dữ liệu ----------------
    const baseQuery = () => ({ source: st.source, file: st.file, level: levelParam(), q: $('#lg-q').val().trim() });

    async function loadTail() {
        const gen = ++st.gen;
        const res = await getData(`/api/logs/read?${qs({ ...baseQuery(), take: 300 })}`);
        if (!res || res === true || gen !== st.gen) return;
        st.startOffset = res.startOffset; st.hasMore = res.hasMore; st.nextOffset = res.length; st.hasNewer = false;
        frame();
        setRows(res.entries);
        $('#lg-log')[0].scrollTop = 0;
        $('#lg-note').text(res.entries.length ? `${num(res.entries.length)} bản ghi mới nhất` : 'Không có bản ghi nào khớp bộ lọc');
    }

    // Mở quanh một thời điểm: đọc xuôi từ offset đã định vị rồi đánh dấu bản ghi đầu tiên không sớm hơn thời điểm đó
    async function loadAround() {
        const gen = ++st.gen;
        const res = await getData(`/api/logs/read?${qs({ ...baseQuery(), after: st.focusOffset })}`);
        if (!res || res === true || gen !== st.gen) return;
        st.startOffset = res.startOffset; st.hasMore = st.focusOffset > 0; st.nextOffset = res.nextOffset; st.hasNewer = res.nextOffset < res.length;
        frame();

        const idx = res.entries.findIndex(e => (e.time || '').substring(0, 19) >= st.focusKey);
        const fi = idx >= 0 ? idx : res.entries.length - 1;
        if (res.entries[fi]) res.entries[fi].focus = true;
        setRows(res.entries);

        const target = $('#lg-tbody tr.focus')[0];
        if (target) {
            const el = $('#lg-log')[0];
            el.scrollTop = Math.max(0, target.offsetTop - el.clientHeight / 3);
        }
        $('#lg-note').text(st.locateNote || `Quanh thời điểm cần xem (gần đúng). ${num(res.entries.length)} bản ghi`);
    }

    async function older() {
        if (!st.hasMore || st.busy) return;
        st.busy = true;
        const res = await getData(`/api/logs/read?${qs({ ...baseQuery(), before: st.startOffset, take: 300 })}`);
        st.busy = false;
        if (!res || res === true) return;
        st.startOffset = res.startOffset; st.hasMore = res.hasMore;
        updateMore();
        setRows(res.entries, 'bottom');
    }

    async function newer() {
        if (!st.hasNewer || st.busy) return;
        st.busy = true;
        const res = await getData(`/api/logs/read?${qs({ ...baseQuery(), after: st.nextOffset })}`);
        st.busy = false;
        if (!res || res === true) return;
        st.nextOffset = res.nextOffset; st.hasNewer = res.nextOffset < res.length;
        updateMore();
        if (res.entries.length) setRows(res.entries, 'top');
    }

    function reload() { if (!st.file) return; st.focusOffset != null ? loadAround() : loadTail(); }

    // Nhảy tới một thời điểm (UTC ISO): định vị file/offset rồi mở quanh đó
    async function openAt(atIso) {
        const loc = await getData(`/api/logs/locate?${qs({ source: st.source, at: atIso })}`);
        if (!loc || loc === true) return false;
        await loadFiles(loc.file);
        st.focusOffset = loc.offset; st.focusKey = loc.focusKey; st.locateNote = loc.note;
        loadAround();
        return true;
    }

    function jump() {
        const v = $('#lg-at').val();
        if (v) openAt(new Date(v).toISOString());
    }

    async function latest() {
        $('#lg-at').val('');
        st.focusOffset = null; st.focusKey = null; st.locateNote = null;
        await loadFiles();
        st.file ? loadTail() : $('#lg-log').html('<div class="lg-more">Chưa có file log</div>');
    }

    // ---------------- nguồn và file ----------------
    async function loadSources() {
        const res = await getData('/api/logs/sources');
        if (!res || res === true) return;
        st.sources = res;
        $('#lg-source').html(res.map(s => `<option value="${esc(s.id)}">${esc(s.name)}</option>`).join(''));
    }

    async function loadFiles(selectFile = null) {
        const res = await getData(`/api/logs/files?source=${encodeURIComponent(st.source)}`);
        if (!res || res === true) return;
        st.files = res;
        st.file = selectFile && res.some(f => f.name === selectFile) ? selectFile : (res[0]?.name ?? null);
        renderFiles();
    }

    function renderFiles() {
        $('#lg-files').html(st.files.map(f => `<div class="lg-file ${f.name === st.file ? 'active' : ''}" data-name="${esc(f.name)}">
            <div>${esc(f.name)}</div><div class="text-muted">${fmtBytes(f.size)} · ${fmtDt(f.modifiedUtc)}
            <a href="#" class="lg-del float-end" data-name="${esc(f.name)}" style="color:#e03131">xóa</a></div></div>`).join('')
            || '<div class="lg-more">Chưa có file log</div>');
        $('#lg-download').attr('href', st.file ? `/api/logs/download?${qs({ source: st.source, file: st.file })}` : '#');
    }

    async function setSource(id) {
        st.source = id; st.focusOffset = null; st.focusKey = null;
        await loadFiles();
        st.file ? loadTail() : $('#lg-log').html('<div class="lg-more">Nguồn này chưa có file log</div>');
    }

    // ---------------- Dung lượng và dọn dẹp ----------------
    async function loadStats() {
        const d = await getData('/api/logs/stats');
        if (!d || d === true) return;
        const rows = d.sources.map(s => `<tr><td>${esc(s.name)}</td><td>${num(s.files)}</td><td>${fmtBytes(s.bytes)}</td>
            <td>${s.oldestUtc ? fmtDt(s.oldestUtc) : '--'}</td>
            <td><input class="cinput" type="date" max="${todayStr()}" id="clean-${esc(s.id)}" />
            <button class="cbtn" onclick="LogPage.cleanup('${esc(s.id)}')">Dọn đến ngày này</button></td></tr>`).join('');
        const remote = d.jobLogsRemote
            ? (d.jobLogsRemote.error ? `lỗi: ${esc(d.jobLogsRemote.error)}` : `${fmtBytes(d.jobLogsRemote.bytes)} · ${num(d.jobLogsRemote.files)} file${d.jobLogsRemote.partial ? ' (ước tính, mới quét một phần)' : ''} · bucket ${esc(d.jobLogsRemote.bucket)}`)
            : 'chưa cấu hình MinIO';
        $('#lg-stats').html(`
            <h6>Log hệ thống</h6>
            <table class="lg-tbl"><thead><tr><th>Nguồn</th><th>Số file</th><th>Dung lượng</th><th>File cũ nhất</th><th>Dọn dẹp (từ ngày chọn về trước)</th></tr></thead><tbody>${rows}</tbody></table>
            <div class="text-muted mt-1" style="font-size:12px">${d.minioEnabled ? 'Log runner được runner tự đẩy lên MinIO mỗi phút.' : 'Chưa cấu hình MinIO nên chưa xem được log của runner.'} File đang được ghi trong 10 phút gần nhất không bị xóa.</div>
            <h6 class="mt-3">Log từng lần chạy job</h6>
            <table class="lg-tbl"><tbody>
              <tr><td style="width:220px">Trên máy chủ (còn sót)</td><td>${fmtBytes(d.jobLogsLocal.bytes)} · ${num(d.jobLogsLocal.files)} file</td></tr>
              <tr><td>Trên MinIO</td><td>${remote}</td></tr>
            </tbody></table>
            <div class="text-muted mt-1" style="font-size:12px">Dọn log job bằng worker JobRunCleanupWorker / LocalLogCleanupWorker ở trang Tác vụ.</div>`);
    }

    const todayStr = () => { const d = new Date(); return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`; };

    // Dọn từ hết ngày đã chọn (giờ địa phương) trở về quá khứ
    function cleanup(id) {
        const v = $(`#clean-${CSS.escape(id)}`).val();
        if (!v) { showMess('Chọn ngày cần dọn', MsgStatus.ERROR); return; }
        const [y, m, d] = v.split('-').map(Number);
        const before = new Date(y, m - 1, d + 1);          // 00:00 của ngày kế tiếp = hết ngày đã chọn
        showConfirm(`Xóa toàn bộ log của nguồn này từ hết ngày <b>${String(d).padStart(2, '0')}/${String(m).padStart(2, '0')}/${y}</b> trở về trước?`, async () => {
            const res = await postJsonData('/api/logs/cleanup', { source: id, beforeUtc: before.toISOString() });
            if (res && res !== true) { showMess(`Đã xóa ${res.deleted} file`, MsgStatus.SUCCESS); loadStats(); }
        });
    }

    function tab(name) {
        ['view', 'stats', 'config'].forEach(t => { $(`#tab-${t}`).toggleClass('active', t === name); $(`#pane-${t}`).toggle(t === name); });
        if (name === 'stats') loadStats();
        if (name === 'config') FeatureConfig.render('#pane-config', 'logs');
    }

    // ---------------- khởi tạo (đọc tham số liên kết) ----------------
    // /admin/logs?source=app|audit|runner:{tên}&at={thời điểm UTC ISO}&level=WRN,ERR&q=...
    $(document).ready(async () => {
        const p = new URLSearchParams(location.search);
        await loadSources();
        st.source = p.get('source') || 'app';
        if (!st.sources.some(s => s.id === st.source)) st.source = 'app';
        $('#lg-source').val(st.source);

        if (p.get('level')) { const set = p.get('level').split(','); $('.lg-level').each((_, e) => $(e).prop('checked', set.includes(e.value))); }
        if (p.get('q')) $('#lg-q').val(p.get('q'));

        const at = p.get('at');
        if (at && await openAt(at)) { bind(); return; }
        await loadFiles();
        st.file ? loadTail() : $('#lg-log').html('<div class="lg-more">Chưa có file log</div>');
        bind();
    });

    function bind() {
        $('#lg-files').on('click', '.lg-file', function (e) {
            if ($(e.target).hasClass('lg-del')) return;
            st.file = $(this).data('name'); st.focusOffset = null; st.focusKey = null;
            renderFiles(); loadTail();
        });
        $('#lg-files').on('click', '.lg-del', function (e) {
            e.preventDefault(); e.stopPropagation();
            const name = $(this).data('name');
            showConfirm(`Xóa file <b>${esc(name)}</b>?`, async () => {
                const res = await callApi(`/api/logs/files?${qs({ source: st.source, file: name })}`, 'DELETE');
                if (res) { await loadFiles(); st.file ? loadTail() : $('#lg-log').empty(); }
            });
        });
        $('.lg-level').on('change', reload);
        let t; $('#lg-q').on('input', () => { clearTimeout(t); t = setTimeout(reload, 350); });
    }

    return { tab, setSource, older, newer, jump, latest, refresh: reload, cleanup };
})();
