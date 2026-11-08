$('#btnLogin').click(async function (e) {
    e.preventDefault();

    const loginData = {
        account: $('#account').val(),
        password: $('#password').val()
    };

    const res = await postJsonData('/api/users/sign-in', loginData);
    const returnUrl = getQueryParam('returnUrl') || '/admin';
    if (res) {
        // Lưu thông tin vào phiên đăng nhập
        sessionStorage.setItem('userName', res.userName);

        goToPage(returnUrl, "Đăng nhập thành công, xin chào " + res.userName, MsgStatus.SUCCESS);
    }
});

$('#showPassword').change(function (e) {
    $('#password').attr('type', this.checked ? 'text':'password');
});