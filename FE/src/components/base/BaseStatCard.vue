<template>
  <div :class="['base-stat-card', `status-${status}`]">
    <div class="stat-main">
      <p class="stat-title">{{ title }}</p>
      <div class="stat-value-group">
        <span class="stat-value">{{ value }}</span>
        <span v-if="unit" class="stat-unit">{{ unit }}</span>
      </div>
      <p v-if="description" class="stat-desc">{{ description }}</p>
    </div>

    <div v-if="$slots.icon" class="stat-icon-wrapper">
      <slot name="icon"></slot>
    </div>
  </div>
</template>

<script setup>
defineProps({
  title: {
    type: String,
    required: true
  },
  value: {
    type: [String, Number],
    required: true
  },
  unit: {
    type: String,
    default: ''
  },
  description: {
    type: String,
    default: ''
  },
  status: {
    type: String,
    default: 'normal',
    validator: (s) => ['normal', 'success', 'warning', 'danger', 'info'].includes(s)
  }
})
</script>

<style lang="scss" scoped>
.base-stat-card {
  background-color: $color-bg-surface;
  border: 1px solid $color-border;
  border-radius: $radius-lg;
  padding: $spacing-4 $spacing-5;
  display: flex;
  align-items: center;
  justify-content: space-between;
  box-shadow: $shadow-xs;
  transition: transform $transition-fast, box-shadow $transition-fast;

  &:hover {
    box-shadow: $shadow-sm;
  }

  // Accent edge based on status
  &.status-danger {
    border-left: 4px solid $color-danger;
  }
  &.status-warning {
    border-left: 4px solid $color-warning;
  }
  &.status-success {
    border-left: 4px solid $color-success;
  }
  &.status-info {
    border-left: 4px solid $color-primary;
  }
}

.stat-main {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.stat-title {
  font-size: $font-xs;
  font-weight: $font-weight-medium;
  color: $color-text-secondary;
  text-transform: uppercase;
  letter-spacing: 0.04em;
}

.stat-value-group {
  display: flex;
  align-items: baseline;
  gap: 4px;
}

.stat-value {
  font-size: $font-2xl;
  font-weight: $font-weight-bold;
  color: $color-text-main;
  line-height: 1.1;
  font-family: $font-mono;
}

.stat-unit {
  font-size: $font-xs;
  font-weight: $font-weight-medium;
  color: $color-text-muted;
}

.stat-desc {
  font-size: 11px;
  color: $color-text-secondary;
  margin-top: 2px;
}

.stat-icon-wrapper {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 44px;
  height: 44px;
  border-radius: $radius-md;
  background-color: $color-bg-subtle;
  color: $color-text-secondary;
  flex-shrink: 0;
}

.status-danger .stat-icon-wrapper {
  background-color: $color-danger-bg;
  color: $color-danger;
}

.status-warning .stat-icon-wrapper {
  background-color: $color-warning-bg;
  color: $color-warning;
}

.status-success .stat-icon-wrapper {
  background-color: $color-success-bg;
  color: $color-success;
}

.status-info .stat-icon-wrapper {
  background-color: $color-primary-light;
  color: $color-primary;
}
</style>
