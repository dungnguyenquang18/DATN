$(document).ready(() => {
    hideLoading();

    // Check query param xem có thông báo hay không
    const message = getQueryParam('msg');
    const msgStatus = getQueryParam('msgStatus') || MsgStatus.INFO;
    if (message) {
        showMess(message, msgStatus);
    }
});