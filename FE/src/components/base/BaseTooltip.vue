<template>
  <div
    ref="triggerRef"
    :class="['base-tooltip-trigger', { 'base-tooltip-trigger--block': block }]"
    @mouseenter="onMouseEnter"
    @mouseleave="onMouseLeave"
    @focusin="onMouseEnter"
    @focusout="onMouseLeave"
  >
    <slot></slot>

    <!-- Teleport tooltip to body để không bị overflow clipping -->
    <Teleport to="body">
      <Transition name="tooltip-fade">
        <div
          v-if="isVisible && content && !disabled"
          ref="tooltipRef"
          :class="['base-tooltip', `base-tooltip--${variant}`, `base-tooltip--${actualPlacement}`]"
          :style="tooltipStyle"
          role="tooltip"
        >
          <!-- Khi hiển thị ở dưới: Tam giác ở trên trỏ lên -->
          <div
            v-if="actualPlacement === 'bottom'"
            class="base-tooltip__arrow base-tooltip__arrow--top"
            :style="arrowStyle"
          >
            <svg width="12" height="6" viewBox="0 0 12 6" fill="currentColor">
              <polygon points="6,0 12,6 0,6" />
            </svg>
          </div>

          <!-- Khối chứa nội dung message -->
          <div class="base-tooltip__content">
            {{ content }}
          </div>

          <!-- Khi hiển thị ở trên (do sát bottom): Tam giác ở dưới trỏ xuống -->
          <div
            v-if="actualPlacement === 'top'"
            class="base-tooltip__arrow base-tooltip__arrow--bottom"
            :style="arrowStyle"
          >
            <svg width="12" height="6" viewBox="0 0 12 6" fill="currentColor">
              <polygon points="0,0 12,0 6,6" />
            </svg>
          </div>
        </div>
      </Transition>
    </Teleport>
  </div>
</template>

<script setup>
import { ref, computed, nextTick, onBeforeUnmount } from 'vue'

const props = defineProps({
  content: {
    type: String,
    default: ''
  },
  variant: {
    type: String,
    default: 'default', // 'default' (đen) hoặc 'error' (đỏ)
    validator: (val) => ['default', 'error'].includes(val)
  },
  placement: {
    type: String,
    default: 'auto', // 'bottom', 'top', 'auto' (mặc định bottom, sát bottom thì lên top)
    validator: (val) => ['auto', 'bottom', 'top'].includes(val)
  },
  disabled: {
    type: Boolean,
    default: false
  },
  block: {
    type: Boolean,
    default: false
  },
  offset: {
    type: Number,
    default: 6
  }
})

const isVisible = ref(false)
const triggerRef = ref(null)
const tooltipRef = ref(null)

const actualPlacement = ref('bottom')
const coords = ref({ top: 0, left: 0 })
const arrowLeft = ref(0)

const updatePosition = () => {
  if (!triggerRef.value) return

  const triggerRect = triggerRef.value.getBoundingClientRect()
  const viewportWidth = window.innerWidth
  const viewportHeight = window.innerHeight

  // Lấy hoặc ước lượng kích thước tooltip
  let tooltipWidth = 160
  let tooltipHeight = 36
  if (tooltipRef.value) {
    const rect = tooltipRef.value.getBoundingClientRect()
    tooltipWidth = rect.width
    tooltipHeight = rect.height
  }

  // 1. Tính toán chiều dọc (Vertical Placement)
  // Mặc định là bottom. Nếu item quá sát bottom của viewport thì đảo lên top
  const spaceBelow = viewportHeight - triggerRect.bottom
  const spaceAbove = triggerRect.top
  const neededHeight = tooltipHeight + props.offset + 12

  if (props.placement === 'top') {
    actualPlacement.value = 'top'
  } else if (props.placement === 'bottom') {
    actualPlacement.value = 'bottom'
  } else {
    // auto: ưu tiên bottom, nếu thiếu chỗ dưới và trên đủ chỗ thì lên top
    if (spaceBelow < neededHeight && spaceAbove >= neededHeight) {
      actualPlacement.value = 'top'
    } else {
      actualPlacement.value = 'bottom'
    }
  }

  // Tọa độ Y
  let targetTop = 0
  if (actualPlacement.value === 'bottom') {
    targetTop = triggerRect.bottom + props.offset
  } else {
    targetTop = triggerRect.top - tooltipHeight - props.offset
  }

  // 2. Tính toán chiều ngang (Horizontal Placement) & vị trí tam giác
  // Tam giác luôn trỏ vào tâm ngang của item
  const itemCenterX = triggerRect.left + triggerRect.width / 2

  // Mặc định căn giữa khối tooltip so với item
  let targetLeft = itemCenterX - tooltipWidth / 2

  // Chống tràn màn hình bên trái và bên phải (margin 10px từ viền viewport)
  const margin = 10
  if (targetLeft < margin) {
    targetLeft = margin
  } else if (targetLeft + tooltipWidth > viewportWidth - margin) {
    targetLeft = viewportWidth - tooltipWidth - margin
  }

  // Vị trí của tam giác tương đối so với khối tooltip
  // Tâm tam giác rộng 12px nên trừ 6px để đỉnh nhọn trỏ đúng itemCenterX
  let arrowX = itemCenterX - targetLeft - 6

  // Giới hạn tam giác không bị lệch khỏi bo góc của tooltip (tối thiểu 8px, tối đa width - 20px)
  arrowX = Math.max(8, Math.min(arrowX, tooltipWidth - 20))

  coords.value = {
    top: targetTop,
    left: targetLeft
  }
  arrowLeft.value = arrowX
}

const onMouseEnter = () => {
  if (props.disabled || !props.content) return
  isVisible.value = true
  nextTick(() => {
    updatePosition()
    // Gọi thêm 1 lần sau khi DOM render đầy đủ để đo đạc chính xác
    requestAnimationFrame(updatePosition)
  })
}

const onMouseLeave = () => {
  isVisible.value = false
}

const tooltipStyle = computed(() => ({
  top: `${coords.value.top}px`,
  left: `${coords.value.left}px`
}))

const arrowStyle = computed(() => ({
  left: `${arrowLeft.value}px`
}))

// Đóng tooltip khi cuộn hoặc resize để tránh lệch tọa độ
const onScrollOrResize = () => {
  if (isVisible.value) {
    updatePosition()
  }
}

if (typeof window !== 'undefined') {
  window.addEventListener('scroll', onScrollOrResize, true)
  window.addEventListener('resize', onScrollOrResize)
}

onBeforeUnmount(() => {
  if (typeof window !== 'undefined') {
    window.removeEventListener('scroll', onScrollOrResize, true)
    window.removeEventListener('resize', onScrollOrResize)
  }
})
</script>

<style lang="scss" scoped>
.base-tooltip-trigger {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  vertical-align: middle;
  width: max-content;
  max-width: 100%;
  flex-shrink: 0;

  &--block {
    display: block;
    width: 100%;
  }
}

.base-tooltip {
  position: fixed;
  z-index: 99999;
  pointer-events: none;
  display: flex;
  flex-direction: column;
  filter: drop-shadow(0 4px 6px rgba(0, 0, 0, 0.15));

  // Biến thể Message bình thường: Background đen, chữ trắng
  &--default {
    color: #ffffff;

    .base-tooltip__arrow {
      color: #0f172a;
    }

    .base-tooltip__content {
      background-color: #0f172a;
      color: #ffffff;
    }
  }

  // Biến thể Message lỗi: Background đỏ, chữ trắng
  &--error {
    color: #ffffff;

    .base-tooltip__arrow {
      color: #ef4444;
    }

    .base-tooltip__content {
      background-color: #ef4444;
      color: #ffffff;
    }
  }

  // Khối chứa tam giác
  &__arrow {
    position: relative;
    width: 12px;
    height: 6px;
    line-height: 0;

    svg {
      display: block;
    }

    &--top {
      margin-bottom: -1px; // Khít vào content box
    }

    &--bottom {
      margin-top: -1px; // Khít vào content box
    }
  }

  // Khối nội dung message
  &__content {
    padding: 6px 12px;
    border-radius: 6px;
    font-size: 12px;
    font-weight: 500;
    line-height: 1.4;
    white-space: nowrap;
    max-width: 320px;
    word-break: break-word;
    white-space: normal;
    text-align: left;
  }
}

// Hiệu ứng Fade mượt mà
.tooltip-fade-enter-active,
.tooltip-fade-leave-active {
  transition: opacity 0.15s ease, transform 0.15s ease;
}

.tooltip-fade-enter-from,
.tooltip-fade-leave-to {
  opacity: 0;
  transform: scale(0.96);
}
</style>
