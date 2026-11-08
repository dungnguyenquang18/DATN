// Lịch sử các lần chạy của một job + xem log từng lần chạy (log của run đang chạy tự cập nhật theo thời gian thực).
const JobRuns = (() => {
    const LIST_REFRESH_MS = 5000;
    const LOG_POLL_MS = 1500;
    const MAX_LOG_LINES = 5000;
    const MAX_LOG_CHARS = 5 * 1024 * 1024;

    const h = esc;

    const ACTIVE = ['Queued', 'Running', 'Cancelling'];
    const statusClass = s =>
        s === 'Succeeded' ? 'text-success'
            : (s === 'Failed' || s === 'TimedOut') ? 'text-danger'
                : s === 'Cancelled' ? 'text-muted'
                    : 'text-primary';

    const LEVEL_COLOR = { INF: '#c9d1d9', WRN: '#e3b341', ERR: '#ff7b72' };

    function fmtDateTime(utc) {
        if (!utc) return '--';
        return parseUtc(utc).toLocaleString('vi-VN', {
            day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit', second: '2-digit', hour12: false
        });
    }

    function fmtDuration(totalSeconds) {
        if (totalSeconds == null || !Number.isFinite(totalSeconds)) return '--';
        const s = Math.round(totalSeconds);
        if (s < 60) return `${s} giây`;
        const m = Math.floor(s / 60);
        if (m < 60) return `${m} phút ${s % 60} giây`;
        return `${Math.floor(m / 60)} giờ ${m % 60} phút`;
    }

    function open(job, statusNames, triggerNames, selectRunId = null) {
        const st = {
            job, statusNames: statusNames || {}, triggerNames: triggerNames || {},
            page: 1, pageSize: 20, totalPages: 1, totalItems: 0, filter: '',
            runs: [], selectedId: null, selectedRun: null, pendingSelect: selectRunId,
            offset: -1, firstChunk: true, logText: '', logTimer: null, listTimer: null, loadingList: false
        };

        const statusOptions = Object.entries(st.statusNames)
            .map(([k, v]) => `<option value="${h(k)}">${h(v)}</option>`).join('');

        const body = `
            <div style="display:flex;gap:12px;height:68vh;min-height:360px">
                <div style="width:360px;flex:none;display:flex;flex-direction:column;border-right:1px solid #e5e5e5;padding-right:10px;min-height:0">
                    <div class="d-flex gap-2 align-items-center mb-2">
                        <select class="cinput jr-filter" style="flex:1">
                            <option value="">Tất cả trạng thái</option>${statusOptions}
                        </select>
                        <button class="cbtn jr-reload" title="Tải lại"><i class="fa-solid fa-rotate"></i></button>
                    </div>
                    <div class="jr-list" style="flex:1;overflow-y:auto;min-height:0"></div>
                    <div class="jr-pager d-flex justify-content-between align-items-center pt-2" style="font-size:12px"></div>
                </div>
                <div style="flex:1;min-width:0;display:flex;flex-direction:column;min-height:0">
                    <div class="jr-info" style="font-size:13px;margin-bottom:6px"></div>
                    <div class="d-flex gap-3 align-items-center mb-1" style="font-size:12px">
                        <label class="d-flex align-items-center gap-1" style="cursor:pointer">
                            <input type="checkbox" class="jr-autoscroll" checked/> Tự cuộn xuống cuối
                        </label>
                        <span class="jr-live text-muted"></span>
                        <span class="flex-fill"></span>
                        <a href="#" class="jr-copy">Sao chép</a>
                        <a href="#" class="jr-download">Tải về</a>
                    </div>
                    <div class="jr-log" style="flex:1;min-height:0;overflow:auto;background:#0d1117;color:#c9d1d9;font:12px/1.55 Consolas,Menlo,monospace;padding:8px;border-radius:6px;white-space:pre-wrap;word-break:break-all"></div>
                </div>
            </div>`;

        const dlg = showDialog(`Lịch sử chạy - ${h(job.name)}`, body, [], () => stop(), 'min(1040px, 96vw)');
        st.dlg = dlg;
        const $list = dlg.find('.jr-list');
        const $log = dlg.find('.jr-log');
        const alive = () => document.body.contains(dlg[0]);

        function stop() {
            clearTimeout(st.logTimer);
            clearInterval(st.listTimer);
            st.stopped = true;
        }

        // ---------- Danh sách các lần chạy ----------

        async function loadList() {
            if (st.stopped || st.loadingList) return;
            if (!alive()) { stop(); return; }
            st.loadingList = true;
            const res = await postJsonData(`/api/jobs/${job.id}/runs`,
                { pageIndex: st.page, pageSize: st.pageSize, status: st.filter || null }, false);
            st.loadingList = false;
            if (!res || st.stopped || !alive()) return;

            st.runs = res.items || [];
            st.totalPages = Math.max(1, res.totalPages || 1);
            st.totalItems = res.totalItems || 0;
            if (st.selectedId) {
                const cur = st.runs.find(r => r.id === st.selectedId);
                if (cur) st.selectedRun = cur;
            }
            renderList();
            renderInfo();

            if (st.pendingSelect) {                       // mở từ liên kết: chọn đúng lần chạy được chỉ định
                const id = st.pendingSelect;
                st.pendingSelect = null;
                selectRun(id);
            } else if (!st.selectedId && st.runs.length) selectRun(st.runs[0].id);
        }

        function runLabel(s) { return st.statusNames[s] ?? s; }

        function renderList() {
            const scrollTop = $list.scrollTop();
            if (!st.runs.length) {
                $list.html(`<div class="text-muted fst-italic text-center p-3">${st.filter ? 'Không có lần chạy nào khớp bộ lọc' : 'Tác vụ này chưa chạy lần nào'}</div>`);
            } else {
                $list.html(st.runs.map(r => {
                    const active = ACTIVE.includes(r.status);
                    const spinner = (r.status === 'Running' || r.status === 'Cancelling') ? ' <i class="fa-solid fa-spinner spin"></i>' : '';
                    const startedMs = r.startedAtUtc ? parseUtc(r.startedAtUtc).getTime() : null;
                    const duration = r.durationSeconds != null
                        ? fmtDuration(r.durationSeconds)
                        : (active && startedMs ? `đã chạy ${fmtDuration((Date.now() - startedMs) / 1000)}` : '--');
                    const selected = r.id === st.selectedId;
                    return `
                        <div class="jr-item" data-id="${r.id}" style="padding:6px 8px;border-radius:6px;cursor:pointer;border:1px solid ${selected ? '#b6d4fe' : 'transparent'};background:${selected ? '#eef5ff' : 'transparent'}">
                            <div class="d-flex justify-content-between">
                                <b class="${statusClass(r.status)}">${h(runLabel(r.status))}${spinner}</b>
                                <span class="text-muted" style="font-size:12px">${fmtDateTime(r.startedAtUtc || r.createdAt)}</span>
                            </div>
                            <div class="text-muted" style="font-size:12px">
                                ${h(st.triggerNames[r.trigger] ?? r.trigger)}${r.attemptNo > 1 ? ` · lần thử ${r.attemptNo}` : ''} · ${h(duration)}
                            </div>
                        </div>`;
                }).join(''));
                $list.scrollTop(scrollTop);
            }

            dlg.find('.jr-pager').html(`
                <span class="text-muted">Tổng ${st.totalItems} lần chạy</span>
                <span class="d-flex gap-2 align-items-center">
                    <a href="#" class="jr-prev ${st.page <= 1 ? 'd-none' : ''}">Trước</a>
                    <span>${st.page}/${st.totalPages}</span>
                    <a href="#" class="jr-next ${st.page >= st.totalPages ? 'd-none' : ''}">Sau</a>
                </span>`);
        }

        function renderInfo() {
            const r = st.selectedRun;
            const box = dlg.find('.jr-info');
            if (!r) { box.html('<span class="text-muted">Chọn một lần chạy ở bên trái để xem log</span>'); return; }

            box.html(`
                <div><b class="${statusClass(r.status)}">${h(runLabel(r.status))}</b>
                    <span class="text-muted"> · ${h(st.triggerNames[r.trigger] ?? r.trigger)}${r.attemptNo > 1 ? ` · lần thử ${r.attemptNo}` : ''}</span></div>
                <div class="text-muted" style="font-size:12px">
                    Bắt đầu: ${fmtDateTime(r.startedAtUtc)} · Kết thúc: ${fmtDateTime(r.finishedAtUtc)}
                    · Thời gian chạy: ${fmtDuration(r.durationSeconds)} · Runner: ${h(r.runnerId || '--')}
                </div>
                ${r.error ? `<div class="text-danger mt-1" style="font-size:12px;max-height:56px;overflow:auto;white-space:pre-wrap;word-break:break-all">${h(r.error)}</div>` : ''}`);
        }

        // ---------- Log ----------

        function selectRun(id) {
            clearTimeout(st.logTimer);
            st.selectedId = id;
            st.selectedRun = st.runs.find(r => r.id === id) || null;
            st.offset = -1;
            st.firstChunk = true;
            st.logText = '';
            $log.empty();
            renderList();
            renderInfo();
            pollLog(id);
        }

        function formatLine(line) {
            const m = /^(\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?Z) \[(INF|WRN|ERR)\] (.*)$/.exec(line);
            if (m) {
                const t = new Date(m[1]).toLocaleTimeString('vi-VN', { hour12: false });
                return `<div><span style="color:#8b949e">${t}</span> <span style="color:${LEVEL_COLOR[m[2]]}">${h(m[3])}</span></div>`;
            }
            return `<div style="color:#8b949e">${h(line)}</div>`;      // dòng nối tiếp (stack trace...)
        }

        function appendLog(text) {
            if (!text) return;
            const lines = text.split('\n');
            if (lines[lines.length - 1] === '') lines.pop();

            const stick = dlg.find('.jr-autoscroll').prop('checked');
            $log[0].insertAdjacentHTML('beforeend', lines.map(formatLine).join(''));
            while ($log[0].childElementCount > MAX_LOG_LINES) $log[0].firstElementChild.remove();
            if (stick) $log.scrollTop($log[0].scrollHeight);

            st.logText += text;
            if (st.logText.length > MAX_LOG_CHARS) st.logText = st.logText.slice(-MAX_LOG_CHARS);
        }

        async function pollLog(id) {
            if (st.stopped || id !== st.selectedId) return;
            if (!alive()) { stop(); return; }

            const res = await callApi(`/api/jobs/runs/${id}/log?offset=${st.offset}`, 'GET');
            if (st.stopped || id !== st.selectedId || !alive()) return;       // đã chọn run khác hoặc đóng dialog

            if (!res) {
                dlg.find('.jr-live').text('Không tải được log, đang thử lại...');
                st.logTimer = setTimeout(() => pollLog(id), 5000);
                return;
            }

            if (!res.exists) {
                if (st.firstChunk) {
                    $log.html(`<div style="color:#8b949e">${res.isActive
                        ? 'Lần chạy này đang chờ runner nhận, chưa có log...'
                        : 'Không có log cho lần chạy này (log chưa được tạo, hoặc nằm trên máy runner khác).'}</div>`);
                }
            } else {
                if (st.firstChunk) {
                    $log.empty();
                    if (res.truncated) $log[0].insertAdjacentHTML('beforeend',
                        '<div style="color:#8b949e">… (log dài, chỉ hiển thị phần cuối)</div>');
                    if (!res.content && !res.isActive) $log.html('<div style="color:#8b949e">(log trống)</div>');
                    st.firstChunk = false;
                }
                appendLog(res.content);
                st.offset = res.nextOffset;
            }

            if (res.isActive) {
                dlg.find('.jr-live').html('<i class="fa-solid fa-spinner spin"></i> Đang cập nhật theo thời gian thực');
                st.logTimer = setTimeout(() => pollLog(id), LOG_POLL_MS);
            } else {
                dlg.find('.jr-live').text('Lần chạy đã kết thúc');
                loadList();           // cập nhật trạng thái cuối trong danh sách
            }
        }

        // ---------- Sự kiện ----------

        dlg.on('click', '.jr-item', function () { selectRun($(this).attr('data-id')); });
        dlg.on('change', '.jr-filter', function () { st.filter = this.value; st.page = 1; loadList(); });
        dlg.on('click', '.jr-reload', () => loadList());
        dlg.on('click', '.jr-prev', e => { e.preventDefault(); st.page = Math.max(1, st.page - 1); loadList(); });
        dlg.on('click', '.jr-next', e => { e.preventDefault(); st.page = Math.min(st.totalPages, st.page + 1); loadList(); });
        dlg.on('click', '.jr-copy', e => { e.preventDefault(); if (st.logText) copyToClipboard(st.logText); });
        dlg.on('click', '.jr-download', e => {
            e.preventDefault();
            if (!st.logText) return;
            const blob = new Blob([st.logText], { type: 'text/plain;charset=utf-8' });
            const a = document.createElement('a');
            a.href = URL.createObjectURL(blob);
            a.download = `${(job.name || 'job').replace(/[^\w\-]+/g, '_')}-run-${String(st.selectedId).slice(0, 8)}.log`;
            document.body.appendChild(a);
            a.click();
            a.remove();
            URL.revokeObjectURL(a.href);
        });

        st.listTimer = setInterval(loadList, LIST_REFRESH_MS);
        renderInfo();
        loadList();
    }

    return { open };
})();

function showRunHistoryDialog(job) {
    JobRuns.open(job, jobStatus, jobRunTriggers);
}
