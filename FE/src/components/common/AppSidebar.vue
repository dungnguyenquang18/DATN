<template>
  <aside class="app-sidebar">
    <div class="sidebar-section">
      <span class="section-title">GIÁM SÁT VẬN HÀNH</span>
      <nav class="sidebar-nav">
        <router-link to="/dashboard" class="nav-item">
          <svg class="nav-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <rect width="7" height="9" x="3" y="3" rx="1"></rect>
            <rect width="7" height="5" x="14" y="3" rx="1"></rect>
            <rect width="7" height="9" x="14" y="12" rx="1"></rect>
            <rect width="7" height="5" x="3" y="16" rx="1"></rect>
          </svg>
          <span class="nav-label">Trạng thái & Cảnh báo</span>
          <span v-if="alertsStore.highRiskAlertsCount > 0" class="nav-counter">
            {{ alertsStore.highRiskAlertsCount }}
          </span>
        </router-link>

        <router-link to="/history" class="nav-item">
          <svg class="nav-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <polyline points="22 12 18 12 15 21 9 3 6 12 2 12"></polyline>
          </svg>
          <span class="nav-label">Tra cứu lịch sử dự báo</span>
        </router-link>

        <router-link to="/quality" class="nav-item">
          <svg class="nav-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <path d="M12 2v20M17 5H9.5a3.5 3.5 0 0 0 0 7h5a3.5 3.5 0 0 1 0 7H6"></path>
          </svg>
          <span class="nav-label">Chất lượng dữ liệu (PSI)</span>
        </router-link>
      </nav>
    </div>

    <div class="sidebar-section">
      <span class="section-title">HỆ THỐNG & CẤU HÌNH</span>
      <nav class="sidebar-nav">
        <router-link to="/devices" class="nav-item">
          <svg class="nav-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <rect width="20" height="8" x="2" y="2" rx="2" ry="2"></rect>
            <rect width="20" height="8" x="2" y="14" rx="2" ry="2"></rect>
            <line x1="6" x2="6.01" y1="6" y2="6"></line>
            <line x1="6" x2="6.01" y1="18" y2="18"></line>
          </svg>
          <span class="nav-label">Quản lý thiết bị</span>
        </router-link>

        <router-link to="/models" class="nav-item">
          <svg class="nav-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <path d="m12 3-1.912 5.813a2 2 0 0 1-1.275 1.275L3 12l5.813 1.912a2 2 0 0 1 1.275 1.275L12 21l1.912-5.813a2 2 0 0 1 1.275-1.275L21 12l-5.813-1.912a2 2 0 0 1-1.275-1.275L12 3Z"></path>
          </svg>
          <span class="nav-label">Phiên bản mô hình</span>
        </router-link>

        <router-link to="/settings" class="nav-item">
          <svg class="nav-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <path d="M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2z"></path>
            <circle cx="12" cy="12" r="3"></circle>
          </svg>
          <span class="nav-label">Chính sách cảnh báo</span>
        </router-link>
      </nav>
    </div>

    <div class="sidebar-footer">
      <div class="system-status-box">
        <div class="status-header">
          <span class="badge-pulse-green"></span>
          <span>Hệ thống suy luận</span>
        </div>
        <p class="status-text">Hoạt động bình thường (chu kỳ 5 phút)</p>
      </div>
    </div>
  </aside>
</template>

<script setup>
import { useAlertsStore } from '@/stores/alerts'

const alertsStore = useAlertsStore()
</script>

<style lang="scss" scoped>
.app-sidebar {
  width: $sidebar-width;
  background-color: $color-bg-surface;
  border-right: 1px solid $color-border;
  display: flex;
  flex-direction: column;
  height: calc(100vh - #{$header-height});
  position: sticky;
  top: $header-height;
  padding: $spacing-5 $spacing-3;
  gap: $spacing-6;
  flex-shrink: 0;
}

.sidebar-section {
  display: flex;
  flex-direction: column;
  gap: $spacing-2;
}

.section-title {
  font-size: 11px;
  font-weight: $font-weight-bold;
  color: $color-text-muted;
  letter-spacing: 0.05em;
  padding: 0 $spacing-3;
}

.sidebar-nav {
  display: flex;
  flex-direction: column;
  gap: 3px;
}

.nav-item {
  display: flex;
  align-items: center;
  gap: $spacing-3;
  padding: 9px 12px;
  border-radius: $radius-md;
  color: $color-text-secondary;
  font-size: $font-sm;
  font-weight: $font-weight-medium;
  transition: all $transition-fast;

  &:hover {
    background-color: $color-bg-subtle;
    color: $color-text-main;
  }

  &.router-link-active {
    background-color: $color-primary-light;
    color: $color-primary;
    font-weight: $font-weight-semibold;

    .nav-icon {
      color: $color-primary;
    }
  }
}

.nav-icon {
  flex-shrink: 0;
  color: $color-text-muted;
}

.nav-label {
  flex: 1;
  @include text-truncate;
}

.nav-counter {
  background-color: $color-danger;
  color: #fff;
  font-size: 11px;
  font-weight: $font-weight-bold;
  padding: 1px 7px;
  border-radius: $radius-full;
  line-height: 1.3;
}

.sidebar-footer {
  margin-top: auto;
}

.system-status-box {
  background-color: $color-bg-subtle;
  border: 1px solid $color-border;
  border-radius: $radius-md;
  padding: $spacing-3;
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.status-header {
  display: flex;
  align-items: center;
  gap: 6px;
  font-size: $font-xs;
  font-weight: $font-weight-semibold;
  color: $color-text-main;
}

.status-text {
  font-size: 11px;
  color: $color-text-muted;
}
</style>
