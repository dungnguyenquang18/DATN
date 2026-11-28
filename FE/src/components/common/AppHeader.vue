<template>
  <header class="app-header">
    <div class="header-left">
      <div class="brand">
        <div class="brand-icon">
          <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round">
            <rect x="2" y="2" width="20" height="8" rx="2" ry="2"></rect>
            <rect x="2" y="14" width="20" height="8" rx="2" ry="2"></rect>
            <line x1="6" y1="6" x2="6.01" y2="6"></line>
            <line x1="6" y1="18" x2="6.01" y2="18"></line>
          </svg>
        </div>
        <div class="brand-info">
          <h1 class="brand-title">NOC Core Anomaly AI</h1>
          <span class="brand-sub">Giám sát & dự báo sự cố mạng lõi (5 phút/chu kỳ)</span>
        </div>
      </div>
    </div>

    <div class="header-center">
      <CycleTimerBadge
        :current-cycle="cycleDisplayTime"
        @cycle-trigger="handleCycleRefresh"
      />
    </div>

    <div class="header-right">
      <div class="user-profile">
        <div class="user-avatar">
          <span>{{ userAvatarInitial }}</span>
        </div>
        <div class="user-meta">
          <span class="user-name">{{ authStore.userFullName }}</span>
          <span class="user-role">{{ authStore.userRole }}</span>
        </div>
      </div>

      <BaseTooltip content="Đăng xuất" placement="bottom">
        <button class="logout-btn" @click="handleLogout">
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"></path>
            <polyline points="16 17 21 12 16 7"></polyline>
            <line x1="21" y1="12" x2="9" y2="12"></line>
          </svg>
        </button>
      </BaseTooltip>
    </div>
  </header>
</template>

<script setup>
import { computed } from 'vue'
import { useAuthStore } from '@/stores/auth'
import { useAlertsStore } from '@/stores/alerts'
import { useRouter } from 'vue-router'
import { formatDateTimeVN } from '@/utils/date'
import CycleTimerBadge from '@/components/common/CycleTimerBadge.vue'
import BaseTooltip from '@/components/base/BaseTooltip.vue'

const authStore = useAuthStore()
const alertsStore = useAlertsStore()
const router = useRouter()

const cycleDisplayTime = computed(() => {
  if (alertsStore.activeRun?.windowEndUtc) {
    return formatDateTimeVN(alertsStore.activeRun.windowEndUtc, 'compact')
  }
  return 'Chưa có chu kỳ'
})

const userAvatarInitial = computed(() => {
  const name = authStore.userFullName
  return name ? name.charAt(0).toUpperCase() : 'N'
})

const handleCycleRefresh = async () => {
  const wasViewingLatest = !alertsStore.selectedRunId || alertsStore.selectedRunId === alertsStore.latestRun?.id
  await alertsStore.fetchRuns()
  if (wasViewingLatest && alertsStore.latestRun?.id) {
    alertsStore.selectedRunId = alertsStore.latestRun.id
  }
  await alertsStore.fetchAlerts(alertsStore.selectedRunId)
}

const handleLogout = async () => {
  await authStore.logout()
  router.push('/login')
}
</script>

<style lang="scss" scoped>
.app-header {
  height: $header-height;
  background-color: $color-bg-surface;
  border-bottom: 1px solid $color-border;
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 0 $spacing-6;
  position: sticky;
  top: 0;
  z-index: 100;
  box-shadow: $shadow-xs;
}

.header-left {
  display: flex;
  align-items: center;
}

.brand {
  display: flex;
  align-items: center;
  gap: $spacing-3;
}

.brand-icon {
  width: 38px;
  height: 38px;
  border-radius: $radius-md;
  background: linear-gradient(135deg, $color-primary, #1d4ed8);
  display: flex;
  align-items: center;
  justify-content: center;
  color: white;
  box-shadow: $shadow-sm;
}

.brand-info {
  display: flex;
  flex-direction: column;
}

.brand-title {
  font-size: $font-base;
  font-weight: $font-weight-bold;
  color: $color-text-main;
  line-height: 1.2;
}

.brand-sub {
  font-size: $font-xs;
  color: $color-text-muted;
}

.header-center {
  display: flex;
  align-items: center;
  flex-shrink: 0;
}

.header-right {
  display: flex;
  align-items: center;
  gap: $spacing-4;
  flex-shrink: 0;
}

.user-profile {
  display: flex;
  align-items: center;
  gap: $spacing-3;
  flex-shrink: 0;
}

.user-avatar {
  width: 34px;
  height: 34px;
  min-width: 34px;
  min-height: 34px;
  border-radius: 50%;
  background-color: #eff6ff;
  color: $color-primary;
  border: 1px solid #bfdbfe;
  display: flex;
  align-items: center;
  justify-content: center;
  font-weight: $font-weight-bold;
  font-size: $font-sm;
  flex-shrink: 0;
}

.user-meta {
  display: flex;
  flex-direction: column;
  white-space: nowrap;

  .user-name {
    font-size: $font-sm;
    font-weight: $font-weight-semibold;
    color: $color-text-main;
    line-height: 1.2;
    white-space: nowrap;
  }

  .user-role {
    font-size: $font-xs;
    color: $color-text-muted;
    white-space: nowrap;
  }
}

.logout-btn {
  background: none;
  border: none;
  width: 34px;
  height: 34px;
  min-width: 34px;
  min-height: 34px;
  padding: 0;
  color: $color-text-muted;
  border-radius: $radius-md;
  cursor: pointer;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
  transition: all 0.2s;

  &:hover {
    color: $color-danger;
    background-color: rgba($color-danger, 0.08);
  }
}
</style>
