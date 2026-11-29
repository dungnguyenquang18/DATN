$(document).ready(() => {
    var currentPath = window.location.pathname;
    $('.nav-item').each((index, item) => {
        if ($(item).attr('href') == currentPath) {
            $(item).addClass('active')
        }
    });

    // Thiết lập pageLabel
    $('#pageLabel').text(document.title);

    // Thiết lập username
    const userName = sessionStorage.getItem("userName");
    if (userName) {
        $('#loggedInUserName').text(userName);
    } else {
        goToPage("/admin/login", "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập để tiếp tục");
    }

    $('#btnLogout').click(() => logout());
});

async function logout() {
    const res = await postJsonData("/api/users/sign-out", {});
    if (res) {
        sessionStorage.removeItem('userName');
        goToPage("/admin/login", "Đã đăng xuất");
    }
}