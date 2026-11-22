<template>
  <div
    :class="['base-toast', `base-toast--${normalizedType}`, { 'is-paused': isHovered }]"
    role="alert"
    aria-live="polite"
    @mouseenter="onMouseEnter"
    @mouseleave="onMouseLeave"
  >
    <!-- Icon theo type -->
    <div :class="['base-toast__icon-badge', `base-toast__icon-badge--${normalizedType}`]">
      <!-- Success: Icon tích xanh -->
      <svg v-if="normalizedType === 'success'" width="18" height="18" viewBox="0 0 24 24" fill="none">
        <path d="M5 13L9.5 17.5L19 7" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round" />
      </svg>

      <!-- Error: Icon chấm than đỏ -->
      <svg v-else-if="normalizedType === 'error'" width="18" height="18" viewBox="0 0 24 24" fill="none">
        <path d="M12 7V13" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" />
        <circle cx="12" cy="17" r="1.3" fill="currentColor" />
      </svg>

      <!-- Warning: Icon chấm than cam -->
      <svg v-else-if="normalizedType === 'warning'" width="18" height="18" viewBox="0 0 24 24" fill="none">
        <path d="M12 7V13" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" />
        <circle cx="12" cy="17" r="1.3" fill="currentColor" />
      </svg>

      <!-- Info: Icon chữ i xanh dương -->
      <svg v-else width="18" height="18" viewBox="0 0 24 24" fill="none">
        <circle cx="12" cy="7.5" r="1.3" fill="currentColor" />
        <path d="M12 11V16.5" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" />
      </svg>
    </div>

    <!-- Nội dung thông báo -->
    <div class="base-toast__content">
      <slot>{{ message }}</slot>
    </div>

    <!-- Nút đóng (x) ở góc phải -->
    <button
      v-if="closable"
      type="button"
      class="base-toast__close"
      aria-label="Đóng thông báo"
      @click="close"
    >
      <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round">
        <line x1="18" y1="6" x2="6" y2="18"></line>
        <line x1="6" y1="6" x2="18" y2="18"></line>
      </svg>
    </button>

    <!-- Thanh thời gian tự đóng (Progress Bar) -->
    <div v-if="duration > 0" class="base-toast__progress">
      <div
        :class="['base-toast__progress-bar', `base-toast__progress-bar--${normalizedType}`]"
        :style="{ animationDuration: `${duration}ms` }"
      ></div>
    </div>
  </div>
</template>

<script setup>
import { ref, computed, onMounted, onBeforeUnmount } from 'vue'

const props = defineProps({
  // 1. Type: success, error, warning, info
  type: {
    type: String,
    default: 'success',
    validator: (v) => ['success', 'error', 'warning', 'info'].includes(v)
  },
  // 2. Nội dung thông báo
  message: {
    type: String,
    default: ''
  },
  // 3. Thời gian hiển thị (ms), nếu <= 0 thì không tự đóng
  duration: {
    type: Number,
    default: 3000
  },
  // 4. Có nút đóng (x) ở góc phải
  closable: {
    type: Boolean,
    default: true
  }
})

const emit = defineEmits(['close'])

const normalizedType = computed(() => {
  const t = (props.type || '').toLowerCase()
  if (['success', 'error', 'warning', 'info'].includes(t)) return t
  return 'success'
})

const isHovered = ref(false)
let timer = null
let startTime = 0
let remaining = props.duration

const startTimer = (ms) => {
  clearTimer()
  if (ms > 0) {
    startTime = Date.now()
    timer = setTimeout(() => {
      close()
    }, ms)
  }
}

const clearTimer = () => {
  if (timer) {
    clearTimeout(timer)
    timer = null
  }
}

const onMouseEnter = () => {
  isHovered.value = true
  if (props.duration > 0 && timer) {
    const elapsed = Date.now() - startTime
    remaining = Math.max(0, remaining - elapsed)
    clearTimer()
  }
}

const onMouseLeave = () => {
  isHovered.value = false
  if (props.duration > 0 && remaining > 0) {
    startTimer(remaining)
  }
}

const close = () => {
  clearTimer()
  emit('close')
}

onMounted(() => {
  startTimer(props.duration)
})

onBeforeUnmount(() => {
  clearTimer()
})
</script>

<style lang="scss" scoped>
.base-toast {
  position: relative;
  display: flex;
  align-items: center;
  gap: 14px;
  background-color: #ffffff;
  padding: 14px 18px;
  border-radius: 12px;
  // Đổ bóng đa tầng sâu và sắc nét để nổi khối hoàn toàn khỏi nền trắng của trang
  box-shadow: 
    0 20px 25px -5px rgba(15, 23, 42, 0.18),
    0 10px 10px -5px rgba(15, 23, 42, 0.08),
    0 0 0 1px rgba(15, 23, 42, 0.08);
  min-width: 380px;
  max-width: 600px;
  pointer-events: auto;
  user-select: none;
  overflow: hidden;

  // Viền trái dày nổi bật theo từng type
  &--success {
    border-left: 5px solid $color-success;
  }

  &--error {
    border-left: 5px solid $color-danger;
  }

  &--warning {
    border-left: 5px solid $color-warning;
  }

  &--info {
    border-left: 5px solid $color-info;
  }

  &.is-paused {
    .base-toast__progress-bar {
      animation-play-state: paused;
    }
  }
}

// Icon Badge tròn nổi bật
.base-toast__icon-badge {
  width: 34px;
  height: 34px;
  min-width: 34px;
  border-radius: 50%;
  display: flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;

  &--success {
    background-color: #ecfdf5;
    color: #059669;
    border: 1px solid #a7f3d0;
  }

  &--error {
    background-color: #fef2f2;
    color: #dc2626;
    border: 1px solid #fecaca;
  }

  &--warning {
    background-color: #fffbeb;
    color: #d97706;
    border: 1px solid #fde68a;
  }

  &--info {
    background-color: #f0f9ff;
    color: #0284c7;
    border: 1px solid #bae6fd;
  }
}

// Nội dung văn bản với độ tương phản cao
.base-toast__content {
  flex: 1;
  font-size: 14.5px;
  font-weight: 500;
  color: #0f172a;
  line-height: 1.5;
  word-break: break-word;
}

// Nút đóng (x) tinh tế
.base-toast__close {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 26px;
  height: 26px;
  padding: 0;
  border: none;
  background: rgba(15, 23, 42, 0.04);
  color: #64748b;
  border-radius: 6px;
  cursor: pointer;
  transition: all $transition-fast;
  flex-shrink: 0;

  &:hover {
    color: #0f172a;
    background-color: rgba(15, 23, 42, 0.1);
  }
}

// Thanh tiến trình đếm ngược thời gian
.base-toast__progress {
  position: absolute;
  bottom: 0;
  left: 0;
  right: 0;
  height: 3px;
  background-color: rgba(15, 23, 42, 0.04);
}

.base-toast__progress-bar {
  height: 100%;
  width: 100%;
  animation: toastProgress linear forwards;

  &--success {
    background-color: $color-success;
  }

  &--error {
    background-color: $color-danger;
  }

  &--warning {
    background-color: $color-warning;
  }

  &--info {
    background-color: $color-info;
  }
}

@keyframes toastProgress {
  from {
    width: 100%;
  }
  to {
    width: 0%;
  }
}
</style>
