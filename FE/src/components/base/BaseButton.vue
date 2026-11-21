<template>
  <button
    :type="type"
    :class="[
      'base-button',
      `base-button--${variant}`,
      `base-button--${size}`,
      { 'is-loading': loading, 'is-disabled': disabled || loading, 'is-block': block }
    ]"
    :disabled="disabled || loading"
    @click="$emit('click', $event)"
  >
    <span v-if="loading" class="spinner" aria-hidden="true"></span>
    <span v-if="$slots.icon && !loading" class="icon-prefix">
      <slot name="icon"></slot>
    </span>
    <span class="label">
      <slot></slot>
    </span>
    <span v-if="$slots['icon-right'] && !loading" class="icon-suffix">
      <slot name="icon-right"></slot>
    </span>
  </button>
</template>

<script setup>
defineProps({
  variant: {
    type: String,
    default: 'primary',
    validator: (v) => ['primary', 'secondary', 'danger', 'warning', 'success', 'ghost', 'outline'].includes(v)
  },
  size: {
    type: String,
    default: 'md',
    validator: (s) => ['sm', 'md', 'lg'].includes(s)
  },
  type: {
    type: String,
    default: 'button'
  },
  disabled: {
    type: Boolean,
    default: false
  },
  loading: {
    type: Boolean,
    default: false
  },
  block: {
    type: Boolean,
    default: false
  }
})

defineEmits(['click'])
</script>

<style lang="scss" scoped>
.base-button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  font-weight: $font-weight-medium;
  border-radius: $radius-md;
  transition: all $transition-fast;
  user-select: none;
  white-space: nowrap;
  gap: $spacing-2;

  &.is-block {
    width: 100%;
  }

  &.is-disabled {
    opacity: 0.6;
    cursor: not-allowed;
    pointer-events: none;
  }

  // Sizes
  &--sm {
    height: 32px;
    padding: 0 $spacing-3;
    font-size: $font-xs;
  }

  &--md {
    height: 40px;
    padding: 0 $spacing-4;
    font-size: $font-sm;
  }

  &--lg {
    height: 46px;
    padding: 0 $spacing-6;
    font-size: $font-base;
  }

  // Variants
  &--primary {
    background-color: $color-primary;
    color: $color-text-white;
    border: 1px solid transparent;

    &:hover:not(.is-disabled) {
      background-color: $color-primary-hover;
      box-shadow: $shadow-sm;
    }
  }

  &--secondary {
    background-color: $color-bg-subtle;
    color: $color-text-main;
    border: 1px solid $color-border;

    &:hover:not(.is-disabled) {
      background-color: $color-bg-hover;
      border-color: $color-border-strong;
    }
  }

  &--outline {
    background-color: transparent;
    color: $color-primary;
    border: 1px solid $color-primary;

    &:hover:not(.is-disabled) {
      background-color: $color-primary-light;
    }
  }

  &--danger {
    background-color: $color-danger;
    color: $color-text-white;
    border: 1px solid transparent;

    &:hover:not(.is-disabled) {
      background-color: $color-danger-hover;
    }
  }

  &--warning {
    background-color: $color-warning;
    color: $color-text-white;
    border: 1px solid transparent;

    &:hover:not(.is-disabled) {
      background-color: $color-warning-hover;
    }
  }

  &--success {
    background-color: $color-success;
    color: $color-text-white;
    border: 1px solid transparent;

    &:hover:not(.is-disabled) {
      background-color: $color-success-hover;
    }
  }

  &--ghost {
    background-color: transparent;
    color: $color-text-secondary;
    border: 1px solid transparent;

    &:hover:not(.is-disabled) {
      background-color: $color-bg-subtle;
      color: $color-text-main;
    }
  }
}

.spinner {
  width: 14px;
  height: 14px;
  border: 2px solid rgba(255, 255, 255, 0.4);
  border-top-color: currentColor;
  border-radius: 50%;
  animation: spin 0.8s linear infinite;
}

@keyframes spin {
  to { transform: rotate(360deg); }
}

.icon-prefix, .icon-suffix {
  display: inline-flex;
  align-items: center;
}
</style>
