import { defineStore } from 'pinia'
import { ref, computed } from 'vue'
import { authService } from '@/services/authService'
import { signalrService } from '@/services/signalrService'

export const useAuthStore = defineStore('auth', () => {
  const user = ref(JSON.parse(localStorage.getItem('noc_user') || 'null'))
  const isInitialized = ref(false)
  const loading = ref(false)

  const isAuthenticated = computed(() => !!user.value)
  const userFullName = computed(() => {
    if (!user.value) return 'Kỹ sư NOC'
    if (user.value.firstName || user.value.lastName) {
      return `${user.value.lastName || ''} ${user.value.firstName || ''}`.trim()
    }
    return user.value.userName || 'Kỹ sư NOC'
  })
  const userRole = computed(() => {
    if (!user.value || !user.value.roles || user.value.roles.length === 0) return 'Kỹ sư NOC'
    return user.value.roles.join(', ')
  })

  /**
   * Khởi tạo kiểm tra phiên đăng nhập: ưu tiên lấy từ bộ nhớ đệm nếu đã đăng nhập
   */
  const checkAuth = async () => {
    const cached = localStorage.getItem('noc_user')
    if (cached) {
      try {
        user.value = JSON.parse(cached)
        signalrService.start()
        isInitialized.value = true
        return true
      } catch (e) {
        localStorage.removeItem('noc_user')
      }
    }

    try {
      const me = await authService.getMe()
      user.value = me
      localStorage.setItem('noc_user', JSON.stringify(me))
      signalrService.start()
      return true
    } catch (err) {
      user.value = null
      return false
    } finally {
      isInitialized.value = true
    }
  }

  const login = async (account, password) => {
    loading.value = true
    try {
      const res = await authService.signIn(account, password)
      if (res && res.id) {
        user.value = res
      } else {
        user.value = await authService.getMe()
      }
      localStorage.setItem('noc_user', JSON.stringify(user.value))
      signalrService.start()
      return user.value
    } finally {
      loading.value = false
    }
  }

  /**
   * Chế độ vào nhanh Dashboard phục vụ phát triển & xem trước giao diện
   */
  const bypassLogin = (role = 'Admin') => {
    user.value = {
      id: '00000000-0000-0000-0000-000000000001',
      userName: 'admin',
      firstName: 'Kỹ sư',
      lastName: 'Trực NOC',
      email: 'engineer@noc.internal',
      roles: [role, 'Noc'],
      token: null
    }
    localStorage.setItem('noc_user', JSON.stringify(user.value))
    isInitialized.value = true
    return user.value
  }

  const logout = async () => {
    try {
      await authService.signOut()
    } catch (e) {
      // Bỏ qua lỗi mạng khi logout
    } finally {
      signalrService.stop()
      user.value = null
      localStorage.removeItem('noc_user')
    }
  }

  if (typeof window !== 'undefined') {
    window.addEventListener('auth:expired', () => {
      logout()
    })
  }

  return {
    user,
    isInitialized,
    loading,
    isAuthenticated,
    userFullName,
    userRole,
    checkAuth,
    login,
    bypassLogin,
    logout
  }
})
