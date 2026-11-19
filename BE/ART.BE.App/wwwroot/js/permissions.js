// Quản lý quyền theo vai trò. Hai chế độ xem trên cùng một ma trận:
//   role: chọn vai trò -> tick các quyền (nhóm theo module)
//   perm: chọn quyền   -> tick các vai trò có quyền đó
// Danh sách quyền được server quét tự động từ các action của API khi khởi động.
const PermissionPage = (function () {
    const state = {
        mode: 'role',
        roles: [],
        modules: [],
        grants: {},          // roleId -> Set(permissionId)
        roleId: null,
        permId: null,
        qLeft: '',
        qRight: ''
    };
    let searchTimer = null;

    const allPerms = () => state.modules.flatMap(m => m.permissions);
    const roleById = id => state.roles.find(r => r.id === id);
    const permById = id => allPerms().find(p => p.id === id);

    const norm = s => String(s ?? '').toLowerCase();
    const permMatcher = q => p => !q || norm(p.permissionName + ' ' + p.permissionCode + ' ' + p.moduleName).includes(norm(q));
    const roleMatcher = q => r => !q || norm(r.roleName + ' ' + (r.description || '')).includes(norm(q));

    // Mỗi bên có ô tìm riêng: chế độ vai trò -> quyền thì trái tìm vai trò, phải tìm quyền; chế độ quyền -> vai trò thì ngược lại
    function updatePlaceholders() {
        const roleLeft = state.mode === 'role';
        $('#pm-search-left').attr('placeholder', roleLeft ? 'Tìm vai trò (tên, mô tả)' : 'Tìm quyền (tên, mã, module)');
        $('#pm-search-right').attr('placeholder', roleLeft ? 'Tìm quyền (tên, mã, module)' : 'Tìm vai trò (tên, mô tả)');
    }

    async function load(keepSelection = true) {
        const res = await getData('/api/permissions/matrix');
        if (!res || res === true) return;
        state.roles = res.roles || [];
        state.modules = res.modules || [];
        state.grants = {};
        for (const rid in (res.grants || {})) state.grants[rid] = new Set(res.grants[rid]);

        if (!keepSelection || !roleById(state.roleId)) state.roleId = state.roles[0]?.id ?? null;
        if (!keepSelection || !permById(state.permId)) state.permId = allPerms()[0]?.id ?? null;
        render();
    }

    function setMode(mode) {
        state.mode = mode;
        $('#pm-mode-role').toggleClass('active', mode === 'role');
        $('#pm-mode-perm').toggleClass('active', mode === 'perm');
        // đổi chế độ thì đối tượng tìm kiếm của mỗi bên đổi theo: xóa từ khóa cũ
        state.qLeft = state.qRight = '';
        $('#pm-search-left, #pm-search-right').val('');
        render();
    }

    function onSearch(side, e) {
        const v = e.target.value.trim();
        clearTimeout(searchTimer);
        searchTimer = setTimeout(() => {
            if (side === 'left') state.qLeft = v; else state.qRight = v;
            render();
        }, 250);
    }

    // ---------------- chế độ: vai trò -> quyền ----------------
    function renderRoleMode() {
        const left = $('#pm-left').empty();
        const total = allPerms().length;
        const leftRoles = state.roles.filter(roleMatcher(state.qLeft));
        if (leftRoles.length === 0) left.append('<div class="pm-empty">Không có vai trò phù hợp</div>');
        leftRoles.forEach(r => {
            const n = state.grants[r.id]?.size ?? 0;
            left.append(`
                <div class="pm-item ${r.id === state.roleId ? 'active' : ''}" data-role="${r.id}">
                    <div><b>${esc(r.roleName)}</b> ${r.isSuperAdmin ? '<span class="pm-tag">toàn quyền</span>' : ''}</div>
                    <div class="text-muted" style="font-size:12px">${esc(r.description || '')} · ${r.userCount} người dùng</div>
                    <div class="text-muted" style="font-size:12px">${n}/${total} quyền</div>
                </div>`);
        });
        left.find('.pm-item').on('click', function () { state.roleId = $(this).data('role'); render(); });

        const right = $('#pm-right').empty();
        const role = roleById(state.roleId);
        if (!role) { right.html('<div class="pm-empty">Chưa có vai trò</div>'); return; }

        const granted = state.grants[role.id] ?? new Set();
        const locked = role.isSuperAdmin;
        const isSystem = role.roleName === 'Admin' || role.roleName === 'User';
        const head = $(`<div class="pm-head d-flex align-items-center" style="gap:8px">
            <div class="flex-fill"><b>Quyền của vai trò: ${esc(role.roleName)}</b>
            ${locked ? '<div class="text-muted" style="font-size:12px">Admin luôn có toàn quyền (kể cả quyền mới) và không thể chỉnh sửa.</div>' : ''}</div>
            <button class="cbtn pm-edit-role">Sửa</button>
            ${isSystem ? '' : '<button class="cbtn pm-del-role">Xóa</button>'}
        </div>`);
        head.find('.pm-edit-role').on('click', () => openRoleDialog(role));
        head.find('.pm-del-role').on('click', () => deleteRole(role));
        right.append(head);

        let shown = 0;
        const rightMatch = permMatcher(state.qRight);
        state.modules.forEach(m => {
            const perms = m.permissions.filter(rightMatch);
            if (perms.length === 0) return;
            shown += perms.length;
            const on = perms.filter(p => granted.has(p.id)).length;
            const block = $(`<div class="pm-module">
                <input type="checkbox" class="pm-mod" ${locked ? 'disabled' : ''} />
                <span>${esc(m.moduleName)}</span><span class="pm-badge">${on}/${perms.length}</span></div>`);
            const mod = block.find('.pm-mod');
            mod.prop('checked', on === perms.length).prop('indeterminate', on > 0 && on < perms.length);
            mod.on('change', function () { toggleModule(role, perms, this.checked); });
            right.append(block);

            perms.forEach(p => {
                const row = $(`<div class="pm-row"><label>
                    <input type="checkbox" ${granted.has(p.id) ? 'checked' : ''} ${locked ? 'disabled' : ''} />
                    <span class="pm-name" title="${esc(p.permissionName)}">${esc(p.permissionName)}</span>
                    <code>${esc(p.permissionCode)}</code></label></div>`);
                row.find('input').on('change', function () { togglePermission(role, p, this.checked); });
                right.append(row);
            });
        });
        if (shown === 0) right.append('<div class="pm-empty">Không có quyền phù hợp</div>');
    }

    // ---------------- chế độ: quyền -> vai trò ----------------
    function renderPermMode() {
        const left = $('#pm-left').empty();
        let shown = 0;
        const leftMatch = permMatcher(state.qLeft);
        state.modules.forEach(m => {
            const perms = m.permissions.filter(leftMatch);
            if (perms.length === 0) return;
            shown += perms.length;
            left.append(`<div class="pm-module"><span>${esc(m.moduleName)}</span><span class="pm-badge">${perms.length}</span></div>`);
            perms.forEach(p => {
                const names = state.roles.filter(r => state.grants[r.id]?.has(p.id)).map(r => r.roleName);
                const item = $(`<div class="pm-item ${p.id === state.permId ? 'active' : ''}">
                    <div>${esc(p.permissionName)}</div>
                    <div class="text-muted" style="font-size:12px"><code>${esc(p.permissionCode)}</code></div>
                    <div class="text-muted" style="font-size:12px">${names.length ? esc(names.join(', ')) : 'Chưa cấp cho vai trò nào'}</div>
                </div>`);
                item.on('click', () => { state.permId = p.id; render(); });
                left.append(item);
            });
        });
        if (shown === 0) left.append('<div class="pm-empty">Không có quyền phù hợp</div>');

        const right = $('#pm-right').empty();
        const perm = permById(state.permId);
        if (!perm) { right.html('<div class="pm-empty">Chọn một quyền ở bên trái</div>'); return; }

        right.append(`<div class="pm-head"><b>${esc(perm.permissionName)}</b>
            <div class="text-muted" style="font-size:12px">Mã quyền: <code>${esc(perm.permissionCode)}</code> · Module: ${esc(perm.moduleName)}</div>
            <div class="text-muted" style="font-size:12px">Vai trò được phép gọi API này:</div></div>`);
        const rightRoles = state.roles.filter(roleMatcher(state.qRight));
        if (rightRoles.length === 0) right.append('<div class="pm-empty">Không có vai trò phù hợp</div>');
        rightRoles.forEach(r => {
            const has = state.grants[r.id]?.has(perm.id) ?? false;
            const row = $(`<div class="pm-row" style="padding-left:12px"><label>
                <input type="checkbox" ${has ? 'checked' : ''} ${r.isSuperAdmin ? 'disabled' : ''} />
                <span><b>${esc(r.roleName)}</b> <span class="text-muted">${esc(r.description || '')}</span>
                ${r.isSuperAdmin ? '<span class="pm-tag">toàn quyền</span>' : ''}</span>
                <span class="pm-badge">${r.userCount} người dùng</span></label></div>`);
            row.find('input').on('change', function () { togglePermission(r, perm, this.checked); });
            right.append(row);
        });
    }

    // ---------------- thao tác ----------------
    async function togglePermission(role, perm, granted) {
        const res = await putJsonData(`/api/permissions/${perm.id}/roles/${role.id}`, { granted }, false);
        if (res) {
            const set = state.grants[role.id] ?? (state.grants[role.id] = new Set());
            granted ? set.add(perm.id) : set.delete(perm.id);
        }
        render();      // lỗi thì vẽ lại theo trạng thái cũ
    }

    async function toggleModule(role, perms, granted) {
        const set = new Set(state.grants[role.id] ?? []);
        perms.forEach(p => granted ? set.add(p.id) : set.delete(p.id));
        const res = await putJsonData(`/api/permissions/roles/${role.id}/permissions`, { permissionIds: [...set] }, false);
        if (res) state.grants[role.id] = set;
        render();
    }

    async function rescan() {
        const res = await postJsonData('/api/permissions/rescan', {});
        if (res && res !== true) {
            showMess(`Đã quét ${res.total} quyền (thêm ${res.added}, cập nhật ${res.updated}, xóa ${res.removed})`, MsgStatus.SUCCESS);
        }
        await load(true);
    }

    // ---------------- thêm / sửa / xóa vai trò ----------------
    function openRoleDialog(role = null) {
        const isSystem = role && (role.roleName === 'Admin' || role.roleName === 'User');
        const dlg = showDialog(role ? 'Sửa vai trò' : 'Thêm vai trò', `
            <div class="mb-2">
                <label class="d-block mb-1">Tên vai trò</label>
                <input id="rl-name" class="cinput w-100" maxlength="50" value="${esc(role?.roleName || '')}" ${isSystem ? 'disabled' : ''} placeholder="VD: Operator" />
                <div class="text-muted" style="font-size:12px">${isSystem ? 'Vai trò hệ thống: chỉ sửa được mô tả.' : 'Chữ, số, gạch dưới hoặc gạch nối (2-50 ký tự).'}</div>
            </div>
            <div>
                <label class="d-block mb-1">Mô tả</label>
                <input id="rl-desc" class="cinput w-100" maxlength="255" value="${esc(role?.description || '')}" />
            </div>`, [
            {
                text: 'Lưu', onClick: async () => {
                    const body = { roleName: dlg.find('#rl-name').val().trim(), description: dlg.find('#rl-desc').val().trim() };
                    const res = role
                        ? await putJsonData(`/api/permissions/roles/${role.id}`, body)
                        : await postJsonData('/api/permissions/roles', body);
                    if (!res) return;
                    dlg.remove();
                    if (res !== true && res.id) state.roleId = res.id;
                    await load(true);
                }
            },
            { text: 'Hủy', onClick: () => dlg.remove() }
        ], null, '420px');
    }

    function deleteRole(role) {
        showConfirm(`Xóa vai trò <b>${esc(role.roleName)}</b>? Các quyền đã cấp cho vai trò này cũng bị xóa.`, async () => {
            const res = await deleteJsonData(`/api/permissions/roles/${role.id}`, {});
            if (!res) return;
            state.roleId = null;
            await load(true);
        });
    }

    function render() {
        $('#pm-summary').text(`${state.roles.length} vai trò · ${allPerms().length} quyền`);
        updatePlaceholders();
        if (state.mode === 'role') renderRoleMode(); else renderPermMode();
    }

    $(document).ready(() => load(false));
    return { setMode, onSearch, rescan, openRoleDialog };
})();
