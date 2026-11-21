<template>
  <div
    v-if="visible"
    :class="[
      'base-alert',
      `base-alert--${variant}`,
      { 'has-icon': !!$slots.icon || showDefaultIcon, 'is-centered': !title }
    ]"
  >
    <div v-if="$slots.icon || showDefaultIcon" class="base-alert__icon">
      <slot name="icon">
        <!-- Default Icons -->
        <!-- Danger / Error: Circle with X -->
        <svg v-if="variant === 'danger'" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
          <circle cx="12" cy="12" r="10"></circle>
          <line x1="15" y1="9" x2="9" y2="15"></line>
          <line x1="9" y1="9" x2="15" y2="15"></line>
        </svg>
        <!-- Warning: Alert Triangle -->
        <svg v-else-if="variant === 'warning'" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
          <path d="m21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3Z"></path>
          <line x1="12" y1="9" x2="12" y2="13"></line>
          <line x1="12" y1="17" x2="12.01" y2="17"></line>
        </svg>
        <!-- Success: Check Circle -->
        <svg v-else-if="variant === 'success'" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
          <circle cx="12" cy="12" r="10"></circle>
          <path d="m9 12 2 2 4-4"></path>
        </svg>
        <!-- Info: Info Circle -->
        <svg v-else width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
          <circle cx="12" cy="12" r="10"></circle>
          <line x1="12" y1="16" x2="12" y2="12"></line>
          <line x1="12" y1="8" x2="12.01" y2="8"></line>
        </svg>
      </slot>
    </div>

    <div class="base-alert__content">
      <h4 v-if="title" class="base-alert__title">{{ title }}</h4>
      <div class="base-alert__message">
        <slot></slot>
      </div>
    </div>

    <button v-if="closable" class="base-alert__close" @click="handleClose">
      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
        <line x1="18" y1="6" x2="6" y2="18"></line>
        <line x1="6" y1="6" x2="18" y2="18"></line>
      </svg>
    </button>
  </div>
</template>

<script setup>
import { ref } from 'vue'

const props = defineProps({
  variant: {
    type: String,
    default: 'info',
    validator: (v) => ['info', 'warning', 'danger', 'success'].includes(v)
  },
  title: {
    type: String,
    default: ''
  },
  closable: {
    type: Boolean,
    default: false
  },
  showDefaultIcon: {
    type: Boolean,
    default: true
  }
})

const emit = defineEmits(['close'])
const visible = ref(true)

const handleClose = () => {
  visible.value = false
  emit('close')
}
</script>

<style lang="scss" scoped>
.base-alert {
  display: flex;
  align-items: flex-start;
  gap: $spacing-3;
  padding: $spacing-3 $spacing-4;
  border-radius: $radius-md;
  border: 1px solid transparent;
  font-size: $font-sm;
  line-height: 1.45;

  &.is-centered {
    align-items: center;

    .base-alert__icon {
      margin-top: 0;
    }
  }

  &__icon {
    flex-shrink: 0;
    display: flex;
    align-items: center;
    margin-top: 1px;
  }

  &__content {
    flex: 1;
    display: flex;
    flex-direction: column;
    gap: 2px;
  }

  &__title {
    font-size: $font-sm;
    font-weight: $font-weight-semibold;
  }

  &__message {
    color: inherit;
  }

  &__close {
    flex-shrink: 0;
    color: inherit;
    opacity: 0.6;
    padding: 2px;
    border-radius: $radius-xs;
    transition: opacity $transition-fast;

    &:hover {
      opacity: 1;
    }
  }

  // Variants
  &--info {
    background-color: $color-info-bg;
    border-color: $color-info-border;
    color: #0369a1;
  }

  &--warning {
    background-color: $color-warning-bg;
    border-color: $color-warning-border;
    color: #b45309;
  }

  &--danger {
    background-color: $color-danger-bg;
    border-color: $color-danger-border;
    color: #b91c1c;
  }

  &--success {
    background-color: $color-success-bg;
    border-color: $color-success-border;
    color: #047857;
  }
}
</style>
