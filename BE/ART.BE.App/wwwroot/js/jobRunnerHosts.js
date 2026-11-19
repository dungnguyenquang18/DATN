let hosts = [];
let pageIndex = 1;
let pageSize = 50;
let totalPages = 1;
let totalItems = 0;
let key = null;
let searchDebounceId;
let hostStatus = {};
let hostMetrics = {};        // tên host -> thông số máy (Redis, chỉ có khi runner còn nhịp tim)
const METRICS_REFRESH_MS = 5000;

const pctClass = p => p == null ? 'text-muted' : p >= 90 ? 'text-danger fw-bold' : p >= 70 ? 'text-warning fw-bold' : '';

// Ô thông số: số lớn ở trên, chi tiết nhỏ ở dưới; host chưa có nhịp tim thì hiện "--"
function metricCell(rowData, render) {
    const m = hostMetrics[rowData['name']];
    if (!m) return { type: 'text', class: 'text-center text-muted', value: '--' };
    const r = render(m);
    return { type: 'text', class: `text-center ${r.cls || ''}`, value: r.html, title: r.title || '' };
}

function memPercent(m) {
    return (m.memTotalBytes && m.memAvailableBytes != null) ? (1 - m.memAvailableBytes / m.memTotalBytes) * 100 : null;
}
function diskPercent(m) {
    return (m.diskTotalBytes && m.diskFreeBytes != null) ? (1 - m.diskFreeBytes / m.diskTotalBytes) * 100 : null;
}

const columns = [
    { type: 'text', key: 'name', title: 'Tên Host' },
    {
        key: 'status',
        title: 'Trạng thái',
        w: '160px',
        class: 'text-center',
        changeByValue: rowData => {
            const st = rowData['status'];
            let className = 'text-center';
            let icon = '';
            if (st === 'Running') {
                className += ' text-success fw-bold';
                icon = '<i class="fa-solid fa-spinner spin ms-1"></i>';
            } else if (st === 'LostConnect') {
                className += ' text-danger fw-bold';
                icon = '<i class="fa-solid fa-circle-exclamation ms-1"></i>';
            } else {
                className += ' text-secondary';
            }
            return {
                type: 'text',
                class: className,
                value: (hostStatus[st] || st || '--') + icon
            };
        }
    },
    {
        key: 'lastPingAt',
        title: 'Nhịp tim cuối',
        w: '180px',
        class: 'text-center',
        changeByValue: rowData => {
            const dt = rowData['lastPingAt'] || rowData['lastModifiedAt'];
            return {
                type: 'text',
                class: 'text-center fst-italic',
                value: dt ? utcStringToLocalHHmm(dt) : '--'
            };
        }
    },
    {
        title: 'CPU',
        w: '110px',
        class: 'text-center',
        changeByValue: rowData => metricCell(rowData, m => ({
            cls: pctClass(m.cpuPercent),
            html: `${m.cpuPercent != null ? m.cpuPercent.toFixed(0) + '%' : '--'}<div class="text-muted fw-normal" style="font-size:11px">runner ${m.processCpuPercent != null ? m.processCpuPercent.toFixed(1) + '%' : '--'} · ${m.cores} lõi</div>`,
            title: `CPU toàn máy; runner dùng ${m.processCpuPercent ?? '--'}%`
        }))
    },
    {
        title: 'RAM',
        w: '140px',
        class: 'text-center',
        changeByValue: rowData => metricCell(rowData, m => {
            const p = memPercent(m);
            return {
                cls: pctClass(p),
                html: `${p != null ? p.toFixed(0) + '%' : '--'}<div class="text-muted fw-normal" style="font-size:11px">${m.memTotalBytes != null && m.memAvailableBytes != null ? fmtBytes(m.memTotalBytes - m.memAvailableBytes) + ' / ' + fmtBytes(m.memTotalBytes) : fmtBytes(m.memTotalBytes)} · runner ${fmtBytes(m.processMemBytes)}</div>`
            };
        })
    },
    {
        title: 'Ổ đĩa log',
        w: '130px',
        class: 'text-center',
        changeByValue: rowData => metricCell(rowData, m => {
            const p = diskPercent(m);
            return {
                cls: pctClass(p),
                html: `${p != null ? p.toFixed(0) + '%' : '--'}<div class="text-muted fw-normal" style="font-size:11px">trống ${fmtBytes(m.diskFreeBytes)} / ${fmtBytes(m.diskTotalBytes)}</div>`,
                title: m.diskPath || ''
            };
        })
    },
    { type: 'action-view' },
    {
        title: 'Bật/Tắt',
        w: '60px',
        class: 'text-center',
        changeByValue: rowData => {
            if (rowData['status'] === 'Running') {
                return {
                    type: 'action-toggle-stop',
                    title: 'Tắt host',
                    value: '<i class="fa-solid fa-stop text-danger"></i>',
                    class: 'action text-center opacity-hover'
                };
            } else {
                return {
                    type: 'action-toggle-start',
                    title: 'Bật host',
                    value: '<i class="fa-solid fa-play text-success"></i>',
                    class: 'action text-center opacity-hover'
                };
            }
        }
    },
    { type: 'action-edit' }
];

$(document).ready(async () => {
    await initData();
    await loadMetrics();
    loadHosts();
    // Thông số máy đổi theo nhịp tim runner: làm mới định kỳ, chỉ cập nhật các ô thay đổi
    setInterval(async () => {
        if (document.hidden) return;
        await loadMetrics();
        const res = await refreshHostRows();
        if (!res) return;
        if (!patchTable('list-hosts', columns, hosts)) updateTableUI();
    }, METRICS_REFRESH_MS);
});

async function loadMetrics() {
    const res = await callApi('/api/jobrunnerhosts/metrics', 'GET');
    if (res && res !== true) hostMetrics = res;
}

// Tải lại trang hiện tại (không hiện loading) để trạng thái và nhịp tim cũng sống
async function refreshHostRows() {
    const res = await postJsonData("/api/jobrunnerhosts/paging", {
        pageIndex, pageSize, sortBy: "LastModifiedAt", isAsc: false, search: key
    }, false);
    if (!res) return false;
    hosts = res.items || [];
    totalItems = res.totalItems || 0;
    totalPages = res.totalPages || 1;
    return true;
}

// Lấy danh sách enum từ backend
async function initData() {
    const enums = await getEnums();
    hostStatus = enums['jobRunnerHostStatus'] || {};
}

// Tìm kiếm theo tên host với debounce 400ms
function onSearch(e) {
    key = e.target.value.trim() || null;
    clearTimeout(searchDebounceId);
    searchDebounceId = setTimeout(() => {
        pageIndex = 1;
        loadHosts();
    }, 400);
}

// Cập nhật giao diện bảng danh sách
function updateTableUI() {
    renderTable(
        "list-hosts",
        columns,
        hosts,
        pageIndex,
        pageSize,
        totalPages,
        totalItems,
        page => {
            pageIndex = page;
            loadHosts();
        },
        selectedIndexes => {},
        (idx, type) => {
            if (type === 'action-view') {
                showHostDetailDialog(idx);
            } else if (type === 'action-edit') {
                showEditHostDialog(idx);
            } else if (type === 'action-toggle-stop' || type === 'action-toggle-start') {
                toggleHostStatus(idx);
            }
        }
    );
}

// Tải dữ liệu danh sách host có phân trang
async function loadHosts() {
    const res = await postJsonData("/api/jobrunnerhosts/paging", {
        pageIndex: pageIndex,
        pageSize: pageSize,
        sortBy: "LastModifiedAt",
        isAsc: false,
        search: key
    });

    if (res) {
        hosts = res.items || [];
        totalItems = res.totalItems || 0;
        totalPages = res.totalPages || 1;
        updateTableUI();
    }
}

// Bật hoặc tắt host tác vụ qua API chuyên biệt
function toggleHostStatus(index) {
    const host = hosts[index];
    if (!host) return;

    const isRunning = host.status === 'Running';
    const actionText = isRunning ? 'tắt' : 'bật';
    const confirmMsg = `Bạn có chắc chắn muốn <b>${actionText}</b> host <b>${host.name}</b> không?`;

    showConfirm(confirmMsg, async () => {
        const res = await postJsonData(`/api/jobrunnerhosts/${host.id}/toggle-status`, {});
        if (res) {
            showMess(res.message, MsgStatus.SUCCESS);
            loadHosts();
        }
    }, isRunning ? 'Xác nhận tắt host' : 'Xác nhận bật host');
}

// Tính thời gian đã chạy từ startedAt đến hiện tại (hoặc endAt)
function calculateDuration(startedAt, endAt) {
    if (!startedAt) return 'Chưa chạy';
    const start = parseUtc(startedAt);
    const end = endAt ? parseUtc(endAt) : new Date();
    let diffSec = Math.floor((end - start) / 1000);
    if (isNaN(diffSec) || diffSec < 0) return '--';

    const days = Math.floor(diffSec / 86400);
    diffSec %= 86400;
    const hours = Math.floor(diffSec / 3600);
    diffSec %= 3600;
    const minutes = Math.floor(diffSec / 60);
    const seconds = diffSec % 60;

    const parts = [];
    if (days > 0) parts.push(`${days} ngày`);
    if (hours > 0) parts.push(`${hours} giờ`);
    if (minutes > 0) parts.push(`${minutes} phút`);
    if (seconds > 0 || parts.length === 0) parts.push(`${seconds} giây`);

    return parts.join(' ');
}

// Hiển thị dialog tạo host mới (chỉ cần cung cấp tên)
function showAddHostDialog() {
    const bodyHtml = `
        <div class="d-flex flex-column gap-2" style="font-size: 13px;">
            <div>
                <label class="mb-1">Tên Host <span class="text-danger">*</span></label>
                <input id="newHostName" class="cinput w-100" placeholder="Nhập tên host..." autocomplete="off" />
            </div>
        </div>
    `;

    const actions = [
        {
            text: 'Tạo host',
            class: 'confirm',
            onClick: async (e, d) => {
                const name = $('#newHostName').val()?.trim();
                if (!name) {
                    showMess("Vui lòng nhập tên Host", MsgStatus.ERROR);
                    return;
                }

                const res = await postJsonData("/api/jobrunnerhosts", { name });
                if (res) {
                    showMess("Tạo host thành công", MsgStatus.SUCCESS);
                    d.remove();
                    pageIndex = 1;
                    loadHosts();
                }
            }
        },
        {
            text: 'Hủy',
            class: 'cancel',
            onClick: (e, d) => d.remove()
        }
    ];

    showDialog('Tạo mới Host tác vụ', bodyHtml, actions, null, '400px');
}

// Hiển thị dialog chỉnh sửa host (chỉ đổi tên runner, chặn khi đang chạy)
function showEditHostDialog(index) {
    const host = hosts[index];
    if (!host) return;

    if (host.status === 'Running') {
        showMess("Không thể chỉnh sửa khi host đang chạy", MsgStatus.ERROR);
        return;
    }

    const bodyHtml = `
        <div class="d-flex flex-column gap-2" style="font-size: 13px;">
            <div>
                <label class="mb-1">Tên Host <span class="text-danger">*</span></label>
                <input id="editHostName" class="cinput w-100" value="${host.name || ''}" autocomplete="off" />
            </div>
        </div>
    `;

    const actions = [
        {
            text: 'Lưu thay đổi',
            class: 'confirm',
            onClick: async (e, d) => {
                const name = $('#editHostName').val()?.trim();

                if (!name) {
                    showMess("Vui lòng nhập tên Host", MsgStatus.ERROR);
                    return;
                }

                const res = await putJsonData("/api/jobrunnerhosts", {
                    id: host.id,
                    name: name
                });
                if (res) {
                    showMess("Cập nhật tên host thành công", MsgStatus.SUCCESS);
                    d.remove();
                    loadHosts();
                }
            }
        },
        {
            text: 'Hủy',
            class: 'cancel',
            onClick: (e, d) => d.remove()
        }
    ];

    showDialog(`Cập nhật Host: ${host.name}`, bodyHtml, actions, null, '400px');
}

function metricsDetailHtml(host) {
    const m = hostMetrics[host.name];
    if (!m) {
        return `<div class="border-bottom pb-2"><div class="fw-bold mb-1 text-primary"><i class="fa-solid fa-microchip me-1"></i>Thông số máy</div>
            <div class="text-muted fst-italic">Chưa có số liệu (runner chưa chạy hoặc đã mất nhịp tim)</div></div>`;
    }
    const mp = memPercent(m), dp = diskPercent(m);
    const cell = (label, value) => `<div class="col-6"><span class="text-muted">${label}:</span><div><b>${value}</b></div></div>`;
    return `<div class="border-bottom pb-2">
        <div class="fw-bold mb-1 text-primary"><i class="fa-solid fa-microchip me-1"></i>Thông số máy</div>
        <div class="row g-2">
            ${cell('Máy', esc(m.machine))}
            ${cell('Hệ điều hành', esc(m.os))}
            ${cell('CPU toàn máy', m.cpuPercent != null ? m.cpuPercent.toFixed(1) + '% · ' + m.cores + ' lõi' : m.cores + ' lõi')}
            ${cell('CPU của runner', m.processCpuPercent != null ? m.processCpuPercent.toFixed(1) + '%' : '--')}
            ${cell('RAM toàn máy', m.memTotalBytes != null ? `${fmtBytes(m.memTotalBytes - (m.memAvailableBytes ?? 0))} / ${fmtBytes(m.memTotalBytes)}${mp != null ? ' (' + mp.toFixed(0) + '%)' : ''}` : '--')}
            ${cell('RAM của runner', fmtBytes(m.processMemBytes) + ' · ' + m.processThreads + ' luồng')}
            ${cell('Ổ đĩa log', m.diskTotalBytes != null ? `trống ${fmtBytes(m.diskFreeBytes)} / ${fmtBytes(m.diskTotalBytes)}${dp != null ? ' (dùng ' + dp.toFixed(0) + '%)' : ''}` : '--')}
            ${cell('Runtime', esc(m.runtime))}
        </div>
        <div class="text-muted mt-1" style="font-size:11px">Số liệu đo lúc ${utcStringToLocalHHmm(m.sampledAtUtc)}, làm mới theo nhịp tim.</div>
    </div>`;
}

// Hiển thị dialog chi tiết host
function showHostDetailDialog(index) {
    const host = hosts[index];
    if (!host) return;

    const startedAtStr = host.startedAt ? utcStringToLocalHHmm(host.startedAt) : 'Chưa có thông tin';
    const durationStr = calculateDuration(host.startedAt, host.endAt);
    const lastPingStr = host.lastPingAt ? utcStringToLocalHHmm(host.lastPingAt) : '--';
    const lastModifiedStr = host.lastModifiedAt ? utcStringToLocalHHmm(host.lastModifiedAt) : '--';
    const statusText = hostStatus[host.status] || host.status || '--';
    const currentMessage = host.message ? host.message : 'Không có thông báo';

    const bodyHtml = `
        <div class="d-flex flex-column gap-2" style="font-size: 13px;">
            <div class="border-bottom pb-2">
                <div class="row g-2">
                    <div class="col-6">
                        <span class="text-muted">Tên Host:</span>
                        <div class="fw-bold">${host.name || '--'}</div>
                    </div>
                    <div class="col-6">
                        <span class="text-muted">Trạng thái:</span>
                        <div><b>${statusText}</b></div>
                    </div>
                </div>
            </div>

            <div class="border-bottom pb-2">
                <div class="fw-bold mb-1 text-primary"><i class="fa-solid fa-clock me-1"></i>Thời gian hoạt động</div>
                <div class="row g-2">
                    <div class="col-6">
                        <span class="text-muted">Bắt đầu chạy:</span>
                        <div><b>${startedAtStr}</b></div>
                    </div>
                    <div class="col-6">
                        <span class="text-muted">Đã chạy được:</span>
                        <div><b class="text-success">${durationStr}</b></div>
                    </div>
                    <div class="col-6">
                        <span class="text-muted">Ping lần cuối:</span>
                        <div>${lastPingStr}</div>
                    </div>
                    <div class="col-6">
                        <span class="text-muted">Cập nhật lần cuối:</span>
                        <div>${lastModifiedStr}</div>
                    </div>
                </div>
            </div>

            ${metricsDetailHtml(host)}

            <div class="border-bottom pb-2">
                <a href="/admin/logs?source=${encodeURIComponent('runner:' + (host.name || '').replace(/[^A-Za-z0-9_.\-]/g, '-'))}${host.lastPingAt ? '&at=' + encodeURIComponent(parseUtc(host.lastPingAt).toISOString()) : ''}&level=WRN,ERR">
                    <i class="fa-solid fa-file-lines me-1"></i>Xem log hệ thống của runner này</a>
                <div class="text-muted" style="font-size:11px">Runner đẩy log lên MinIO mỗi phút nên log có thể trễ tối đa khoảng 1 phút.</div>
            </div>

            <div>
                <div class="fw-bold mb-1"><i class="fa-solid fa-message me-1"></i>Message hiện tại</div>
                <div class="bg-light p-2 border rounded" style="font-family: monospace; font-size: 12px; white-space: pre-wrap; word-break: break-word; max-height: 150px; overflow-y: auto;">
                    ${currentMessage}
                </div>
            </div>
        </div>
    `;

    const actions = [
        {
            text: host.status === 'Running' ? 'Tắt host' : 'Bật host',
            class: host.status === 'Running' ? 'btn-outline-danger' : 'btn-outline-success',
            onClick: (e, d) => {
                d.remove();
                toggleHostStatus(index);
            }
        },
        {
            text: 'Đổi tên',
            class: 'confirm',
            onClick: (e, d) => {
                d.remove();
                showEditHostDialog(index);
            }
        },
        {
            text: 'Đóng',
            class: 'cancel',
            onClick: (e, d) => d.remove()
        }
    ];

    showDialog(`Chi tiết Host: ${host.name}`, bodyHtml, actions, null, '520px');
}
