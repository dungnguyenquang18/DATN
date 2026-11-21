import { reactive } from 'vue'

export const toastState = reactive({
  toasts: []
})

let idCounter = 0

export const toast = {
  /**
   * Hiển thị thông báo Toast
   * @param {Object} options - { type, message, duration, closable }
   * @returns {number} ID của toast
   */
  show(options = {}) {
    const id = ++idCounter
    const item = {
      id,
      type: options.type || 'success',
      message: options.message || '',
      duration: options.duration !== undefined ? options.duration : 3000,
      closable: options.closable !== undefined ? options.closable : true,
      visible: true
    }

    toastState.toasts.push(item)
    return id
  },

  /**
   * Thông báo thành công (màu xanh lá)
   */
  success(message, duration = 3000) {
    return this.show({ type: 'success', message, duration })
  },

  /**
   * Thông báo lỗi (màu đỏ)
   */
  error(message, duration = 3500) {
    return this.show({ type: 'error', message, duration })
  },

  /**
   * Thông báo cảnh báo (màu vàng/cam)
   */
  warning(message, duration = 3000) {
    return this.show({ type: 'warning', message, duration })
  },

  /**
   * Thông báo thông tin (màu xanh dương)
   */
  info(message, duration = 3000) {
    return this.show({ type: 'info', message, duration })
  },

  /**
   * Xóa một toast cụ thể
   */
  remove(id) {
    const idx = toastState.toasts.findIndex(t => t.id === id)
    if (idx !== -1) {
      toastState.toasts.splice(idx, 1)
    }
  },

  /**
   * Xóa toàn bộ toast đang hiển thị
   */
  clear() {
    toastState.toasts = []
  }
}
