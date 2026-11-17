let jobs = [];
let pageIndex = 1;
let pageSize = 50;
let totalPages = 1;
let totalItems = 0;
let key = null;
let searchDebounceId;
let statusPollingId;
let jobStatus = {};
let jobRunTriggers = {};
let curJob = null;

// Trạng thái run mới nhất của từng job: { [jobId]: { runId, status, startedAtUtc, finishedAtUtc, error, runnerId } }
// Giữ riêng để loadJobs() không làm mất trạng thái (tránh nút nhấp nháy)
let runStates = {};

const ACTIVE_STATUSES = ['Queued', 'Running', 'Cancelling'];
const isActive = s => ACTIVE_STATUSES.includes(s);

const columns = [
    { type: 'check' },
    { type: 'text', key: 'name', title: 'Tên tác vụ', w: '320px' },
    { type: 'text', key: 'jobType', title: 'Worker', w: '190px' },
    {
        key: 'schedule',
        title: 'Lịch chạy',
        w: '190px',
        changeByValue: rowData => ({ type: 'text', value: JobSchedule.renderCell(rowData) })
    },
    {
        key: 'status',
        title: 'Trạng thái',
        w: '130px',
        class: 'text-center',
        changeByValue: rowData => {
            const s = rowData['status'];
            let className = 'text-center';
            if (s == 'Succeeded') className += ' text-success';
            if (s == 'Failed' || s == 'TimedOut') className += ' text-danger';
            if (s == 'Cancelled') className += ' text-muted';

            const label = s ? (jobStatus[s] ?? s) : 'Chưa chạy';
            const spinner = (s == 'Running' || s == 'Cancelling')
                ? '<i class="fa-solid fa-spinner spin ms-1"></i>' : '';
            return {
                type: 'text',
                class: className,
                value: label + spinner
            };
        }
    },
    {
        key: 'live',
        title: 'Tiến độ',
        w: '200px',
        changeByValue: rowData => {
            const l = rowData['live'];
            if (!l || !isActive(rowData['status'])) return { type: 'text', value: '' };
            const pct = l.metrics?.percent;
            const bar = pct != null
                ? `<div class="progress" style="height:5px"><div class="progress-bar" style="width:${Math.min(100, Math.max(0, pct))}%"></div></div>`
                : '';
            return { type: 'text', value: `<div style="font-size:12px">${esc(l.message ?? '')}</div>${bar}` };
        }
    },
    { type: 'action-view' },
    { type: 'action-history', title: 'Lịch sử', actionIcon: '<i class="fa-solid fa-clock-rotate-left text-secondary"></i>' },
    {
        title: 'Action',
        w: '30px',
        changeByValue: rowData => {
            if (isActive(rowData['status'])) {
                return {
                    type: 'action-cancel',
                    value: '<i class="fa-solid fa-stop text-danger"></i>',
                    class: 'action text-center opacity-hover'
                };
            }
            return {
                type: 'action-play',
                value: '<i class="fa-solid fa-play text-success"></i>',
                class: 'action text-center opacity-hover'
            };
        }
    },
    { type: 'action-duplidate', title: 'Copy', actionIcon: '<i class="fa-regular fa-copy"></i>' },
    { type: 'action-edit' },
    { type: 'action-remove' }
];

$(document).ready(() => {
    initData().then(() => {
        loadJobs();
        // Liên kết từ trang thống kê: /admin/jobs?history={jobId}&run={runId}&name=...
        const p = new URLSearchParams(location.search);
        if (p.get('history')) {
            JobRuns.open({ id: p.get('history'), name: p.get('name') || 'Tác vụ' }, jobStatus, jobRunTriggers, p.get('run'));
        }
    });
    startRealtime();
});

async function initData() {
    const enums = await getEnums();
    jobStatus = enums['jobStatus'] || {};
    jobRunTriggers = enums['jobRunTriggers'] || {};
    await JobSchedule.init();           // lấy múi giờ server để hiển thị giờ chạy cho đúng
}

// ---------- Trạng thái run ----------

const FINAL_STATUSES = ['Succeeded', 'Failed', 'Cancelled', 'TimedOut'];
let renderTimerId = null;
let hub = null;

// Gắn trạng thái đã biết vào từng dòng job
function applyStates() {
    jobs.forEach(j => {
        const st = runStates[j.id];
        j.status = st?.status ?? null;
        j.run = st ?? null;
        j.live = st?.live ?? null;
        // Lịch chạy kế tiếp / lần chạy cuối do check-status trả về; sự kiện SignalR không có nên giữ giá trị cũ
        if (st && st.nextRunAtUtc !== undefined) j.nextRunAtUtc = st.nextRunAtUtc;
        if (st && st.lastRunAtUtc !== undefined) j.lastRunAtUtc = st.lastRunAtUtc;
    });
}

// Gom nhiều sự kiện dồn dập thành một lần vẽ lại bảng (tối đa 2 lần/giây)
function scheduleRender() {
    if (renderTimerId) return;
    renderTimerId = setTimeout(() => {
        renderTimerId = null;
        applyStates();
        if (!patchTable('list-jobs', columns, jobs)) updateTableUI();   // chỉ cập nhật ô thay đổi
    }, 500);
}

// Snapshot từ server (DB + dữ liệu live trong Redis)
async function refreshStatuses(ids) {
    if (!ids || ids.length == 0) return;
    const res = await postJsonData("/api/jobs/check-status", { jobIds: ids }, false);
    if (!res) return;
    for (const id in res.jobs) runStates[id] = res.jobs[id];
    applyStates();
    if (!patchTable('list-jobs', columns, jobs)) updateTableUI();
}

// Sự kiện đổi trạng thái: { runId, jobId, status, tsUtc }
function onRunStatus(e) {
    const cur = runStates[e.jobId];
    const isNewRun = !cur || cur.runId !== e.runId;

    // Sự kiện active đến muộn sau khi run đã kết thúc: bỏ qua
    if (!isNewRun && FINAL_STATUSES.includes(cur.status) && !FINAL_STATUSES.includes(e.status)) return;

    if (isNewRun) {
        runStates[e.jobId] = { runId: e.runId, status: e.status, live: null, nextRunAtUtc: cur?.nextRunAtUtc, lastRunAtUtc: cur?.lastRunAtUtc };
    } else {
        cur.status = e.status;
        if (FINAL_STATUSES.includes(e.status)) cur.live = null;
    }
    scheduleRender();

    // Run kết thúc: lấy thêm chi tiết (lỗi, thời gian) từ DB
    if (FINAL_STATUSES.includes(e.status)) refreshStatuses([e.jobId]);
}

// Dữ liệu sống: { runId, jobId, message, metrics, process, tsUtc }
function onRunLive(e) {
    const cur = runStates[e.jobId];
    if (cur && cur.runId === e.runId) {
        if (FINAL_STATUSES.includes(cur.status)) return;      // đã kết thúc, bỏ gói muộn
        cur.live = e;
        if (cur.status == 'Queued') cur.status = 'Running';
    } else if (!cur || FINAL_STATUSES.includes(cur.status)) {
        runStates[e.jobId] = { runId: e.runId, status: 'Running', live: e };   // lỡ sự kiện Queued
    } else {
        return;
    }
    scheduleRender();
}

async function startHub() {
    try {
        await hub.start();
        await refreshStatuses(jobs.map(j => j.id));           // bù các sự kiện đã lỡ
    } catch (err) {
        console.error('Kết nối SignalR lỗi, thử lại sau 10 giây', err);
        setTimeout(startHub, 10000);
    }
}

function startRealtime() {
    if (typeof signalR === 'undefined') {
        console.warn('Không tải được thư viện SignalR, chỉ dùng đồng bộ định kỳ');
    } else {
        hub = new signalR.HubConnectionBuilder()
            .withUrl('/hubs/jobs')
            .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
            .build();
        hub.on('RunStatus', onRunStatus);
        hub.on('RunLive', onRunLive);
        hub.onreconnected(() => refreshStatuses(jobs.map(j => j.id)));
        hub.onclose(() => setTimeout(startHub, 10000));
        startHub();
    }

    // Lưới an toàn: mỗi 15 giây đồng bộ lại từ server (bắt sự kiện lỡ, run do lịch tự động...)
    statusPollingId = setInterval(() => refreshStatuses(jobs.map(j => j.id)), 15000);
}

// ---------- Danh sách ----------

function onSeach(e) {
    key = e.target.value.trim() || null;
    clearTimeout(searchDebounceId);
    searchDebounceId = setTimeout(() => {
        pageIndex = 1;
        loadJobs();
    }, 400);
}

function updateTableUI() {
    renderTable("list-jobs",
        columns,
        jobs,
        pageIndex,
        pageSize,
        totalPages,
        totalItems,
        page => {
            pageIndex = page;
            loadJobs();
        },
        selectedIndexs => {

        },
        (idx, type) => {
            if (type == 'action-play') {
                startJob(jobs[idx]);
            }
            else if (type == 'action-cancel') {
                cancelJob(jobs[idx]);
            }
            else if (type == 'action-edit') {
                showEditJobDialog(idx);
            }
            else if (type == 'action-remove') {
                deleteJob(idx);
            }
            else if (type == 'action-duplidate') {
                duplicateJob(idx);
            }
            else if (type == 'action-view') {
                showViewJobDialog(idx);
            }
            else if (type == 'action-history') {
                showRunHistoryDialog(jobs[idx]);
            }
        }
    );
}

async function loadJobs() {
    var res = await postJsonData("/api/jobs/paging", {
        "pageIndex": pageIndex,
        "pageSize": pageSize,
        "sortBy": "LastModifiedAt",
        "isAsc": false,
        "search": key
    });

    if (res) {
        jobs = res.items;
        totalItems = res.totalItems;
        totalPages = res.totalPages;
        applyStates();          // dùng trạng thái đã có để không bị nhấp nháy
        updateTableUI();
        refreshStatuses(jobs.map(j => j.id));
    }
}

async function cancelJob(job) {
    const res = await postJsonData("/api/jobs/kill", {
        jobIds: [job.id]
    });
    if (res) {
        showMess(res.message);
        await refreshStatuses([job.id]);
    }
}

async function startJob(job) {
    const res = await postJsonData("/api/jobs/start", {
        jobIds: [job.id]
    });
    if (res) {
        showMess(res.message);
        await refreshStatuses([job.id]);
    }
}

// ---------- Form ----------

// Chỉ lấy các trường được phép sửa (bỏ trạng thái run, ngày tháng...)
function pickEditable(j) {
    return {
        name: j.name,
        description: j.description,
        jobType: j.jobType,
        payloadJson: j.payloadJson,
        cronExpression: j.cronExpression,
        isEnabled: j.isEnabled,
        allowConcurrent: j.allowConcurrent,
        timeoutSeconds: j.timeoutSeconds,
        maxRetries: j.maxRetries,
        retryDelaySeconds: j.retryDelaySeconds
    };
}

function showAddJobDialog() {
    showJobFormDialog();
}

function showEditJobDialog(index) {
    showJobFormDialog(index, false);
}

function showViewJobDialog(index) {
    showJobFormDialog(index, true);
}

// Nhân bản tác vụ từ tác vụ có sẵn (bản sao mặc định tắt chạy tự động)
function duplicateJob(index) {
    const original = jobs[index];
    if (!original) return;
    curJob = pickEditable(original);
    curJob.name = (curJob.name || '') + ' (Bản sao)';
    curJob.isEnabled = false;
    showJobFormDialog(null, false, true);
}

// Dialog form dùng chung cho Thêm mới, Sửa và Xem chi tiết
function showJobFormDialog(index = null, isView = false, isClone = false) {
    const isEdit = index !== null;
    const src = isEdit ? jobs[index] : null;

    if (!isClone) {
        curJob = isEdit
            ? { id: src.id, ...pickEditable(src) }
            : {
                isEnabled: true,
                allowConcurrent: false,
                maxRetries: 0,
                retryDelaySeconds: 30
            };
    }

    const title = isView ? 'Chi tiết tác vụ' : (isEdit ? 'Cập nhật tác vụ' : 'Tạo mới tác vụ');
    const disabled = isView ? 'disabled' : '';
    const fmt = dt => dt ? utcStringToLocalHHmm(dt) : '--';

    const run = src?.run;

    const bodyHtml = `
        <div class="d-flex flex-column gap-2" style="max-height: 75vh; overflow-y: auto; padding-right: 4px;">
            <!-- Khối 1: Thông tin cơ bản -->
            <div class="border-bottom pb-2">
                <div class="fw-bold mb-1"><i class="fa-solid fa-circle-info me-1"></i>Thông tin cơ bản</div>
                <div class="d-flex flex-column gap-1">
                    <label>Tên tác vụ <span class="text-danger">*</span></label>
                    <input name="name" class="cinput" placeholder="Nhập tên tác vụ" value="${esc(curJob.name)}" ${disabled} oninput="mapToProperty(event, curJob, 'name')"/>

                    <label class="mt-1">Mô tả</label>
                    <input name="description" class="cinput" placeholder="Mô tả ngắn" value="${esc(curJob.description)}" ${disabled} oninput="mapToProperty(event, curJob, 'description')"/>

                    <label class="mt-1">Loại tác vụ (tên Worker) <span class="text-danger">*</span></label>
                    <div id="worker-box"></div>
                </div>
            </div>

            <!-- Khối 2: Lịch trình -->
            <div class="border-bottom pb-2">
                <div class="fw-bold mb-1"><i class="fa-solid fa-clock me-1"></i>Lịch trình</div>
                <div class="d-flex gap-4 my-1">
                    <label class="d-flex align-items-center gap-1 cursor-pointer">
                        <input name="isEnabled" type="checkbox" ${curJob.isEnabled ? 'checked' : ''} ${disabled} onchange="mapToProperty(event, curJob, 'isEnabled')"/> Bật lịch chạy tự động
                    </label>
                    <label class="d-flex align-items-center gap-1 cursor-pointer">
                        <input name="allowConcurrent" type="checkbox" ${curJob.allowConcurrent ? 'checked' : ''} ${disabled} onchange="mapToProperty(event, curJob, 'allowConcurrent')"/> Cho phép chạy chồng
                    </label>
                </div>
                <div id="schedule-box" class="mt-1"></div>
            </div>

            <!-- Khối 3: Thử lại & Timeout -->
            <div class="border-bottom pb-2">
                <div class="fw-bold mb-1"><i class="fa-solid fa-shield-halved me-1"></i>Xử lý lỗi & Timeout</div>
                <div class="row g-2 mt-1">
                    <div class="col-4">
                        <label>Số lần thử lại</label>
                        <input name="maxRetries" type="number" min="0" class="cinput" value="${curJob.maxRetries ?? 0}" ${disabled} oninput="mapToProperty(event, curJob, 'maxRetries')"/>
                    </div>
                    <div class="col-4">
                        <label>Độ trễ retry (giây)</label>
                        <input name="retryDelaySeconds" type="number" min="0" class="cinput" placeholder="30" value="${curJob.retryDelaySeconds ?? ''}" ${disabled} oninput="mapToProperty(event, curJob, 'retryDelaySeconds')"/>
                    </div>
                    <div class="col-4">
                        <label>Timeout (giây)</label>
                        <input name="timeoutSeconds" type="number" min="0" class="cinput" placeholder="Không giới hạn" value="${curJob.timeoutSeconds ?? ''}" ${disabled} oninput="mapToProperty(event, curJob, 'timeoutSeconds')"/>
                    </div>
                </div>
            </div>

            <!-- Khối 4: Tham số JSON -->
            <div>
                <div class="fw-bold mb-1"><i class="fa-solid fa-code me-1"></i>Tham số Worker - nâng cao (JSON)</div>
                <textarea name="payloadJson" rows="3" class="cinput w-100" style="resize: vertical; font-family: monospace;" placeholder='{"key": "value"}' ${disabled} oninput="mapToProperty(event, curJob, 'payloadJson')">${esc(curJob.payloadJson)}</textarea>
            </div>

            ${isView ? `
            <!-- Khối 5: Lần chạy gần nhất (chỉ hiện khi xem chi tiết) -->
            <div class="border-top pt-2">
                <div class="fw-bold mb-1"><i class="fa-solid fa-chart-line me-1"></i>Lần chạy gần nhất</div>
                <div class="row g-2 text-muted" style="font-size: 13px;">
                    <div class="col-6">Trạng thái: <b>${run?.status ? esc(jobStatus[run.status] ?? run.status) : 'Chưa chạy'}</b></div>
                    <div class="col-6">Runner: <b>${esc(run?.runnerId) || '--'}</b></div>
                    ${run?.live ? `
                    <div class="col-12">Message: <b>${esc(run.live.message ?? '--')}</b></div>
                    <div class="col-12">Chỉ số: <b>${esc(Object.entries(run.live.metrics ?? {}).map(([k, v]) => `${k} = ${v}`).join(', ') || '--')}</b></div>
                    <div class="col-12">Tài nguyên runner: <b>CPU ${run.live.process?.cpuPercent ?? '--'}% · RAM ${run.live.process?.workingSetMb ?? '--'} MB · ${run.live.process?.threads ?? '--'} thread</b></div>
                    ` : ''}
                    <div class="col-6">Bắt đầu: <b>${fmt(run?.startedAtUtc)}</b></div>
                    <div class="col-6">Kết thúc: <b>${fmt(run?.finishedAtUtc)}</b></div>
                    <div class="col-6">Lần chạy cuối của job: <b>${fmt(src?.lastRunAtUtc)}</b></div>
                    <div class="col-6">Lần chạy kế tiếp: <b>${fmt(src?.nextRunAtUtc)}</b></div>
                    ${run?.error ? `
                    <div class="col-12 mt-1">
                        <label class="text-danger fw-bold">Chi tiết lỗi:</label>
                        <pre class="bg-light p-2 border rounded text-danger" style="font-size: 11px; max-height: 120px; overflow-y: auto; font-family: monospace;">${esc(run.error)}</pre>
                    </div>` : ''}
                </div>
            </div>
            ` : ''}
        </div>
    `;

    const actions = [];
    if (!isView) {
        actions.push({
            text: 'Lưu tác vụ',
            class: 'btnSave',
            onClick: async (e, d) => {
                const success = await saveOrUpdateJob(d);
                if (success) {
                    d.remove();
                }
            }
        });
    }

    if (isView && src) {
        actions.push({
            text: 'Lịch sử chạy',
            onClick: (e, d) => {
                d.remove();
                curJob = null;
                showRunHistoryDialog(src);
            }
        });
    }

    const dlg = showDialog(
        title,
        bodyHtml,
        actions,
        () => { curJob = null; },
        '580px'
    );

    // Bộ chọn lịch chạy (tự sinh biểu thức cron vào curJob.cronExpression)
    JobSchedule.mount(dlg.find('#schedule-box'), curJob, isView);

    // Danh sách worker do runner khai báo (kèm form tham số)
    JobWorkers.mount(dlg.find('#worker-box'), curJob, isView);
}

// Lưu hoặc cập nhật tác vụ
async function saveOrUpdateJob(dialog) {
    if (!curJob.name || !curJob.name.trim()) {
        showMess("Vui lòng nhập tên tác vụ", MsgStatus.ERROR);
        return false;
    }
    if (!curJob.jobType || !curJob.jobType.trim()) {
        showMess("Vui lòng nhập loại tác vụ (tên Worker)", MsgStatus.ERROR);
        return false;
    }

    const workerError = JobWorkers.validate();
    if (workerError) {
        showMess(workerError, MsgStatus.ERROR);
        return false;
    }

    // Kiểm tra tham số JSON
    if (curJob.payloadJson && curJob.payloadJson.trim()) {
        try {
            JSON.parse(curJob.payloadJson);
        } catch {
            showMess("Tham số Worker phải là chuỗi JSON hợp lệ", MsgStatus.ERROR);
            return false;
        }
    } else {
        curJob.payloadJson = null;
    }

    // Kiểm tra lịch chạy (bộ chọn lịch tự kiểm tra; server kiểm tra lại biểu thức cron khi lưu)
    const scheduleError = JobSchedule.validate();
    if (scheduleError) {
        showMess(scheduleError, MsgStatus.ERROR);
        return false;
    }
    const cron = curJob.cronExpression ? curJob.cronExpression.trim() : '';

    // Chuẩn hóa dữ liệu gửi lên API
    const body = {
        ...pickEditable(curJob),
        name: curJob.name.trim(),
        jobType: curJob.jobType.trim(),
        description: curJob.description ? curJob.description.trim() : null,
        cronExpression: cron || null,
        isEnabled: !!curJob.isEnabled,
        allowConcurrent: !!curJob.allowConcurrent,
        maxRetries: parseInt(curJob.maxRetries) || 0,
        retryDelaySeconds: curJob.retryDelaySeconds !== '' && curJob.retryDelaySeconds != null
            ? parseInt(curJob.retryDelaySeconds) : 30,
        timeoutSeconds: curJob.timeoutSeconds ? parseInt(curJob.timeoutSeconds) : null
    };

    if (curJob.id) {
        // Cập nhật tác vụ
        const res = await putJsonData("/api/jobs", { id: curJob.id, ...body });
        if (res) {
            showMess("Cập nhật tác vụ thành công", MsgStatus.SUCCESS);
            loadJobs();
            return true;
        }
    } else {
        // Tạo mới tác vụ
        const res = await postJsonData("/api/jobs", body);
        if (res) {
            showMess("Tạo tác vụ mới thành công", MsgStatus.SUCCESS);
            pageIndex = 1;
            loadJobs();
            return true;
        }
    }
    return false;
}

// Xóa tác vụ sau khi xác nhận
function deleteJob(index) {
    const job = jobs[index];
    if (!job) return;
    showConfirm(`Bạn có chắc chắn muốn xóa tác vụ <b>${esc(job.name)}</b> không?`, async () => {
        const res = await deleteJsonData('/api/jobs', { deleteIds: [job.id] });
        if (res) {
            showMess('Xóa tác vụ thành công', MsgStatus.SUCCESS);
            loadJobs();
        }
    }, 'Xác nhận xóa');
}
