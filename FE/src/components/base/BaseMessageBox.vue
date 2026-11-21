<template>
  <Teleport to="body">
    <Transition name="msgbox-fade">
      <div
        v-if="modelValue"
        class="base-msgbox__backdrop"
        tabindex="-1"
        @click.self="handleBackdropClick"
        @keydown.esc="handleEsc"
      >
        <div
          class="base-msgbox__card"
          :style="{ width, maxWidth: '92vw' }"
          role="dialog"
          aria-modal="true"
        >
          <!-- Nội dung chính: Icon + Message -->
          <div class="base-msgbox__body">
            <!-- Icon theo type -->
            <div :class="['base-msgbox__icon', `base-msgbox__icon--${normalizedType}`]">
              <!-- Error: Vòng tròn đỏ, dấu chấm than ! -->
              <svg v-if="normalizedType === 'error'" width="22" height="22" viewBox="0 0 24 24" fill="none">
                <path d="M12 7V13" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" />
                <circle cx="12" cy="17" r="1.25" fill="currentColor" />
              </svg>

              <!-- Warning: Vòng tròn cam/vàng, dấu chấm than ! -->
              <svg v-else-if="normalizedType === 'warning'" width="22" height="22" viewBox="0 0 24 24" fill="none">
                <path d="M12 7V13" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" />
                <circle cx="12" cy="17" r="1.25" fill="currentColor" />
              </svg>

              <!-- Info: Vòng tròn xanh dương, chữ i -->
              <svg v-else-if="normalizedType === 'info'" width="22" height="22" viewBox="0 0 24 24" fill="none">
                <circle cx="12" cy="7.5" r="1.25" fill="currentColor" />
                <path d="M12 11V16.5" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" />
              </svg>

              <!-- Success: Vòng tròn xanh lá, dấu tích ✓ -->
              <svg v-else width="22" height="22" viewBox="0 0 24 24" fill="none">
                <path d="M7 12.5L10.5 16L17 9" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round" />
              </svg>
            </div>

            <!-- Khối nội dung văn bản -->
            <div class="base-msgbox__content">
              <h4 v-if="title" class="base-msgbox__title">{{ title }}</h4>
              <div class="base-msgbox__message">
                <slot>{{ message }}</slot>
              </div>
            </div>
          </div>

          <!-- Danh sách các nút (vị trí: left, center, right) -->
          <div class="base-msgbox__footer" :class="footerAlignmentClass">
            <!-- Nhóm nút căn trái -->
            <div v-if="hasLeftButtons" class="base-msgbox__btn-group base-msgbox__btn-group--left">
              <BaseButton
                v-for="(btn, idx) in leftButtons"
                :key="'left-' + idx"
                :variant="btn.type || btn.variant || 'secondary'"
                size="md"
                @click="onButtonClick(btn)"
              >
                {{ btn.text || btn.label }}
              </BaseButton>
            </div>

            <!-- Nhóm nút căn giữa -->
            <div v-if="hasCenterButtons" class="base-msgbox__btn-group base-msgbox__btn-group--center">
              <BaseButton
                v-for="(btn, idx) in centerButtons"
                :key="'center-' + idx"
                :variant="btn.type || btn.variant || 'primary'"
                size="md"
                @click="onButtonClick(btn)"
              >
                {{ btn.text || btn.label }}
              </BaseButton>
            </div>

            <!-- Nhóm nút căn phải (mặc định) -->
            <div v-if="hasRightButtons" class="base-msgbox__btn-group base-msgbox__btn-group--right">
              <BaseButton
                v-for="(btn, idx) in rightButtons"
                :key="'right-' + idx"
                :variant="btn.type || btn.variant || 'primary'"
                size="md"
                @click="onButtonClick(btn)"
              >
                {{ btn.text || btn.label }}
              </BaseButton>
            </div>
          </div>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup>
import { computed } from 'vue'
import BaseButton from './BaseButton.vue'

const props = defineProps({
  // Điều khiển ẩn/hiện
  modelValue: {
    type: Boolean,
    default: false
  },
  // 1 là type (info, warning, error, success) -> để quyết định icon hiển thị
  type: {
    type: String,
    default: 'info',
    validator: (v) => ['info', 'warning', 'error', 'success'].includes(v)
  },
  // 2 là nội dung thông báo
  message: {
    type: String,
    default: ''
  },
  // Tiêu đề (nếu cần)
  title: {
    type: String,
    default: ''
  },
  // 3 là danh sách các nút (vị trí, nội dung, type)
  // Đối với info và error thì chỉ cần nút đóng là được nên mặc định sẽ có nút đóng,
  // còn nếu muốn custom lại các nút thì có thể truyền thêm danh sách các nút
  buttons: {
    type: Array,
    default: null
  },
  width: {
    type: String,
    default: '450px'
  },
  closeOnBackdrop: {
    type: Boolean,
    default: false
  },
  closeOnEsc: {
    type: Boolean,
    default: true
  }
})

const emit = defineEmits(['update:modelValue', 'close', 'confirm', 'cancel', 'button-click'])

const normalizedType = computed(() => {
  const t = (props.type || '').toLowerCase()
  if (['info', 'warning', 'error', 'success'].includes(t)) return t
  return 'info'
})

// Tính toán danh sách nút hiển thị
const computedButtons = computed(() => {
  // Nếu có truyền danh sách custom buttons, ưu tiên dùng
  if (Array.isArray(props.buttons) && props.buttons.length > 0) {
    return props.buttons
  }

  // Mặc định đối với info và error: chỉ cần 1 nút đóng (màu xanh lá như thiết kế)
  if (normalizedType.value === 'error' || normalizedType.value === 'info') {
    return [
      {
        text: 'Đóng',
        type: 'success',
        position: 'right',
        action: 'close'
      }
    ]
  }

  // Mặc định đối với warning (thường dùng xác nhận confirmation)
  if (normalizedType.value === 'warning') {
    return [
      {
        text: 'Hủy',
        type: 'secondary',
        position: 'right',
        action: 'cancel'
      },
      {
        text: 'Xác nhận',
        type: 'danger',
        position: 'right',
        action: 'confirm'
      }
    ]
  }

  // Mặc định cho success
  return [
    {
      text: 'Đóng',
      type: 'success',
      position: 'right',
      action: 'close'
    }
  ]
})

// Phân nhóm nút theo vị trí (position: left | center | right)
const leftButtons = computed(() => computedButtons.value.filter(b => b.position === 'left'))
const centerButtons = computed(() => computedButtons.value.filter(b => b.position === 'center'))
const rightButtons = computed(() => computedButtons.value.filter(b => !b.position || b.position === 'right'))

const hasLeftButtons = computed(() => leftButtons.value.length > 0)
const hasCenterButtons = computed(() => centerButtons.value.length > 0)
const hasRightButtons = computed(() => rightButtons.value.length > 0)

// Quyết định alignment của footer
const footerAlignmentClass = computed(() => {
  if (hasLeftButtons.value && (hasRightButtons.value || hasCenterButtons.value)) {
    return 'base-msgbox__footer--between'
  }
  if (hasCenterButtons.value && !hasLeftButtons.value && !hasRightButtons.value) {
    return 'base-msgbox__footer--center'
  }
  if (hasLeftButtons.value && !hasRightButtons.value && !hasCenterButtons.value) {
    return 'base-msgbox__footer--left'
  }
  return 'base-msgbox__footer--right'
})

// Xử lý khi nhấn nút
const onButtonClick = (btn) => {
  emit('button-click', btn)

  if (typeof btn.onClick === 'function') {
    btn.onClick(btn)
  }

  const action = btn.action || btn.key || ''
  if (action === 'confirm' || action === 'ok') {
    emit('confirm')
  } else if (action === 'cancel') {
    emit('cancel')
  }

  if (!btn.keepOpen) {
    emit('close', action)
    emit('update:modelValue', false)
  }
}

const handleBackdropClick = () => {
  if (props.closeOnBackdrop) {
    emit('close', 'backdrop')
    emit('update:modelValue', false)
  }
}

const handleEsc = () => {
  if (props.closeOnEsc) {
    emit('close', 'esc')
    emit('update:modelValue', false)
  }
}
</script>

<style lang="scss" scoped>
.base-msgbox__backdrop {
  position: fixed;
  inset: 0;
  z-index: 2000;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: $spacing-4;
  background-color: rgba(15, 23, 42, 0.45);
  backdrop-filter: blur(2px);
  outline: none;
}

.base-msgbox__card {
  width: 100%;
  background: $color-bg-surface;
  border-radius: $radius-lg;
  box-shadow: 0 20px 25px -5px rgba(0, 0, 0, 0.15), 0 10px 10px -5px rgba(0, 0, 0, 0.04);
  padding: 24px;
  display: flex;
  flex-direction: column;
  border: 1px solid $color-border;
  user-select: text;
}

.base-msgbox__body {
  display: flex;
  align-items: flex-start;
  gap: 16px;
}

.base-msgbox__icon {
  width: 42px;
  height: 42px;
  min-width: 42px;
  border-radius: 50%;
  display: flex;
  align-items: center;
  justify-content: center;
  color: #ffffff;
  flex-shrink: 0;
  margin-top: 1px;

  &--error {
    background-color: #f87171; // Đỏ hồng dịu dàng sắc nét chuẩn ảnh
  }

  &--warning {
    background-color: $color-warning;
  }

  &--info {
    background-color: $color-info;
  }

  &--success {
    background-color: $color-success;
  }
}

.base-msgbox__content {
  flex: 1;
  display: flex;
  flex-direction: column;
  justify-content: center;
  min-height: 42px;
}

.base-msgbox__title {
  font-size: $font-base;
  font-weight: $font-weight-semibold;
  color: $color-text-main;
  margin-bottom: 6px;
}

.base-msgbox__message {
  font-size: 14.5px;
  color: $color-text-main;
  line-height: 1.55;
  word-break: break-word;
}

.base-msgbox__footer {
  margin-top: 24px;
  display: flex;
  align-items: center;
  gap: 12px;

  &--right {
    justify-content: flex-end;
  }

  &--center {
    justify-content: center;
  }

  &--left {
    justify-content: flex-start;
  }

  &--between {
    justify-content: space-between;
  }
}

.base-msgbox__btn-group {
  display: flex;
  align-items: center;
  gap: 10px;
}

// Hiệu ứng mở mượt mà
.msgbox-fade-enter-active,
.msgbox-fade-leave-active {
  transition: opacity 0.2s ease;
  .base-msgbox__card {
    transition: transform 0.2s cubic-bezier(0.16, 1, 0.3, 1), opacity 0.2s ease;
  }
}

.msgbox-fade-enter-from,
.msgbox-fade-leave-to {
  opacity: 0;
  .base-msgbox__card {
    transform: scale(0.92) translateY(-10px);
    opacity: 0;
  }
}
</style>
