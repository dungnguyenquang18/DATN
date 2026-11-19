let pageIndex = 1;
let pageSize = 10;
let search = null; 
let searchSub = null;
let isLocked = null;
let role = null;

const listUsersUI = $('#listUsers');
const totalInfo = $('#totalInfo');
const pageInfo = $('#pageInfo');
const paging = $('#paging');

let users = [];
let curUser = null;
let defaultEnums = { roles: {}, genders: {} };

$(document).ready(() => {
    loadListUsers();
    loadDefaultEnums();

    // Sự kiện nhập text tìm kiếm
    $('#search').on('input', function () {
        clearTimeout(searchSub);
        searchSub = setTimeout(() => {
            loadListUsers();
        }, 500);
    });

    $('#isLockedFilter').on('change', function () {
        pageIndex = 1;
        loadListUsers();
    });

    $('#roleFilter').on('change', function () {
        pageIndex = 1;
        loadListUsers();
    });
});

function updateParam() {
    search = $('#search').val() || null;
    isLocked = $('#isLockedFilter').val() === '' ? null : $('#isLockedFilter').val() === 'true';
    role = $('#roleFilter').val() || null;
}

// Nạp danh sách Enums (roles, genders) từ server
async function loadDefaultEnums() {
    const res = await getData("/api/enums");
    if (res) {
        defaultEnums = res;
        $('#roleFilter').html(`<option value="">-- Tất cả Vai trò --</option>`);
        for (const k in res.roles) {
            $('#roleFilter').append(`<option value="${k}">${res.roles[k]}</option>`);
        }
    }
}

// Hiển thị dialog tạo mới người dùng
function showAddUserDialog() {
    showUserFormDialog();
}

// Hiển thị dialog cập nhật người dùng theo index trong mảng
function showUpdateUserDialog(index) {
    showUserFormDialog(index);
}

// Hàm khởi tạo và hiển thị Dialog Form người dùng (dùng chung showDialog)
function showUserFormDialog(index = null) {
    const isEdit = index !== null;
    curUser = isEdit ? structuredClone(users[index]) : {};

    const title = isEdit ? 'Cập nhật thông tin người dùng' : 'Tạo mới người dùng';
    const avatarSrc = curUser.avatarUrl || getDefaultAvatarUrl();

    const bodyHtml = `
        <div id="selectAvatarArea" class="d-flex flex-column align-items-center mb-2 ${isEdit ? '' : 'd-none'}">
            <img id="avatarUrl" src="${avatarSrc}" width="120" height="120" class="avatar" />
            <button type="button" id="btnPickAvatar" class="cbtn w-auto mt-2">Chọn ảnh</button>
        </div>

        <label>Tên tài khoản</label>
        <input name="userName" autocomplete="off" class="cinput" value="${curUser.userName || ''}" ${isEdit ? 'disabled' : ''} oninput="mapToProperty(event, curUser, 'userName')"/>
        
        ${!isEdit ? `
        <label class="mt-1"><input name="isSendPassToMail" type="checkbox" onchange="mapToProperty(event, curUser, 'isSendPassToMail')"/> Gửi mật khẩu qua email</label>
        <div id="passwordContainer" class="d-flex flex-column gap-1">
            <label>Mật khẩu</label>
            <input name="password" type="password" autocomplete="new-password" class="cinput" oninput="mapToProperty(event, curUser, 'password')"/>
        </div>
        ` : ''}

        <label class="mt-1">Họ đệm</label>
        <input name="lastName" class="cinput" value="${curUser.lastName || ''}" oninput="mapToProperty(event, curUser, 'lastName')"/>

        <label class="mt-1">Tên</label>
        <input name="firstName" class="cinput" value="${curUser.firstName || ''}" oninput="mapToProperty(event, curUser, 'firstName')"/>

        <label class="mt-1">Email</label>
        <input name="email" class="cinput" value="${curUser.email || ''}" ${isEdit ? 'disabled' : ''} oninput="mapToProperty(event, curUser, 'email')"/>

        <label class="mt-1"><input name="isEmailActived" type="checkbox" ${curUser.isEmailActived ? 'checked' : ''} onchange="mapToProperty(event, curUser, 'isEmailActived')"/> Kích hoạt Email</label>
        <label><input name="isLocked" type="checkbox" ${curUser.isLocked ? 'checked' : ''} onchange="mapToProperty(event, curUser, 'isLocked')"/> Khóa tài khoản</label>

        <label class="mt-1">Giới tính</label>
        <select name="gender" class="cselect" onchange="mapToProperty(event, curUser, 'gender')">
            <option value="">-- Chọn giới tính --</option>
            ${Object.entries(defaultEnums.genders || {}).map(([k, v]) => `
                <option value="${k}" ${k == curUser.gender ? 'selected' : ''}>${v}</option>
            `).join('')}
        </select>

        <label class="mt-1">Vai trò</label>
        <select name="roleName" class="cselect" onchange="mapToProperty(event, curUser, 'roleName')">
            <option value="">-- Chọn vai trò --</option>
            ${Object.entries(defaultEnums.roles || {}).map(([k, v]) => `
                <option value="${k}" ${k == curUser.roleName ? 'selected' : ''}>${v}</option>
            `).join('')}
        </select>
    `;

    const dialog = showDialog(
        title,
        bodyHtml,
        [
            {
                text: 'Xác nhận',
                class: 'btnSave',
                onClick: async (e, d) => {
                    const success = await saveOrUpdate();
                    if (success) {
                        d.remove();
                    }
                }
            }
        ],
        () => { curUser = null; },
        '400px'
    );

    // Bật/Tắt container mật khẩu khi đổi checkbox sending password
    dialog.find('input[name="isSendPassToMail"]').on('change', function () {
        if ($(this).prop('checked')) {
            dialog.find('#passwordContainer').removeClass('d-none');
        } else {
            dialog.find('#passwordContainer').addClass('d-none');
        }
    });

    // Gán sự kiện chọn ảnh đại diện từ file
    dialog.find('#btnPickAvatar').on('click', async function () {
        const files = await selectFiles('image/*', 1);
        if (files && files.length > 0) {
            dialog.find('#avatarUrl').attr('src', files[0].base64);
            if (!curUser) curUser = {};
            curUser.avatar = files[0].fileToSend;
        }
    });
}

// Lưu hoặc cập nhật thông tin người dùng
async function saveOrUpdate() {
    if (curUser && curUser.id) {
        // Cập nhật người dùng
        const saveRequest = {
            "id": curUser.id,
            "firstName": curUser.firstName,
            "lastName": curUser.lastName,
            "gender": curUser.gender,
            "roleName": curUser.roleName,
            "isLocked": curUser.isLocked || false,
            "isEmailActived": curUser.isEmailActived || false,
            "avatar": curUser.avatar
        };

        const res = await putFormData("/api/users/update-with-avatar", saveRequest);
        if (res) {
            showMess("Cập nhật thông tin người dùng thành công", MsgStatus.SUCCESS);
            curUser = null;
            loadListUsers();
            return true;
        }
        return false;
    } else {
        // Tạo mới người dùng
        const createRequest = {
            "userName": curUser?.userName,
            "password": curUser?.password,
            "email": curUser?.email,
            "firstName": curUser?.firstName,
            "lastName": curUser?.lastName,
            "roleName": curUser?.roleName,
            "gender": curUser?.gender,
            "isLocked": curUser?.isLocked || false,
            "isEmailActived": curUser?.isEmailActived || false
        };

        const res = await postJsonData("/api/users", createRequest);
        if (res) {
            showMess("Tạo người dùng mới thành công", MsgStatus.SUCCESS);
            curUser = null;
            pageIndex = 1;
            loadListUsers();
            return true;
        }
        return false;
    }
}

// Tải danh sách người dùng có phân trang
async function loadListUsers() {
    updateParam();
    const res = await postJsonData("/api/users/paging", {
        "pageIndex": pageIndex,
        "pageSize": pageSize,
        "sortBy": "LastModifiedAt",
        "isAsc": false,
        search,
        isLocked,
        role
    });

    if (res) {
        users = res.items || [];
        if (users.length === 0) {
            listUsersUI.html(`
                <tr>
                    <td colspan="12" class="p-4 text-center text-xs text-slate-400 font-mono">Chưa có dữ liệu người dùng.</td>
                </tr>
            `);
            paging.addClass("d-none");
        } else {
            paging.removeClass("d-none");
            listUsersUI.html('');
            for (const [index, user] of users.entries()) {
                listUsersUI.append(`
                    <tr class="hover:bg-slate-50 transition-colors">
                        <td class="w-12 text-center p-2.5 border-r border-slate-200 shrink-0">
                            <input type="checkbox"
                                   value="${user.id}"
                                   class="accent-slate-900 cursor-pointer disabled:opacity-30 disabled:cursor-not-allowed">
                        </td>
                        <!-- Username -->
                        <td class="w-36 p-2.5 font-mono font-semibold text-slate-900 border-r border-slate-200 shrink-0 truncate"
                            title="${user.userName}">${user.userName}</td>
                        <!-- Họ đệm -->
                        <td class="w-36 p-2.5 border-r border-slate-200 shrink-0 truncate"
                            title="${user.lastName}">${user.lastName}</td>
                        <!-- Tên -->
                        <td class="w-28 p-2.5 border-r border-slate-200 shrink-0 truncate"
                            title="${user.firstName}">${user.firstName}</td>
                        <!-- Email -->
                        <td class="w-48 p-2.5 border-r border-slate-200 font-mono text-slate-600 shrink-0 truncate"
                            title="${user.email}">${user.email}</td>
                        <!-- Trạng thái hoạt động -->
                        <td class="w-36 p-2.5 border-r border-slate-200 shrink-0 truncate">${user.isLocked ? 'Bị khóa' : 'Hoạt động'}</td>
                        <!-- Đã kích hoạt Email -->
                        <td class="w-36 p-2.5 border-r border-slate-200 shrink-0 truncate">${user.isEmailActived ? 'Đã kích hoạt' : 'Chưa kích hoạt'}</td>
                        <!-- Vai trò -->
                        <td class="w-32 p-2.5 border-r border-slate-200 shrink-0 truncate">${user.roleName}</td>
                        <!-- Action 1: Xem -->
                        <td class="w-20 text-center p-2.5 border-r border-slate-200 shrink-0">
                            <button class="text-blue-700 hover:text-blue-900 font-bold hover:underline font-mono text-xs">[Xem]</button>
                        </td>
                        <!-- Action 2: Sửa -->
                        <td class="w-20 text-center p-2.5 border-r border-slate-200 shrink-0">
                            <button onclick="showUpdateUserDialog(${index})" class="text-emerald-700 hover:text-emerald-900 font-bold hover:underline font-mono text-xs">[Sửa]</button>
                        </td>
                        <!-- Action 3: Xóa -->
                        <td class="w-20 text-center p-2.5 border-r border-slate-200 shrink-0">
                            <button onclick="deleteUser(${index})" class="text-red-700 hover:text-red-900 font-bold hover:underline font-mono text-xs">[Xóa]</button>
                        </td>
                        <!-- Action 4: Khóa/Mở -->
                        <td class="w-32 text-center p-2.5 shrink-0">
                            <button onclick="toggleLockUser(${index})" class="font-mono text-xs font-bold hover:underline cursor-pointer ${user.isLocked ? 'text-amber-700 hover:text-amber-900' : 'text-slate-800 hover:text-slate-950'}">
                                    ${user.isLocked ? 'Mở khóa' : 'Khóa TK'}
                            </button>
                        </td>
                    </tr>
                `);
            }
        }
        pageIndex = res.pageIndex;
        pageSize = res.pageSize;
        totalInfo.text(`Hiển thị ${res.items.length}/${res.totalItems} người dùng`);
        const start = (pageIndex - 1) * pageSize + 1;
        pageInfo.text(`Trang ${pageIndex}/${res.totalPages} (Từ ${start} đến ${start + res.items.length - 1})`);
    }
}

// Xóa tài khoản người dùng sau khi xác nhận
function deleteUser(index) {
    const user = users[index];
    if (!user) return;
    showConfirm(`Bạn có chắc chắn muốn xóa tài khoản <b>${user.userName}</b> không?`, async () => {
        const res = await deleteJsonData('/api/users', { deleteIds: [user.id] });
        if (res) {
            showMess('Xóa người dùng thành công', MsgStatus.SUCCESS);
            loadListUsers();
        }
    }, 'Xác nhận xóa');
}

// Khóa hoặc mở khóa tài khoản người dùng sau khi xác nhận
function toggleLockUser(index) {
    const user = users[index];
    if (!user) return;
    const actionText = user.isLocked ? 'mở khóa' : 'khóa';
    showConfirm(`Bạn có chắc chắn muốn ${actionText} tài khoản <b>${user.userName}</b> không?`, async () => {
        const res = await putJsonData(`/api/users/${user.id}/toggle-lock`, {});
        if (res) {
            showMess(`${user.isLocked ? 'Mở khóa' : 'Khóa'} tài khoản thành công`, MsgStatus.SUCCESS);
            loadListUsers();
        }
    }, `Xác nhận ${actionText} tài khoản`);
}