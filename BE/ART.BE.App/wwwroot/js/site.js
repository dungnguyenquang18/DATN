const MsgStatus = Object.freeze({
    SUCCESS: 1,
    INFO: 2,
    ERROR: 3
});

function getQueryParam(key) {
    const urlParams = new URLSearchParams(window.location.search);
    if (urlParams.has(key)) return urlParams.get(key);
    return null;
}

function goToPage(url, msg = null, msgStatus = MsgStatus.INFO) {
    if (msg) {
        window.location.href = url + "?msg=" + msg + "&msgStatus=" + msgStatus;
    } else {
        window.location.href = url;
    }
}

function convertToFormData(data) {
    const formData = new FormData();

    Object.keys(data).forEach(key => {
        const value = data[key];

        if (value !== null && value !== undefined) {
            if (Array.isArray(value) && value.length > 0 && value[0] instanceof File) {
                value.forEach(file => {
                    formData.append(key, file);
                });
            } else if (Array.isArray(value)) {
                value.forEach((e, i) => {
                    addPropToFormData(formData, `${key}[${i}]`, e);
                });
            } else {
                addPropToFormData(formData, key, value);
            }
        }
    });

    return formData;
}

function addPropToFormData(formData, key, value) {
    if (value instanceof File) {
        formData.append(key, value);
    } else if (value instanceof Date) {
        formData.append(key, value.toISOString());
    } else if (typeof value === 'object') {
        addObjectToFormData(formData, key, value);
    } else {
        formData.append(key, value.toString());
    }
}

function addObjectToFormData(formData, key, data) {
    Object.keys(data).forEach(childKey => {
        const value = data[childKey];

        if (value) {
            if (Array.isArray(value)) {
                value.forEach(e => {
                    addPropToFormData(formData, `${key}.${childKey}`, e);
                });
            } else {
                addPropToFormData(formData, `${key}.${childKey}`, value);
            }
        }
    });
}

// Cập nhật tại chỗ các ô động (cột có changeByValue) mà không vẽ lại cả bảng:
// giữ nguyên checkbox, vị trí cuộn, animation. Chỉ ghi lại ô nào có nội dung thay đổi.
// Trả về false nếu bảng chưa vẽ hoặc danh sách dòng đã đổi (khi đó gọi renderTable đầy đủ).
function patchTable(containerId, columns, data) {
    const div = $(`#${containerId}`);
    const ids = div.data('rowIds');
    if (!ids || ids.length !== data.length || data.some((d, i) => d.id !== ids[i])) return false;
    if (div.find('tbody tr').length !== data.length) return false;

    const cache = div.data('cellCache') || {};
    const rows = div.find('tbody tr');
    data.forEach((d, i) => {
        const cells = rows.eq(i).children('td');
        columns.forEach((c, ci) => {         // tìm ô theo vị trí cột (nhiều cột không có key)
            if (!c.changeByValue) return;
            const cfg = c.changeByValue(d);
            const value = cfg.value || d[c.key] || '';
            const cls = `${cfg.class || c.class || ''}`;
            const title = cfg.title || c.title || '--';
            const dataType = cfg.type || c.type || '';
            const sig = `${cls}\u0000${title}\u0000${dataType}\u0000${value}`;
            const k = `${i}|${ci}`;
            if (cache[k] === sig) return;
            const td = cells.eq(ci);
            if (!td.length) return;
            td.attr('class', cls).attr('title', title).attr('data-type', dataType).html(value);   // data-type quyết định hành động khi click (play/cancel)
            cache[k] = sig;
        });
    });
    div.data('cellCache', cache);
    return true;
}

function updateCell(containerId, rowIndex, colKey, value) {
    $(`#${containerId} tbody td[data-index="${rowIndex}"][data-key="${colKey}"]`).text(value);
}

function renderTable(containerId, columns, data, pageIndex, pageSize, totalPages, totalItems, onPageChange, onSelectChange, onAction) {
    const div = $(`#${containerId}`);
    const start = (pageIndex - 1) * pageSize + 1;

    if (!div.hasClass('ctable-content')) {
        div.addClass('ctable-content');
    }

    // Giữ các dòng đang tick khi bảng được vẽ lại (realtime vẽ lại liên tục làm mất lựa chọn)
    const prevIds = div.data('rowIds') || [];
    const keepChecked = new Set();
    div.find('tbody input[type="checkbox"]').each((i, cb) => {
        if (cb.checked && prevIds[i] != null) keepChecked.add(prevIds[i]);
    });
    div.data('rowIds', data.map(d => d.id));
    div.removeData('cellCache');

    div.html(`
        <div class="ctable-wrapper">
            <table class="ctable">
                <thead>
                    <tr>
                        ${columns.map(c => {
                            if (c.type == 'check') {
                                return `<th class="col-${c.type} ${c.class || ''}" style="min-width: 30px; width: 30px"><input type="checkbox"/></th >`;
                            }

                            if (c.type == 'action-edit') {
                                return `<th class="col-action ${c.class || ''}" style="min-width: 30px; width: 30px">Sửa</th >`;
                            }

                            if (c.type == 'action-remove') {
                                return `<th class="col-action ${c.class || ''}" style="min-width: 30px; width: 30px">Xóa</th >`;
                            }

                            if (c.type == 'action-view') {
                                return `<th class="col-action ${c.class || ''}" style="min-width: 30px; width: 30px">Xem</th >`;
                            }

                            if (c.type && c.type.startsWith('action')) {
                                return `<th class="col-action ${c.class || ''}" style="min-width: 30px; width: 30px">${c.title || 'Action'}</th >`;
                            }

                            const w = c.w ? c.w : 'auto';
                            return `<th class="col-${c.type} ${c.class || ''}" style="min-width: ${w}; width: ${w}">${c.title}</th >`;
                        }).join('')}
                    </tr>
                </thead>
                <tbody>
                    ${data.map((d, index) => {
                        return `
                            <tr>
                                ${columns.map(c => {

                                    if (c.type == 'check') {
                                        return `<td><input type="checkbox" /></td>`;
                                    }

                                    if (c.type == 'action-edit') {
                                        return `<td title="Sửa" data-type="${c.type}" data-index="${index}" data-key="${c.key}" class="action ${c.class || ''} text-center opacity-hover"><i class="fa-solid fa-pen-to-square"></i></td>`;
                                    }

                                    if (c.type == 'action-remove') {
                                        return `<td title="Xóa" data-type="${c.type}" data-index="${index}" data-key="${c.key}" class="action ${ c.class || '' } text-center opacity-hover"><i class="fa-solid fa-trash text-danger"></i></td>`;
                                    }

                                    if (c.type == 'action-view') {
                                        return `<td title="Xem" data-type="${c.type}" data-index="${index}" data-key="${c.key}" class="action ${c.class || ''} text-center opacity-hover"><i class="fa-solid fa-eye text-info"></i></td>`;
                                    }

                                    if (c.type && c.type.startsWith('action')) {
                                        return `<td title="${c.title || 'Action'}" data-type="${c.type}" data-index="${index}" data-key="${c.key}" class="action ${c.class || ''} text-center opacity-hover">${c.actionIcon || '<i class="fa-solid fa-square"></i>'}</td>`;
                                    }

                                    if (c.changeByValue) {
                                        const dynamicConfig = c.changeByValue(d);
                                        const title = dynamicConfig.title || c.title || '--';
                                        const dataType = dynamicConfig.type || c.type;
                                        const className = `${dynamicConfig.class || c.class || ''}`;
                                        const value = dynamicConfig.value || d[c.key] || '';
                                        return `<td title="${title}" data-type="${dataType}" data-index="${index}" data-key="${c.key}" class="${className}">${value}</td>`;
                                    }

                                    let className = '';
                                    if (c.class) className = c.class;
                                    if (c.copy) className += ' copy';
                                    if (c.type == 'date') className += ' text-center fst-italic';

                                    let value = d[c.key] || '';
                                    if (c.mapping) {
                                        value = c.mapping(value);
                                    }

                                    return `<td class="${className}" data-index="${index}" data-key="${c.key}" ${c.copy ? `onclick="copyToClipboard('${d[c.key]}')"` : ''}>${value}</td>`;
                                }).join('')}
                            </tr>
                        `;
                    }).join('')}
                </tbody>
            </table>
        </div>
        <div class="cpagination">
        ${data.length > 0? `
                <div class="d-flex gap-2 align-items-center h-100">
                    <label class="clabel flex-fill">Hiển thị trang <b>${pageIndex}/${totalPages}</b> với <b>${data.length}</b> kết quả (từ <b>${start}</b> đến <b>${start + data.length - 1}</b>), tổng cộng <b>${totalItems}</b> bản ghi</label >
                    <label class="first cactiontext text-black ${pageIndex == 1? 'd-none':''}">Đầu</label>
                    <label class="prev cactiontext text-black ${pageIndex == 1? 'd-none' : ''}">Trước</label>
                    <label class="next cactiontext text-black ${pageIndex == totalPages? 'd-none' : ''}">Sau</label>
                    <label class="last cactiontext text-black ${pageIndex == totalPages? 'd-none' : ''}">Cuối</label>
                </div>
        ` : `<label class="clabel text-center w-100 fst-italic">Không có dữ liệu</label>`}
        </div>
    `);

    div.find('.first').click(() => onPageChange(1));
    div.find('.prev').click(() => onPageChange(pageIndex - 1));
    div.find('.next').click(() => onPageChange(pageIndex + 1));
    div.find('.last').click(() => onPageChange(totalPages));
    
    if (keepChecked.size > 0) {
        const bodyChecks = div.find('tbody input[type="checkbox"]');
        bodyChecks.each((i, cb) => { if (data[i] && keepChecked.has(data[i].id)) cb.checked = true; });
        const all = bodyChecks.length > 0 && bodyChecks.toArray().every(cb => cb.checked);
        div.find('thead input[type="checkbox"]').prop('checked', all);
    }

    div.find('tbody input[type="checkbox"]').on('change', () => {
        const selectedIndexes = [];
        const checkboxes = div.find('tbody input[type="checkbox"]');
        checkboxes.each((index, checkbox) => {
            if (checkbox.checked) {
                selectedIndexes.push(index);
            }
        });
        onSelectChange(selectedIndexes);
    });
    div.find('thead input[type="checkbox"]').on('change', function (e) {
        const checked = e.target.checked;
        div.find('tbody input[type="checkbox"]').each((index, inp) => {
            $(inp).prop('checked', checked);
        });

        if (checked) {
            const allIndexs = Array.from({ length: data.length }, (_, i) => i + 1);
            onSelectChange(allIndexs);
        } else {
            onSelectChange([]);
        }
    });
    div.find('tbody td.action').on('click', function () {
        const index = $(this).attr('data-index');
        const actionType = $(this).attr('data-type');
        onAction(index, actionType);
    });

    return div;
}

function showDialog(title, body, actions = [], onClose = null, w = '400px', h = 'auto') {
    const dialog = $(`
        <div class="dialog-wrapper">
            <div class="dialog" style="width: ${w}; height: ${h}">
                <div class="dialog-header">
                    <div class="dialog-title">${title}</div>
                    <div class="dialog-close"><i class="fa-solid fa-xmark"></i></div>
                </div>
                <div class="dialog-content">
                    ${body}
                </div>
                <div class="dialog-actions">
                    ${actions.map((action, index) =>
                        `<button class="cbtn ${action.class || ''}" data-action="${index}">
                            ${action.text}
                        </button>`
                    ).join('')}
                </div>
            </div>
        </div>
    `);

    actions.forEach((action, index) => {
        dialog.find(`[data-action="${index}"]`).on('click', function (e) {
            action.onClick?.(e, dialog);
        });
    });

    dialog.find('.dialog-close').click(() => {
        onClose?.();
        dialog.remove();
    });

    $('body').append(dialog);

    return dialog;
}

function showConfirm(msg, callback, title = 'Xác nhận') {
    const confirmDialog = $(`
        <div id="confirm-dialog" class="dialog-wrapper">
            <div class="dialog" style="width: 380px;">
                <div class="dialog-header">
                    <div class="dialog-title">${title}</div>
                    <div class="dialog-close opacity-hover"><i class="fa-solid fa-xmark"></i></div>
                </div>
                <div class="dialog-content py-3 text-center">
                    <div style="font-size: 14px;">${msg}</div>
                </div>
                <div class="dialog-actions">
                    <button class="cbtn confirm">Xác nhận</button>
                    <button class="cbtn cancel">Hủy</button>
                </div>
            </div>
        </div>
    `);
    confirmDialog.find('.dialog-close, .cancel').click(() => confirmDialog.remove());
    confirmDialog.find('.confirm').click(() => {
        confirmDialog.remove();
        if (typeof callback === 'function') callback();
    });
    $('body').append(confirmDialog);
}

function showMess(msg, status = MsgStatus.INFO) {
    const iconHtml =
        status == MsgStatus.SUCCESS ? '<i class="fa-solid fa-circle-check" style="color: rgb(0, 183, 43);"></i>' :
            status == MsgStatus.ERROR ? '<i class="fa-solid fa-triangle-exclamation" style="color: red;"></i>' :
                '<i class="fa-solid fa-circle-info" style="color: blue"></i>';
    const uniqueId = `msg-${Date.now()}`;
    const div = $(`
        <div id="${uniqueId}" class="position-fixed start-50 top-0 translate-middle-x shadow-sm" style="margin-top: 40px; z-index: 9999;">
            <div class="d-flex bg-white align-items-center px-2 py-1">
                ${iconHtml}
                <div class="mx-2" style="font-size: 14px;">${msg}</div>
                <i class="fa-solid fa-xmark ms-1 text-secondary opacity-hover close-btn"></i>
            </div>
        </div>
    `);
    $('body').append(div);
    div.hide();
    div.slideDown(500);
    setTimeout(() => {
        div.slideUp(500, () => div.remove());
    }, 3000);
    div.find('.close-btn').click(() => {
        div.slideUp(500, () => div.remove());
    });
}


async function callApi(url, method, contentType = 'application/json; charset=utf-8', data = {}) {
    return new Promise((resolve, reject) => {

        const isFormData = data instanceof FormData;

        $.ajax({
            url: url,
            method: method,
            xhrFields: { withCredentials: true },

            contentType: isFormData ? false : contentType,
            processData: !isFormData,
            data: isFormData ? data : data,

            success: res => {
                resolve(res || true);
            },

            error: error => {
                if (error.status === 403) {
                    removeSessionData();
                    window.location.href = "/forbidden";
                }
                else if (error.status === 401) {
                    window.location.href = "/admin/login";
                }

                resolve(false);

                showMess(
                    error.responseJSON?.userMsg,
                    MsgStatus.ERROR
                );

                console.error(error);
            }
        });
    });
}

function removeSessionData() {
    sessionStorage.removeItem('userId');
    sessionStorage.removeItem('imagePath');
    sessionStorage.removeItem('userName');
    sessionStorage.removeItem('roles');
    sessionStorage.removeItem('firstName');
    sessionStorage.removeItem('lastName');

    $.ajax({
        url: "/api/users/sign-out",
        xhrFields: { withCredentials: true },
        method: "POST",
        success: res => {
            showMess(`Đăng xuất thành công!`, MsgStatus.SUCCESS);
        },
        error: error => console.log(error)
    })
}

function showLoading() {
    $('#loader-container').show();
}

function hideLoading() {
    $('#loader-container').hide();
}

async function getData(url) {
    showLoading();
    const res = await callApi(url, 'GET');
    hideLoading();
    return res;
}

async function postJsonData(url, data, isShowLoading = true) {
    if (isShowLoading) showLoading();
    const res = await callApi(url, 'POST', 'application/json; charset=utf-8', JSON.stringify(data));
    if (isShowLoading) hideLoading();
    return res;
}

async function postFormData(url, data, isShowLoading = true) {
    if (isShowLoading) showLoading();
    const res = await callApi(url, 'POST', null, convertToFormData(data));
    if (isShowLoading) hideLoading();
    return res;
}

async function putJsonData(url, data, isShowLoading = true) {
    if (isShowLoading) showLoading();
    const res = await callApi(url, 'PUT', 'application/json; charset=utf-8', JSON.stringify(data));
    if (isShowLoading) hideLoading();
    return res;
}

async function putFormData(url, data, isShowLoading = true) {
    if (isShowLoading) showLoading();
    const res = await callApi(url, 'PUT', null, convertToFormData(data));
    if (isShowLoading) hideLoading();
    return res;
}

async function deleteJsonData(url, data, isShowLoading = true) {
    if (isShowLoading) showLoading();
    const res = await callApi(url, 'DELETE', 'application/json; charset=utf-8', JSON.stringify(data));
    if (isShowLoading) hideLoading();
    return res;
}

function getDefaultAvatarUrl() {
    return "/assets/images/testavt.jpg";
}

function selectFiles(accept = '*/*', maxFiles = 1) {
    return new Promise((resolve, reject) => {
        const input = document.createElement('input');

        input.type = 'file';
        input.accept = accept;
        input.multiple = maxFiles > 1;
        input.style.display = 'none';

        document.body.appendChild(input);

        input.onchange = async () => {
            try {
                const files = Array.from(input.files || []);

                input.remove();

                if (files.length === 0) {
                    resolve([]);
                    return;
                }

                if (files.length > maxFiles) {
                    showMess(`Chỉ được chọn tối đa ${maxFiles} file`, MsgStatus.ERROR);
                    reject(null);
                    return;
                }

                const result = await Promise.all(
                    files.map(file => readFile(file))
                );

                resolve(result);
            } catch (error) {
                reject(null);
            }
        };

        input.oncancel = () => {
            input.remove();
            resolve([]);
        };

        input.click();
    });
}

function readFile(file) {
    return new Promise((resolve, reject) => {
        const reader = new FileReader();

        reader.onload = () => {
            resolve({
                fileName: file.name,
                type: file.type,
                size: file.size,
                base64: reader.result,
                fileToSend: file
            });
        };

        reader.onerror = () => {
            reject(reader.error);
        };

        reader.readAsDataURL(file);
    });
}

async function getEnums() {
    var res = await getData("/api/enums");
    return res;
}
function selectDate(onlyDate = true) {
    return new Promise(resolve => {
        const input = document.createElement('input');

        input.type = 'text';
        input.style.position = 'fixed';
        input.style.opacity = '0';

        document.body.appendChild(input);

        const picker = flatpickr(input, {
            enableTime: !onlyDate,
            dateFormat: onlyDate ? 'Y-m-d' : 'Y-m-d H:i',

            onChange: (selectedDates, dateStr) => {
                resolve(dateStr);

                picker.destroy();
                input.remove();
            }
        });

        picker.open();
    });
}

function mapToProperty(e, obj, proName) {
    obj[proName] = e.target.type === 'checkbox' ? e.target.checked : e.target.value;
}

function copyToClipboard(text) {
    navigator.clipboard.writeText(text).then(function () {
        showMess('Đã sao chép vào bộ nhớ tạm', MsgStatus.SUCCESS);
    });
}

// Server trả DateTime UTC có thể thiếu hậu tố 'Z' (Postgres/EF -> Kind Unspecified); không có Z thì trình duyệt hiểu là giờ local.
function parseUtc(v) {
    if (v instanceof Date) return v;
    if (typeof v === 'string' && v && !/(Z|[+-]\d{2}:?\d{2})$/i.test(v)) v += 'Z';
    return new Date(v);
}

function utcStringToLocalHHmm(utcString, timeZone = Intl.DateTimeFormat().resolvedOptions().timeZone) {
    return parseUtc(utcString).toLocaleString("vi-VN", {
        day: "2-digit",
        year: "2-digit",
        month: "2-digit",
        hour: "2-digit",
        minute: "2-digit",
        hour12: false,
        timeZone
    });
}

// Đồng bộ pha của icon .spin: bảng được render lại liên tục (realtime) làm animation khởi động lại từ 0° => giật.
// Gắn mọi animation spin vào cùng mốc thời gian của document để vòng quay liền mạch dù DOM bị tạo lại.
(function () {
    let queued = false;
    function syncSpin() {
        queued = false;
        if (!document.getAnimations) return;
        document.getAnimations().forEach(a => {
            if (a.animationName === 'spin-animation' && a.startTime !== 0) a.startTime = 0;
        });
    }
    function schedule() {
        if (queued) return;
        queued = true;
        requestAnimationFrame(syncSpin);
    }
    document.addEventListener('DOMContentLoaded', () => {
        new MutationObserver(schedule).observe(document.body, { childList: true, subtree: true });
        schedule();
    });
})();

// Liên kết sang màn Nhật ký hệ thống, mở sẵn quanh một thời điểm.
// source: 'app' | 'audit' | 'runner:{tên}'; atUtc: thời điểm (Date hoặc chuỗi UTC); opts: { level: 'WRN,ERR', q: '...' }
function logLink(source, atUtc, opts = {}) {
    const p = new URLSearchParams({ source });
    if (atUtc) p.set('at', (atUtc instanceof Date ? atUtc : parseUtc(atUtc)).toISOString());
    if (opts.level) p.set('level', opts.level);
    if (opts.q) p.set('q', opts.q);
    return '/admin/logs?' + p.toString();
}

// ---- Tiện ích dùng chung cho mọi trang (không khai báo lại ở từng file) ----
// Chống chèn HTML khi đưa dữ liệu vào template chuỗi
function esc(v) {
    return String(v ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
}

// 1536 -> "1.5 KB"
function fmtBytes(b) {
    if (b == null) return '--';
    const u = ['B', 'KB', 'MB', 'GB', 'TB'];
    let i = 0, v = b;
    while (v >= 1024 && i < u.length - 1) { v /= 1024; i++; }
    return `${v >= 100 || i === 0 ? Math.round(v) : v.toFixed(1)} ${u[i]}`;
}

// Biểu đồ cột + đường tăng trưởng (SVG) dùng chung. opts: { title, xTitle, yTitle, points: [{ label, value }] }
// Mỗi cột ghi giá trị ở trên đầu; đường cam là xu hướng tăng trưởng so với cột liền trước, % chỉ hiện khi rê chuột vào điểm.
function trafficChart(sel, opts) {
    const el = $(sel);
    const pts = opts.points || [];
    const W = Math.max(360, el.width() || 700), H = 320;
    const m = { l: 62, r: 20, t: 52, b: 58 };
    const pw = W - m.l - m.r, ph = H - m.t - m.b;
    const n = Math.max(1, pts.length);
    const compact = v => v >= 1e6 ? (v / 1e6).toFixed(1).replace(/\.0$/, '') + 'M' : v >= 1e4 ? (v / 1e3).toFixed(1).replace(/\.0$/, '') + 'k' : Number(v).toLocaleString('vi-VN');

    const rawMax = Math.max(1, ...pts.map(p => p.value));
    const mag = Math.pow(10, Math.floor(Math.log10(rawMax)));
    const max = [1, 2, 2.5, 5, 10].map(k => k * mag).find(v => v >= rawMax) || rawMax;
    const y = v => m.t + ph - v / max * ph;

    const growth = pts.map((p, i) => i > 0 && pts[i - 1].value > 0 ? (p.value - pts[i - 1].value) / pts[i - 1].value * 100 : null);

    const slot = pw / n, bw = Math.max(3, slot * 0.6), vfs = slot < 28 ? 9 : 11;
    const x = i => m.l + slot * i + slot / 2;
    const step = Math.max(1, Math.ceil(n / 12));
    const t = (x0, y0, txt, extra = '') => `<text x="${x0}" y="${y0}" font-size="11" fill="#6c757d" ${extra}>${esc(txt)}</text>`;

    let s = `<svg width="${W}" height="${H}" style="display:block;font-family:inherit">`;
    s += `<text x="${m.l}" y="18" font-size="14" font-weight="600" fill="#212529">${esc(opts.title || '')}</text>`;
    s += `<rect x="${m.l}" y="28" width="10" height="10" fill="#4263eb"/>${t(m.l + 14, 37, opts.yTitle || 'Giá trị')}`;
    s += `<line x1="${m.l + 130}" y1="33" x2="${m.l + 146}" y2="33" stroke="#f08c00" stroke-width="2"/>${t(m.l + 150, 37, 'Tăng trưởng')}`;

    for (let i = 0; i <= 4; i++) {                       // lưới + trục Y trái
        const v = max / 4 * i, yy = y(v);
        s += `<line x1="${m.l}" y1="${yy}" x2="${m.l + pw}" y2="${yy}" stroke="#e9ecef"/>${t(m.l - 6, yy + 4, compact(Math.round(v)), 'text-anchor="end"')}`;
    }
    pts.forEach((p, i) => {
        const yy = y(p.value);
        s += `<rect x="${x(i) - bw / 2}" y="${yy}" width="${bw}" height="${Math.max(0, m.t + ph - yy)}" fill="#4263eb"><title>${esc(p.label)}: ${Number(p.value).toLocaleString('vi-VN')}</title></rect>`;
        if (p.value > 0) s += `<text x="${x(i)}" y="${yy - 9}" font-size="${vfs}" text-anchor="middle" fill="#212529">${compact(p.value)}</text>`;
        if (i % step === 0) s += t(x(i), m.t + ph + 16, p.label, 'text-anchor="middle"');
    });

    // Đường nối đỉnh các cột; điểm tăng trưởng nằm trên đỉnh cột, % hiện khi rê chuột
    const top = pts.map((p, i) => `${x(i)},${y(p.value)}`);
    if (pts.length > 1) s += `<polyline points="${top.join(' ')}" fill="none" stroke="#f08c00" stroke-width="2"/>`;
    pts.forEach((p, i) => {
        const g = growth[i], tip = g == null ? `${p.label}: chưa có cột trước để so sánh` : `${p.label}: ${g >= 0 ? '+' : ''}${g.toFixed(1)}% so với cột trước`;
        s += `<circle cx="${x(i)}" cy="${y(p.value)}" r="3" fill="#f08c00"/><circle cx="${x(i)}" cy="${y(p.value)}" r="9" fill="transparent"><title>${esc(tip)}</title></circle>`;
    });

    s += `<line x1="${m.l}" y1="${m.t + ph}" x2="${m.l + pw}" y2="${m.t + ph}" stroke="#adb5bd"/><line x1="${m.l}" y1="${m.t}" x2="${m.l}" y2="${m.t + ph}" stroke="#adb5bd"/>`;
    s += `<text x="${m.l + pw / 2}" y="${H - 8}" font-size="12" text-anchor="middle" fill="#495057">${esc(opts.xTitle || '')}</text>`;
    s += `<text transform="translate(14 ${m.t + ph / 2}) rotate(-90)" font-size="12" text-anchor="middle" fill="#495057">${esc(opts.yTitle || '')}</text>`;
    el.html(s + '</svg>');
}

// Nhãn cột theo loại mốc thời gian
function bucketLabel(ts, bucket) {
    const d = parseUtc(ts);
    return bucket === 'hour' ? d.toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit', hour12: false })
        : bucket === 'month' ? `${String(d.getMonth() + 1).padStart(2, '0')}/${d.getFullYear()}`
        : d.toLocaleDateString('vi-VN', { day: '2-digit', month: '2-digit' });
}
const BUCKET_TITLE = { hour: 'Giờ', day: 'Ngày', month: 'Tháng' };
