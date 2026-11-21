<template>
  <span
    :class="[
      'base-badge',
      `base-badge--${variant}`,
      `base-badge--${size}`,
      { 'has-dot': dot }
    ]"
  >
    <span v-if="dot" class="badge-dot" :class="{ 'pulse': pulse }"></span>
    <span v-if="$slots.icon" class="badge-icon">
      <slot name="icon"></slot>
    </span>
    <slot></slot>
  </span>
</template>

<script setup>
defineProps({
  variant: {
    type: String,
    default: 'neutral',
    validator: (v) => ['danger', 'warning', 'success', 'info', 'neutral', 'primary'].includes(v)
  },
  size: {
    type: String,
    default: 'md',
    validator: (s) => ['sm', 'md', 'lg'].includes(s)
  },
  dot: {
    type: Boolean,
    default: false
  },
  pulse: {
    type: Boolean,
    default: false
  }
})
</script>

<style lang="scss" scoped>
.base-badge {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  font-weight: $font-weight-medium;
  border-radius: $radius-full;
  line-height: 1;
  white-space: nowrap;

  // Sizes
  &--sm {
    padding: 3px 8px;
    font-size: 11px;
  }

  &--md {
    padding: 5px 10px;
    font-size: 12px;
  }

  &--lg {
    padding: 6px 14px;
    font-size: 13px;
  }

  // Variants
  &--danger {
    background-color: $color-danger-bg;
    color: $color-danger;
    border: 1px solid $color-danger-border;
    .badge-dot { background-color: $color-danger; }
  }

  &--warning {
    background-color: $color-warning-bg;
    color: #b45309;
    border: 1px solid $color-warning-border;
    .badge-dot { background-color: $color-warning; }
  }

  &--success {
    background-color: $color-success-bg;
    color: #047857;
    border: 1px solid $color-success-border;
    .badge-dot { background-color: $color-success; }
  }

  &--info {
    background-color: $color-info-bg;
    color: #0369a1;
    border: 1px solid $color-info-border;
    .badge-dot { background-color: $color-info; }
  }

  &--primary {
    background-color: $color-primary-light;
    color: $color-primary;
    border: 1px solid $color-primary-border;
    .badge-dot { background-color: $color-primary; }
  }

  &--neutral {
    background-color: $color-bg-subtle;
    color: $color-text-secondary;
    border: 1px solid $color-border;
    .badge-dot { background-color: $color-text-muted; }
  }
}

.badge-dot {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  flex-shrink: 0;

  &.pulse {
    animation: pulse-dot 1.5s infinite;
  }
}

@keyframes pulse-dot {
  0% { transform: scale(0.95); opacity: 0.8; }
  50% { transform: scale(1.3); opacity: 1; }
  100% { transform: scale(0.95); opacity: 0.8; }
}

.badge-icon {
  display: inline-flex;
  align-items: center;
}
</style>
