import { httpClient } from './httpClient'

export const authService = {
  /**
   * Đăng nhập với tài khoản/email và mật khẩu. Token lưu tự động vào cookie.
   */
  signIn: (account, password) => {
    return httpClient.post('/api/users/sign-in', { account, password })
  },

  /**
   * Làm mới phiên bằng cookie
   */
  refreshToken: () => {
    return httpClient.post('/api/users/refresh-token')
  },

  /**
   * Đăng xuất hệ thống và xóa cookie
   */
  signOut: () => {
    return httpClient.post('/api/users/sign-out')
  },

  /**
   * Lấy thông tin tài khoản đang đăng nhập (UserLoginSessionInfoDto)
   */
  getMe: () => {
    return httpClient.get('/api/users/me')
  },

  /**
   * Đổi mật khẩu tài khoản
   */
  changePassword: ({ oldPassword, newPassword, confirmPassword }) => {
    return httpClient.post('/api/users/change-password', {
      oldPassword,
      newPassword,
      confirmPassword
    })
  }
}
