import { createRouter, createWebHistory } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import DefaultLayout from '@/layouts/DefaultLayout.vue'
import AuthLayout from '@/layouts/AuthLayout.vue'

const routes = [
  {
    path: '/login',
    component: AuthLayout,
    children: [
      {
        path: '',
        name: 'Login',
        component: () => import('@/views/auth/LoginView.vue'),
        meta: { guestOnly: true }
      }
    ]
  },
  {
    path: '/',
    component: DefaultLayout,
    meta: { requiresAuth: true },
    children: [
      {
        path: '',
        redirect: '/dashboard'
      },
      {
        path: 'dashboard',
        name: 'Dashboard',
        component: () => import('@/views/dashboard/DashboardView.vue'),
        meta: { title: 'Trạng thái & Danh sách cảnh báo' }
      },
      {
        path: 'rca/:id',
        name: 'RcaDetail',
        component: () => import('@/views/rca/RcaDetailView.vue'),
        meta: { title: 'Chi tiết nguyên nhân cảnh báo (RCA)' }
      },
      {
        path: 'history',
        name: 'DeviceHistory',
        component: () => import('@/views/history/DeviceHistoryView.vue'),
        meta: { title: 'Tra cứu lịch sử dự báo thiết bị' }
      },
      {
        path: 'quality',
        name: 'DataQuality',
        component: () => import('@/views/quality/DataQualityView.vue'),
        meta: { title: 'Giám sát chất lượng dữ liệu (PSI)' }
      },
      {
        path: 'devices',
        name: 'Devices',
        component: () => import('@/views/devices/DeviceManagementView.vue'),
        meta: { title: 'Quản lý thiết bị giám sát' }
      },
      {
        path: 'models',
        name: 'Models',
        component: () => import('@/views/models/ModelManagementView.vue'),
        meta: { title: 'Quản lý phiên bản mô hình AI' }
      },
      {
        path: 'settings',
        name: 'Settings',
        component: () => import('@/views/settings/AlertPolicyView.vue'),
        meta: { title: 'Cấu hình chính sách cảnh báo' }
      }
    ]
  },
  {
    path: '/:pathMatch(.*)*',
    redirect: '/dashboard'
  }
]

const router = createRouter({
  history: createWebHistory(),
  routes
})

// Navigation Guard
router.beforeEach(async (to, from, next) => {
  const authStore = useAuthStore()

  // Kiểm tra phiên làm việc lần đầu tiên khi tải lại trang
  if (!authStore.isInitialized) {
    await authStore.checkAuth()
  }

  if (to.meta.requiresAuth && !authStore.isAuthenticated) {
    next({ name: 'Login' })
  } else if (to.meta.guestOnly && authStore.isAuthenticated) {
    next({ name: 'Dashboard' })
  } else {
    next()
  }
})

export default router
