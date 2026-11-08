let groups = [];
let curSetting = {};
let settingValueTypes = null;
const SettingFieldValueType = Object.freeze({
    String: "String",
    Int: "Int",
    Bool: "Bool",
    DateTime: "DateTime",
    Decimal: "Decimal",
    SelectOne: "SelectOne",
    SelectMany: "SelectMany",
    File: "File",
    Json: "Json",
});
let groupSelect = null;

$(document).ready(() => {
    loadSettings();
    loadSettingValueTypes();
});

const boolOf = v => v === true || String(v).toLowerCase() === 'true';

function renderValueInputByValueType(type, value = null, extra = null) {
    curSetting.valueType = type;
    if (type == SettingFieldValueType.String) {
        return `<textarea name="value" class="carea w-100" oninput="mapToProperty(event, curSetting, 'value')">${esc(value)}</textarea>`;
    }

    if (type == SettingFieldValueType.Json) {
        return `<textarea name="value" class="carea w-100" rows="8" spellcheck="false" style="font-family:Consolas,monospace;font-size:13px" oninput="mapToProperty(event, curSetting, 'value'); checkJsonValue(this)">${esc(value)}</textarea>
            <div class="d-flex align-items-center mt-1">
                <span id="jsonStatus" class="small"></span>
                <span class="cactiontext ms-auto" onclick="formatJsonValue()">Định dạng</span>
            </div>`;
    }

    if (type == SettingFieldValueType.Int || type == SettingFieldValueType.Number) {
        return `<input name="value" value="${esc(value)}" type="number" class="cinput w-100"  oninput="mapToProperty(event, curSetting, 'value')"/>`;
    }

    if (type == SettingFieldValueType.Bool) {
        const on = boolOf(value);
        return `
            <div class="d-flex">
                <input name="value" type="radio" ${on ? 'checked' : ''} value="true" onchange="mapToProperty(event, curSetting, 'value')"/>
                <label class="mx-1">Đúng</label>
                <input name="value" type="radio" ${!on ? 'checked' : ''} value="false" onchange="mapToProperty(event, curSetting, 'value')"/>
                <label class="mx-1">Sai</label>
            </div>
        `;
    }

    if (type == SettingFieldValueType.DateTime) {
        return `
            <div class="d-flex">
                <label id="dateValue" class="me-2 fst-italic">${value || 'Chưa chọn giá trị ngày giờ'}</label>
                <div class="cactiontext ms-2" onclick="pickDateForSettingValue()">Chọn ngày</button>
            </div>
        `;
    }

    if (type == SettingFieldValueType.File) {
        return `
            <div class="d-flex flex-wrap">
                <label id="fileValue" class="me-2 fst-italic">${value || 'Chưa chọn file'}</label>
                <div class="cactiontext ms-2" onclick="pickFileForSettingValue()">Chọn file</button>
            </div>
        `;
    }

    if (type == SettingFieldValueType.SelectMany || type == SettingFieldValueType.SelectOne) {
        return `
            <input name="value" type="text" disabled class="cinput w-100" placeholder="--"/>
            <label>Options <i class="fa-solid fa-plus opacity-hover float-end mt-1" title="Thêm option mới"></i></label>
            <select name="options" class="cselect"></select>
        `;
    }

    return '<label>' + 'Chưa triển khai cho giá trị kiểu ' + type + '</label>';
}

// Kiểm tra cú pháp JSON ngay khi gõ
function checkJsonValue(el) {
    const text = el.value.trim();
    const st = $('#jsonStatus');
    if (!text) { st.text(''); return true; }
    try { JSON.parse(text); st.text('JSON hợp lệ').css('color', '#2b8a3e'); return true; }
    catch (e) { st.text('JSON sai: ' + e.message).css('color', '#c92a2a'); return false; }
}

function formatJsonValue() {
    const el = $('textarea[name="value"]')[0];
    if (!el) return;
    try {
        el.value = JSON.stringify(JSON.parse(el.value), null, 2);
        curSetting.value = el.value;
        checkJsonValue(el);
    } catch (e) { checkJsonValue(el); }
}

async function pickFileForSettingValue() {
    const files = await selectFiles();
    curSetting.value = files.map(e => e.fileToSend);
    $('#fileValue').html(`${files.map(e => e.fileName).join(',')} <i class="fa-solid fa-xmark opacity-hover" onclick="clearSettingFile()"></i>`);
}

function clearSettingFile() {
    $('#fileValue').text(`Chưa chọn file`);
    curSetting.value = null;
}

async function pickDateForSettingValue() {
    const dateStr = await selectDate(false);
    $('#dateValue').text(dateStr);
    curSetting.value = dateStr;
}

function findSettingByKey(key) {
    for (const g of groups) {
        const s = g.fields.find(e => e.key == key);
        if (s) return s;
    }
    return {};
}

function showUpdateSettingDialog(key) {
    curSetting = structuredClone(findSettingByKey(key));
    if (!curSetting || !curSetting.id) {
        showMess("Cấu hình rỗng, không thể chỉnh sửa");
        return;
    }

    const dialog = $(`
        <div class="dialog-wrapper">
            <div class="dialog" style="width: 400px">
                <div class="dialog-header">
                    <div class="dialog-title">Chỉnh sửa cấu hình</div>
                    <div class="dialog-close"><i class="fa-solid fa-xmark"></i></div>
                </div>
                <div class="dialog-content">
                    <label>Nhóm cấu hình</label>
                    <input name="group" class="cinput w-100" value="${esc(curSetting.group)}" oninput="mapToProperty(event, curSetting, 'group')"/>
                    <label>Tên cấu hình</label>
                    <input name="description" class="cinput" value="${esc(curSetting.description)}" oninput="mapToProperty(event, curSetting, 'description')"/>
                    <label>Key</label>
                    <input name="key" class="cinput" value="${esc(curSetting.key)}" oninput="mapToProperty(event, curSetting, 'key')"/>
                    <label>Kiểu giá trị</label>
                    <select name="valueType" class="cselect">${settingValueTypes && Object.entries(settingValueTypes).map(([key, value]) => `
                        <option value="${key}" ${key == curSetting.valueType? 'selected':''}>${value}</option>
                    `).join('')}</select>
                    <label>Value</label>
                    <div id="valueContainer" class="w-100 d-flex flex-column gap-1">
                        ${renderValueInputByValueType(curSetting.valueType, curSetting.value)}
                    </div>
                </div>
                <div class="dialog-actions">
                    <button class="cbtn btnSave">Xác nhận</button>
                </div>
            </div>
        </div>
    `);
    dialog.find('.dialog-close').click(() => {
        curSetting = {};
        dialog.remove();
    })
    dialog.find('.btnSave').click(async () => {
        //curSetting = {};
        //curSetting.description = dialog.find('input[name="description"]').val();
        //curSetting.key = dialog.find('input[name="key"]').val();
        //curSetting.group = dialog.find('input[name="group"]').val();
        //curSetting.valueType = dialog.find('select[name="valueType"]').val();
        //curSetting.value = dialog.find('input[name="value"]').val();
        //curSetting.extra = "";
        const updateRes = await saveOrUpdate();
        if (updateRes) {
            curSetting = {};
            dialog.remove();
        }
    });
    dialog.find('select[name="valueType"]').on('change', e => {
        curSetting.value = null;
        curSetting.valueType = e.target.value;
        $('#valueContainer').html(renderValueInputByValueType($(e.target).val()));
    });

    $('body').append(dialog);

    groupSelect = makeInputSelect(
        dialog.find('input[name="group"]'),
        groups,
        {
            valueField: 'description',
            textField: 'description',
            create: true
        }
    );
}

function showAddSettingDialog() {
    const dialog = $(`
        <div class="dialog-wrapper">
            <div class="dialog" style="width: 400px">
                <div class="dialog-header">
                    <div class="dialog-title">Tạo mới cấu hình</div>
                    <div class="dialog-close"><i class="fa-solid fa-xmark"></i></div>
                </div>
                <div class="dialog-content">
                    <label>Nhóm cấu hình</label>
                    <input name="group" class="cinput w-100" oninput="mapToProperty(event, curSetting, 'group')"/>
                    <label>Tên cấu hình</label>
                    <input name="description" class="cinput" oninput="mapToProperty(event, curSetting, 'description')"/>
                    <label>Key</label>
                    <input name="key" class="cinput" oninput="mapToProperty(event, curSetting, 'key')"/>
                    <label>Kiểu giá trị</label>
                    <select name="valueType" class="cselect">${settingValueTypes && Object.entries(settingValueTypes).map(([key, value]) => `
                        <option value="${key}">${value}</option>
                    `).join('')}</select>
                    <label>Value</label>
                    <div id="valueContainer" class="w-100 d-flex flex-column gap-1">
                        ${renderValueInputByValueType(SettingFieldValueType.String)}
                    </div>
                </div>
                <div class="dialog-actions">
                    <button class="cbtn btnSave">Xác nhận</button>
                </div>
            </div>
        </div>
    `);
    dialog.find('.dialog-close').click(() => {
        curSetting = {};
        dialog.remove();
    });
    dialog.find('.btnSave').click(async () => {
        //curSetting = {};
        //curSetting.description = dialog.find('input[name="description"]').val();
        //curSetting.key = dialog.find('input[name="key"]').val();
        //curSetting.group = dialog.find('input[name="group"]').val();
        //curSetting.valueType = dialog.find('select[name="valueType"]').val();
        //curSetting.value = dialog.find('input[name="value"]').val();
        //curSetting.extra = "";
        const createRes = await saveOrUpdate();
        if (createRes) {
            curSetting = {};
            dialog.remove();
        }
    });
    dialog.find('select[name="valueType"]').on('change', e => {
        curSetting.value = null;
        curSetting.valueType = e.target.value;
        $('#valueContainer').html(renderValueInputByValueType($(e.target).val()));
    });

    $('body').append(dialog);

    groupSelect = makeInputSelect(
        dialog.find('input[name="group"]'),
        groups,
        {
            valueField: 'description',
            textField: 'description',
            create: true
        }
    );
}

async function saveOrUpdate() {
    if (curSetting.valueType === SettingFieldValueType.Json && curSetting.value && curSetting.value.trim()) {
        try { JSON.parse(curSetting.value); }
        catch (e) { showMess('Giá trị không phải JSON hợp lệ: ' + e.message, MsgStatus.ERROR); return false; }
    }
    if (curSetting && curSetting.id) {
        // update
        const request = {
            "id": curSetting.id,
            "key": curSetting.key,
            "group": curSetting.group,
            "valueType": curSetting.valueType,
            "value": curSetting.value,
            "description": curSetting.description,
            "extra": curSetting.extra
        }
        const res = await putJsonData("/api/settings", request);
        if (res) {
            showMess("Cập nhật cấu hình thành công", MsgStatus.SUCCESS);
            curSetting = {};
            loadSettings();
            return true;
        }
        return false;
    } else {
        // tạo mới
        const request = {
            "key": curSetting.key,
            "group": curSetting.group,
            "valueType": curSetting.valueType,
            "value": curSetting.value,
            "description": curSetting.description,
            "extra": curSetting.extra,
        }

        const res = await postJsonData("/api/settings", request);
        if (res) {
            showMess("Tạo mới cấu hình thành công", MsgStatus.SUCCESS);
            curSetting = {};
            loadSettings();
            return true;
        }
        return false;
    }
}

async function deleteSetting(key) {
    const s = findSettingByKey(key);
    showConfirm("Xác nhận muốn xóa cấu hình [" + s.description + "] ?", async () => {
        const res = await postJsonData("/api/settings/delete", {
            deleteIds: [ s.id ]
        });
        if (res) {
            showMess("Xóa thành công!", MsgStatus.SUCCESS);
            loadSettings();
        }
    });
}

async function loadSettingValueTypes() {
    const enums = await getEnums();
    settingValueTypes = enums.settingValueTypes;
}

// ===================== Hiển thị danh sách cấu hình =====================
// Bố cục: cột trái là các nhóm (kèm số lượng), cột phải là danh sách cấu hình của nhóm đang chọn.
// Dữ liệu nhạy cảm (key chứa password/secret/token...) bị che, bấm để hiện. Giá trị Bật/Tắt đổi được ngay tại chỗ.
const SENSITIVE_RE = /(password|passwd|secret|token|apikey|api_key|private|credential|connection)/i;
let activeGroup = null;          // null = tất cả các nhóm
let searchText = '';
const revealed = new Set();      // key đang hiện giá trị nhạy cảm

const norm = v => String(v ?? '').toLowerCase();
const isSensitive = f => SENSITIVE_RE.test(f.key || '');
const groupName = g => g.description || '(Chưa đặt nhóm)';

// Escape rồi tô vàng phần khớp từ khóa tìm kiếm
function hl(text) {
    const t = String(text ?? '');
    const q = searchText.trim();
    if (!q) return esc(t);
    const re = new RegExp(q.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'), 'gi');
    let out = '', last = 0, m;
    while ((m = re.exec(t)) !== null) {
        if (m[0] === '') { re.lastIndex++; continue; }
        out += esc(t.slice(last, m.index)) + '<mark>' + esc(m[0]) + '</mark>';
        last = m.index + m[0].length;
    }
    return out + esc(t.slice(last));
}

function valueHtml(f) {
    const v = f.value;
    if (v === null || v === undefined || v === '') return '<span class="text-muted">—</span>';

    if (f.valueType === SettingFieldValueType.Bool) {
        const on = boolOf(v);
        return `<button class="st-pill ${on ? 'on' : 'off'}" data-act="toggle" data-key="${esc(f.key)}" title="Bấm để đổi">${on ? 'Bật' : 'Tắt'}</button>`;
    }

    if (isSensitive(f) && !revealed.has(f.key)) {
        return `<span class="st-mask" data-act="reveal" data-key="${esc(f.key)}" title="Bấm để hiện">••••••••</span>`;
    }

    let text = String(v);
    if (f.valueType === SettingFieldValueType.Json) {
        try { text = JSON.stringify(JSON.parse(text)); } catch { }
    }
    if (f.valueType === SettingFieldValueType.DateTime && !isNaN(Date.parse(text))) {
        text = utcStringToLocalHHmm(text);
    }
    const eye = isSensitive(f)
        ? ` <i class="fa-regular fa-eye-slash opacity-hover" data-act="reveal" data-key="${esc(f.key)}" title="Ẩn"></i>` : '';
    return `<span class="st-text" title="${esc(text)}">${hl(text)}</span>${eye}`;
}

function rowHtml(f) {
    const k = esc(f.key);
    return `
        <div class="st-row">
            <div>
                <div class="st-name">${hl(f.description || f.key)}${f.isDefault ? '<span class="st-default" title="Đang dùng giá trị mặc định">mặc định</span>' : ''}</div>
                <div class="st-key">${hl(f.key)}</div>
            </div>
            <div class="st-valuecell">${valueHtml(f)}</div>
            <div class="st-type">${esc((settingValueTypes && settingValueTypes[f.valueType]) || f.valueType)}</div>
            <div class="st-actions">
                <i class="fa-solid fa-pencil" title="Chỉnh sửa" data-act="edit" data-key="${k}"></i>
                <i class="fa-regular fa-copy" title="Sao chép KEY=giá trị" data-act="copy" data-key="${k}"></i>
                <i class="fa-solid fa-trash danger" title="Xóa cấu hình" data-act="delete" data-key="${k}"></i>
            </div>
        </div>`;
}

function matchField(f, q) {
    if (!q) return true;
    const haystack = norm(f.description) + ' ' + norm(f.key) + ' ' + (isSensitive(f) ? '' : norm(f.value));
    return haystack.includes(q);
}

function renderSettings() {
    const q = norm(searchText.trim());
    const matched = groups
        .map(g => ({ name: groupName(g), fields: (g.fields || []).filter(f => matchField(f, q)) }))
        .filter(g => g.fields.length > 0);

    if (activeGroup && !matched.some(g => g.name === activeGroup) && !groups.some(g => groupName(g) === activeGroup)) {
        activeGroup = null;                              // nhóm đã bị xóa
    }

    // cột trái
    const total = matched.reduce((n, g) => n + g.fields.length, 0);
    const nav = $('#st-nav').empty();
    nav.append(`<div class="st-nav-item ${activeGroup === null ? 'active' : ''}" data-nav=""><span>Tất cả</span><span class="st-count">${total}</span></div>`);
    groups.forEach(g => {
        const name = groupName(g);
        const n = matched.find(m => m.name === name)?.fields.length ?? 0;
        nav.append(`<div class="st-nav-item ${activeGroup === name ? 'active' : ''}" data-nav="${esc(name)}"><span>${esc(name)}</span><span class="st-count">${n}</span></div>`);
    });

    // cột phải
    const shown = matched.filter(g => activeGroup === null || g.name === activeGroup);
    const main = $('#groups').empty();
    if (shown.length === 0) {
        main.append(`<div class="st-empty">${q ? 'Không có cấu hình nào khớp từ khóa' : 'Chưa có cấu hình nào'}</div>`);
    }
    shown.forEach(g => {
        main.append(`
            <div class="st-card">
                <div class="st-card-head"><i class="fa-solid fa-gear"></i>${esc(g.name)}<span class="text-muted fw-normal">(${g.fields.length})</span></div>
                ${g.fields.map(rowHtml).join('')}
            </div>`);
    });

    const all = groups.reduce((n, g) => n + (g.fields?.length ?? 0), 0);
    $('#st-summary').text(q ? `${total}/${all} cấu hình khớp` : `${all} cấu hình · ${groups.length} nhóm`);
}

function searchSetting() {
    searchText = $('#inpSearchSetting').val() || '';
    renderSettings();
}

function copyKeyValue(key) {
    const f = findSettingByKey(key);
    if (!f.key) return;
    const quoted = f.valueType == SettingFieldValueType.String || f.valueType == SettingFieldValueType.File || f.valueType == SettingFieldValueType.Json;
    copyToClipboard(quoted ? `${f.key}="${f.value ?? ''}"` : `${f.key}=${f.value ?? ''}`);
}

// Đổi nhanh giá trị Bật/Tắt ngay trên danh sách
async function toggleBool(key) {
    const f = findSettingByKey(key);
    if (!f.id) return;
    const res = await putJsonData('/api/settings', {
        id: f.id, key: f.key, group: f.group, valueType: f.valueType,
        value: String(!boolOf(f.value)), description: f.description, extra: f.extra
    }, false);
    if (res) {
        showMess(`Đã ${boolOf(f.value) ? 'tắt' : 'bật'} "${f.description || f.key}"`, MsgStatus.SUCCESS);
        loadSettings();
    }
}

// Một bộ lắng nghe cho cả danh sách (không dùng onclick inline nên không vỡ khi giá trị có dấu nháy)
$(document).on('click', '#groups [data-act]', function () {
    const key = $(this).attr('data-key');
    switch ($(this).attr('data-act')) {
        case 'edit': showUpdateSettingDialog(key); break;
        case 'copy': copyKeyValue(key); break;
        case 'delete': deleteSetting(key); break;
        case 'toggle': toggleBool(key); break;
        case 'reveal':
            revealed.has(key) ? revealed.delete(key) : revealed.add(key);
            renderSettings();
            break;
    }
});

$(document).on('click', '#st-nav [data-nav]', function () {
    const name = $(this).attr('data-nav');
    activeGroup = name === '' ? null : name;
    renderSettings();
});

// Phím "/" để nhảy vào ô tìm kiếm
$(document).on('keydown', e => {
    if (e.key === '/' && !/^(INPUT|TEXTAREA|SELECT)$/.test(document.activeElement?.tagName || '')) {
        e.preventDefault();
        $('#inpSearchSetting').trigger('focus');
    }
});

async function loadSettings() {
    const res = await getData("/api/settings");
    if (res) {
        groups = res.groups || [];
        renderSettings();
    }
}
