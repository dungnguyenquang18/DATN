<template>
  <div :class="['base-input-group', { 'has-error': !!error, 'is-disabled': disabled }]">
    <label v-if="label" class="base-input__label">
      {{ label }}
      <span v-if="required" class="required-star">*</span>
    </label>

    <!-- Tooltip tích hợp: Khi có error hiển thị tooltip đỏ, bình thường hiển thị tooltip đen nếu có -->
    <BaseTooltip
      block
      :content="activeTooltipContent"
      :variant="activeTooltipVariant"
      :disabled="!activeTooltipContent"
      placement="auto"
    >
      <div class="base-input__wrapper">
        <span v-if="$slots.prefix" class="base-input__prefix">
          <slot name="prefix"></slot>
        </span>

        <input
          :type="actualInputType"
          :value="modelValue"
          :placeholder="placeholder"
          :disabled="disabled"
          :readonly="readonly"
          :min="min"
          :max="max"
          :step="step"
          class="base-input__field"
          @input="$emit('update:modelValue', $event.target.value)"
          @focus="$emit('focus', $event)"
          @blur="$emit('blur', $event)"
        />

        <span v-if="$slots.suffix || type === 'password'" class="base-input__suffix">
          <slot name="suffix">
            <BaseTooltip
              v-if="type === 'password'"
              :content="isPasswordVisible ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'"
              placement="top"
            >
              <button
                type="button"
                class="password-toggle-btn"
                @click="isPasswordVisible = !isPasswordVisible"
              >
                <!-- Biểu tượng ẩn mật khẩu -->
                <svg v-if="isPasswordVisible" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                  <path d="M9.88 9.88a3 3 0 1 0 4.24 4.24"></path>
                  <path d="M10.73 5.08A10.43 10.43 0 0 1 12 5c7 0 10 7 10 7a13.16 13.16 0 0 1-1.67 2.68"></path>
                  <path d="M6.61 6.61A13.526 13.526 0 0 0 2 12s3 7 10 7a9.74 9.74 0 0 0 5.39-1.61"></path>
                  <line x1="2" y1="2" x2="22" y2="22"></line>
                </svg>
                <!-- Biểu tượng hiện mật khẩu -->
                <svg v-else width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
                  <path d="M2 12s3-7 10-7 10 7 10 7-3 7-10 7-10-7-10-7Z"></path>
                  <circle cx="12" cy="12" r="3"></circle>
                </svg>
              </button>
            </BaseTooltip>
          </slot>
        </span>
      </div>
    </BaseTooltip>

    <!-- Helper text hiển thị dưới ô nếu không có lỗi -->
    <p v-if="helperText && !error" class="base-input__helper">{{ helperText }}</p>
  </div>
</template>

<script setup>
import { ref, computed } from 'vue'
import BaseTooltip from './BaseTooltip.vue'

const props = defineProps({
  modelValue: {
    type: [String, Number],
    default: ''
  },
  label: {
    type: String,
    default: ''
  },
  placeholder: {
    type: String,
    default: ''
  },
  type: {
    type: String,
    default: 'text'
  },
  error: {
    type: String,
    default: ''
  },
  tooltip: {
    type: String,
    default: ''
  },
  helperText: {
    type: String,
    default: ''
  },
  required: {
    type: Boolean,
    default: false
  },
  disabled: {
    type: Boolean,
    default: false
  },
  readonly: {
    type: Boolean,
    default: false
  },
  min: [Number, String],
  max: [Number, String],
  step: [Number, String]
})

defineEmits(['update:modelValue', 'focus', 'blur'])

const isPasswordVisible = ref(false)

const actualInputType = computed(() => {
  if (props.type === 'password') {
    return isPasswordVisible.value ? 'text' : 'password'
  }
  return props.type
})

// Xác định nội dung và biến thể của Tooltip
const activeTooltipContent = computed(() => {
  if (props.error) return props.error
  if (props.tooltip) return props.tooltip
  return ''
})

const activeTooltipVariant = computed(() => {
  if (props.error) return 'error'
  return 'default'
})
</script>

<style lang="scss" scoped>
.base-input-group {
  display: flex;
  flex-direction: column;
  gap: 6px;
  width: 100%;

  &.is-disabled {
    opacity: 0.6;
    pointer-events: none;
  }
}

.base-input__label {
  font-size: $font-xs;
  font-weight: $font-weight-medium;
  color: $color-text-secondary;

  .required-star {
    color: $color-danger;
    margin-left: 2px;
  }
}

.base-input__wrapper {
  position: relative;
  display: flex;
  align-items: center;
  background-color: $color-bg-surface;
  border: 1px solid $color-border;
  border-radius: $radius-md;
  transition: all $transition-fast;

  &:focus-within {
    border-color: $color-primary;
    box-shadow: 0 0 0 3px rgba(37, 99, 235, 0.12);
  }
}

// Khi có lỗi: Border chuyển thành màu đỏ, focus cũng có viền đỏ
.has-error .base-input__wrapper {
  border-color: $color-danger !important;
  box-shadow: 0 0 0 1px $color-danger;

  &:focus-within {
    box-shadow: 0 0 0 3px rgba(239, 68, 68, 0.15) !important;
  }
}

.base-input__field {
  width: 100%;
  height: 40px;
  padding: 0 $spacing-3;
  font-size: $font-sm;
  color: $color-text-main;
  background: transparent;
  border: none;
  outline: none;

  &::placeholder {
    color: $color-text-muted;
  }
}

.base-input__prefix {
  padding-left: $spacing-3;
  display: flex;
  align-items: center;
  color: $color-text-muted;
}

.base-input__suffix {
  padding-right: $spacing-3;
  display: flex;
  align-items: center;
  color: $color-text-muted;
}

.password-toggle-btn {
  background: none;
  border: none;
  padding: 4px;
  margin: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  color: $color-text-muted;
  cursor: pointer;
  border-radius: $radius-sm;
  transition: color $transition-fast;

  &:hover {
    color: $color-text-main;
  }
}

.base-input__helper {
  font-size: 11px;
  color: $color-text-muted;
}
</style>
