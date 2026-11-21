<template>
  <Teleport to="body">
    <Transition name="modal-fade">
      <div v-if="modelValue" class="modal-backdrop" @click.self="handleBackdropClick">
        <div class="modal-container" :style="{ maxWidth: width }">
          <div class="modal-header">
            <div class="modal-title-group">
              <h3 class="modal-title">{{ title }}</h3>
              <p v-if="subtitle" class="modal-subtitle">{{ subtitle }}</p>
            </div>
            <button class="modal-close" @click="close">
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                <line x1="18" y1="6" x2="6" y2="18"></line>
                <line x1="6" y1="6" x2="18" y2="18"></line>
              </svg>
            </button>
          </div>

          <div class="modal-body">
            <slot></slot>
          </div>

          <div v-if="$slots.footer" class="modal-footer">
            <slot name="footer"></slot>
          </div>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup>
const props = defineProps({
  modelValue: {
    type: Boolean,
    default: false
  },
  title: {
    type: String,
    default: ''
  },
  subtitle: {
    type: String,
    default: ''
  },
  width: {
    type: String,
    default: '540px'
  },
  closeOnBackdrop: {
    type: Boolean,
    default: true
  }
})

const emit = defineEmits(['update:modelValue', 'close'])

const close = () => {
  emit('update:modelValue', false)
  emit('close')
}

const handleBackdropClick = () => {
  if (props.closeOnBackdrop) {
    close()
  }
}
</script>

<style lang="scss" scoped>
.modal-backdrop {
  position: fixed;
  inset: 0;
  z-index: 1000;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: $spacing-4;
  background-color: rgba(15, 23, 42, 0.45);
  backdrop-filter: blur(2px);
}

.modal-container {
  width: 100%;
  background: $color-bg-surface;
  border-radius: $radius-lg;
  box-shadow: $shadow-dropdown;
  display: flex;
  flex-direction: column;
  max-height: 90vh;
  overflow: hidden;
  border: 1px solid $color-border;
}

.modal-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: $spacing-4 $spacing-5;
  border-bottom: 1px solid $color-border;
}

.modal-title {
  font-size: $font-base;
  font-weight: $font-weight-semibold;
  color: $color-text-main;
}

.modal-subtitle {
  font-size: $font-xs;
  color: $color-text-secondary;
  margin-top: 2px;
}

.modal-close {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 32px;
  height: 32px;
  border-radius: $radius-sm;
  color: $color-text-muted;
  transition: all $transition-fast;

  &:hover {
    color: $color-text-main;
    background-color: $color-bg-subtle;
  }
}

.modal-body {
  padding: $spacing-5;
  overflow-y: auto;
  @include custom-scrollbar(5px);
}

.modal-footer {
  display: flex;
  align-items: center;
  justify-content: flex-end;
  gap: $spacing-3;
  padding: $spacing-4 $spacing-5;
  background-color: $color-bg-subtle;
  border-top: 1px solid $color-border;
}

// Transitions
.modal-fade-enter-active,
.modal-fade-leave-active {
  transition: opacity $transition-normal;
  .modal-container {
    transition: transform $transition-normal, opacity $transition-normal;
  }
}

.modal-fade-enter-from,
.modal-fade-leave-to {
  opacity: 0;
  .modal-container {
    transform: scale(0.96) translateY(-10px);
    opacity: 0;
  }
}
</style>
