import { reactive } from 'vue'

export const messageBoxState = reactive({
  visible: false,
  type: 'info',
  title: '',
  message: '',
  buttons: null,
  width: '450px',
  closeOnBackdrop: false,
  resolve: null
})

export const messageBox = {
  /**
   * Hiển thị hộp thoại tùy biến
   * @param {Object} options - { type, message, title, buttons, width, closeOnBackdrop }
   * @returns {Promise<string>} Tên action của nút được click ('confirm', 'cancel', 'close', ...)
   */
  show(options = {}) {
    return new Promise((resolve) => {
      messageBoxState.type = options.type || 'info'
      messageBoxState.title = options.title || ''
      messageBoxState.message = options.message || ''
      messageBoxState.buttons = options.buttons || null
      messageBoxState.width = options.width || '450px'
      messageBoxState.closeOnBackdrop = Boolean(options.closeOnBackdrop)
      messageBoxState.resolve = resolve
      messageBoxState.visible = true
    })
  },

  /**
   * Hộp thoại xác nhận (Warning với 2 nút Hủy và Xác nhận)
   * @param {string} message - Nội dung câu hỏi xác nhận
   * @param {Object} options - Tùy chọn bổ sung (title, buttons, ...)
   * @returns {Promise<boolean>} true nếu đồng ý, false nếu hủy
   */
  confirm(message, options = {}) {
    const buttons = options.buttons || [
      { text: 'Hủy', type: 'secondary', position: 'right', action: 'cancel' },
      { text: options.confirmText || 'Xác nhận', type: options.confirmType || 'danger', position: 'right', action: 'confirm' }
    ]

    return this.show({
      type: 'warning',
      message,
      title: options.title || '',
      buttons,
      ...options
    }).then(action => action === 'confirm' || action === 'ok')
  },

  /**
   * Hộp thoại thông báo lỗi (Error với 1 nút Đóng)
   */
  error(message, options = {}) {
    return this.show({
      type: 'error',
      message,
      title: options.title || '',
      ...options
    })
  },

  /**
   * Hộp thoại thông báo cảnh báo
   */
  warning(message, options = {}) {
    return this.show({
      type: 'warning',
      message,
      title: options.title || '',
      ...options
    })
  },

  /**
   * Hộp thoại thông tin chung (Info với 1 nút Đóng)
   */
  info(message, options = {}) {
    return this.show({
      type: 'info',
      message,
      title: options.title || '',
      ...options
    })
  },

  /**
   * Hộp thoại thành công
   */
  success(message, options = {}) {
    return this.show({
      type: 'success',
      message,
      title: options.title || '',
      ...options
    })
  },

  /**
   * Đóng hộp thoại lập tức và giải quyết Promise
   */
  close(action = 'close') {
    messageBoxState.visible = false
    if (typeof messageBoxState.resolve === 'function') {
      const resolver = messageBoxState.resolve
      messageBoxState.resolve = null
      resolver(action)
    }
  }
}
