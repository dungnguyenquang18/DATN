<template>
  <div class="simple-chart" ref="chartRef">
    <div v-if="series && series.length > 0" class="chart-legend">
      <div
        v-for="s in series"
        :key="s.name"
        class="legend-item"
      >
        <span class="legend-color" :style="{ backgroundColor: s.color }"></span>
        <span class="legend-label">{{ s.name }}</span>
      </div>
      <div v-if="threshold !== null" class="legend-item">
        <span class="legend-color dashed" style="background-color: #ef4444"></span>
        <span class="legend-label">Ngưỡng cảnh báo ({{ formatThresholdLabel }})</span>
      </div>
    </div>

    <div class="svg-container">
      <svg :viewBox="`0 0 ${width} ${height}`" class="chart-svg" preserveAspectRatio="none">
        <!-- Grid lines -->
        <g class="grid-lines">
          <line
            v-for="(tick, i) in yTicks"
            :key="i"
            :x1="padding.left"
            :y1="getY(tick)"
            :x2="width - padding.right"
            :y2="getY(tick)"
            stroke="#f1f5f9"
            stroke-width="1"
          />
        </g>

        <!-- Threshold line -->
        <line
          v-if="threshold !== null && threshold !== undefined"
          :x1="padding.left"
          :y1="getY(threshold)"
          :x2="width - padding.right"
          :y2="getY(threshold)"
          stroke="#ef4444"
          stroke-width="1.5"
          stroke-dasharray="4 4"
        />

        <!-- Series Lines & Points -->
        <g v-for="s in series" :key="s.name">
          <path
            :d="getLinePath(s.data)"
            fill="none"
            :stroke="s.color"
            :stroke-width="s.strokeWidth || 2.5"
            stroke-linecap="round"
            stroke-linejoin="round"
          />
          <!-- Points -->
          <template v-for="(val, idx) in s.data" :key="idx">
            <circle
              v-if="val !== null && val !== undefined && !isNaN(val)"
              :cx="getX(idx)"
              :cy="getY(val)"
              :r="isAlertPoint(s, idx, val) ? 5.5 : 4"
              :fill="isAlertPoint(s, idx, val) ? '#ef4444' : s.color"
              stroke="#ffffff"
              stroke-width="2"
              class="chart-point"
              @mouseenter="showPointTooltip($event, idx, s.name, val, s.color)"
              @mouseleave="hidePointTooltip"
              @click="$emit('point-click', { index: idx, label: labels[idx], series: s.name, value: val })"
            />
          </template>
        </g>

        <!-- X Axis Labels -->
        <g class="x-labels">
          <text
            v-for="(label, idx) in visibleLabels"
            :key="idx"
            :x="getX(label.idx)"
            :y="height - 8"
            text-anchor="middle"
            fill="#94a3b8"
            font-size="11"
            font-family="Inter, sans-serif"
          >
            {{ label.text }}
          </text>
        </g>

        <!-- Y Axis Labels -->
        <g class="y-labels">
          <text
            v-for="(tick, i) in yTicks"
            :key="i"
            :x="padding.left - 8"
            :y="getY(tick) + 4"
            text-anchor="end"
            fill="#94a3b8"
            font-size="10"
            font-family="Inter, sans-serif"
          >
            {{ formatY ? formatY(tick) : `${Math.round(tick * 100)}%` }}
          </text>
        </g>
      </svg>
    </div>

    <!-- Tooltip chuẩn đồng bộ với BaseTooltip, Teleport ra body chống bị che mép -->
    <Teleport to="body">
      <Transition name="tooltip-fade">
        <div
          v-if="tooltip.visible"
          ref="tooltipRef"
          :class="['chart-point-tooltip', `chart-point-tooltip--${tooltipPlacement}`]"
          :style="tooltipStyle"
          role="tooltip"
        >
          <!-- Khi hiển thị dưới node: tam giác trỏ lên -->
          <div
            v-if="tooltipPlacement === 'bottom'"
            class="chart-point-tooltip__arrow chart-point-tooltip__arrow--top"
            :style="arrowStyle"
          >
            <svg width="12" height="6" viewBox="0 0 12 6" fill="currentColor">
              <polygon points="6,0 12,6 0,6" />
            </svg>
          </div>

          <!-- Nội dung Tooltip -->
          <div class="chart-point-tooltip__content">
            <div class="chart-tooltip-time">{{ labels[tooltip.idx] }}</div>
            <div class="chart-tooltip-row">
              <span class="chart-tooltip-badge" :style="{ backgroundColor: tooltip.color }"></span>
              <span class="chart-tooltip-name">{{ tooltip.series }}:</span>
              <strong class="chart-tooltip-val">{{ formatValue(tooltip.series, tooltip.value) }}</strong>
            </div>
          </div>

          <!-- Khi hiển thị trên node: tam giác trỏ xuống -->
          <div
            v-if="tooltipPlacement === 'top'"
            class="chart-point-tooltip__arrow chart-point-tooltip__arrow--bottom"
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
  labels: {
    type: Array,
    required: true
  },
  series: {
    type: Array,
    required: true
    // Structure: [{ name: 'P_combined', color: '#2563eb', data: [0.2, 0.4, ...], highlightThreshold: true }]
  },
  threshold: {
    type: Number,
    default: null
  },
  formatY: {
    type: Function,
    default: null
  },
  height: {
    type: Number,
    default: 260
  },
  width: {
    type: Number,
    default: 700
  }
})

defineEmits(['point-click'])

const chartRef = ref(null)
const tooltipRef = ref(null)
const padding = { top: 20, right: 20, bottom: 35, left: 45 }

const tooltipPlacement = ref('top')
const tooltipCoords = ref({ top: 0, left: 0 })
const tooltipArrowLeft = ref(0)

const tooltip = ref({
  visible: false,
  idx: 0,
  series: '',
  value: 0,
  color: '#2563eb',
  itemCenterX: 0,
  rect: null
})

const formatThresholdLabel = computed(() => {
  if (props.threshold === null) return ''
  if (props.formatY) {
    return props.formatY(props.threshold)
  }
  return `${(props.threshold * 100).toFixed(0)}%`
})

// Format giá trị hiển thị trên tooltip theo từng loại chỉ số
const formatValue = (seriesName, val) => {
  if (val === null || val === undefined) return '-'
  if (props.formatY && seriesName.toLowerCase().includes('psi')) {
    return props.formatY(val)
  }
  if (seriesName.toLowerCase().includes('psi')) {
    return val.toFixed(3)
  }
  if (seriesName.toLowerCase().includes('unk')) {
    return `${(val * 100).toFixed(2)}%`
  }
  // Mặc định cho xác suất dự báo
  return `${(val * 100).toFixed(1)}%`
}

const yMax = computed(() => {
  let max = 1.0
  if (props.threshold !== null && props.threshold !== undefined && !isNaN(props.threshold)) {
    max = Math.max(max, props.threshold)
  }
  if (props.series && props.series.length > 0) {
    for (const s of props.series) {
      if (Array.isArray(s.data)) {
        for (const v of s.data) {
          if (typeof v === 'number' && !isNaN(v)) {
            max = Math.max(max, v)
          }
        }
      }
    }
  }
  if (max <= 1.0) return 1.0
  // Nếu max > 1, làm tròn lên nấc đẹp (ví dụ bước 0.25 hoặc 0.5)
  const step = max > 2 ? 0.5 : 0.25
  return Math.ceil(max / step) * step
})

const yTicks = computed(() => {
  const max = yMax.value
  return [0, max * 0.25, max * 0.5, max * 0.75, max]
})

const isAlertPoint = (s, idx, val) => {
  if (val === null || val === undefined || isNaN(val)) return false
  if (s.alerts && s.alerts[idx] !== undefined) {
    return Boolean(s.alerts[idx])
  }
  return Boolean(s.highlightThreshold && props.threshold !== null && props.threshold !== undefined && val >= props.threshold)
}

const getX = (index) => {
  const count = props.labels.length
  if (count <= 1) return padding.left
  const chartWidth = props.width - padding.left - padding.right
  return padding.left + (index / (count - 1)) * chartWidth
}

const getY = (value) => {
  if (value === null || value === undefined || isNaN(value)) return null
  const chartHeight = props.height - padding.top - padding.bottom
  const ratio = Math.max(0, value) / (yMax.value || 1.0)
  return props.height - padding.bottom - ratio * chartHeight
}

const getLinePath = (data) => {
  if (!data || data.length === 0) return ''
  let path = ''
  let isDrawing = false
  data.forEach((val, idx) => {
    if (val === null || val === undefined || isNaN(val)) {
      isDrawing = false
      return
    }
    const y = getY(val)
    const x = getX(idx)
    if (!isDrawing) {
      path += `M ${x} ${y} `
      isDrawing = true
    } else {
      path += `L ${x} ${y} `
    }
  })
  return path.trim()
}

const visibleLabels = computed(() => {
  const step = Math.ceil(props.labels.length / 7) || 1
  const candidates = props.labels
    .map((text, idx) => ({ text, idx }))
    .filter((_, idx) => idx % step === 0 || idx === props.labels.length - 1)

  const selected = []
  for (const candidate of candidates) {
    if (selected.length === 0) {
      selected.push(candidate)
      continue
    }

    const previous = selected[selected.length - 1]
    const candidateX = getX(candidate.idx)
    const previousX = getX(previous.idx)

    // Ước lượng chiều rộng nhãn trong viewBox để giữ khoảng cách tối thiểu.
    const candidateWidth = candidate.text.length * 6.5
    const previousWidth = previous.text.length * 6.5
    const minimumGap = previousWidth / 2 + candidateWidth / 2 + 10

    if (Math.abs(candidateX - previousX) >= minimumGap) {
      selected.push(candidate)
    } else if (candidate.idx === props.labels.length - 1) {
      // Ưu tiên nhãn cuối trục X; thay nhãn kế cận nếu hai nhãn bị đè.
      selected[selected.length - 1] = candidate
    }
  }

  return selected
})

const updateTooltipPosition = () => {
  if (!tooltipRef.value || !tooltip.value.visible) return

  const tooltipRect = tooltipRef.value.getBoundingClientRect()
  const tooltipWidth = tooltipRect.width || 150
  const tooltipHeight = tooltipRect.height || 54
  const viewportWidth = window.innerWidth

  const { itemCenterX, rect } = tooltip.value
  const offset = 8

  // 1. Vertical placement:
  // Mặc định hiển thị ở trên (top). Nếu sát mép trên viewport (< 65px) thì đảo xuống dưới (bottom)
  let placement = 'top'
  let targetTop = 0
  if (rect.top - tooltipHeight - offset < 10) {
    placement = 'bottom'
    targetTop = rect.bottom + offset
  } else {
    placement = 'top'
    targetTop = rect.top - tooltipHeight - offset
  }

  // 2. Horizontal placement (CHỐNG BỊ CHE MÉP TRÁI VÀ MÉP PHẢI):
  // Căn giữa tooltip so với tâm điểm node
  let targetLeft = itemCenterX - tooltipWidth / 2

  // Bảo vệ mép viewport: margin 12px
  const margin = 12
  if (targetLeft < margin) {
    targetLeft = margin
  } else if (targetLeft + tooltipWidth > viewportWidth - margin) {
    targetLeft = viewportWidth - tooltipWidth - margin
  }

  // 3. Arrow position relative to tooltip pill:
  // Đỉnh nhọn tam giác (rộng 12px) trỏ đúng itemCenterX của node
  let arrowX = itemCenterX - targetLeft - 6
  // Giới hạn trong bo góc (tối thiểu 8px, tối đa width - 20px)
  arrowX = Math.max(8, Math.min(arrowX, tooltipWidth - 20))

  tooltipCoords.value = { top: targetTop, left: targetLeft }
  tooltipArrowLeft.value = arrowX
  tooltipPlacement.value = placement
}

const showPointTooltip = (event, idx, seriesName, val, color) => {
  const target = event.target
  const rect = target.getBoundingClientRect()
  const itemCenterX = rect.left + rect.width / 2

  tooltip.value = {
    visible: true,
    idx,
    series: seriesName,
    value: val,
    color: color || '#2563eb',
    itemCenterX,
    rect
  }

  nextTick(() => {
    updateTooltipPosition()
    requestAnimationFrame(updateTooltipPosition)
  })
}

const hidePointTooltip = () => {
  tooltip.value.visible = false
}

const tooltipStyle = computed(() => ({
  top: `${tooltipCoords.value.top}px`,
  left: `${tooltipCoords.value.left}px`
}))

const arrowStyle = computed(() => ({
  left: `${tooltipArrowLeft.value}px`
}))

const onScrollOrResize = () => {
  if (tooltip.value.visible) {
    hidePointTooltip()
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
.simple-chart {
  position: relative;
  width: 100%;
}

.chart-legend {
  display: flex;
  align-items: center;
  gap: $spacing-4;
  margin-bottom: $spacing-3;
  flex-wrap: wrap;
}

.legend-item {
  display: flex;
  align-items: center;
  gap: 6px;
  font-size: $font-xs;
  color: $color-text-secondary;
}

.legend-color {
  width: 12px;
  height: 4px;
  border-radius: 2px;

  &.dashed {
    background: repeating-linear-gradient(90deg, #ef4444, #ef4444 3px, transparent 3px, transparent 6px);
  }
}

.svg-container {
  position: relative;
  width: 100%;
}

.chart-svg {
  width: 100%;
  height: auto;
  overflow: visible;
}

.chart-point {
  cursor: pointer;
  transition: r 0.15s ease, stroke-width 0.15s ease;
  &:hover {
    r: 7 !important;
    stroke-width: 2.5;
  }
}
</style>

<style lang="scss">
// Tooltip định dạng chuẩn giống BaseTooltip, teleport ra body
.chart-point-tooltip {
  position: fixed;
  z-index: 99999;
  pointer-events: none;
  display: flex;
  flex-direction: column;
  filter: drop-shadow(0 4px 6px rgba(0, 0, 0, 0.2));
  color: #ffffff;

  &__arrow {
    position: relative;
    width: 12px;
    height: 6px;
    line-height: 0;
    color: #0f172a;

    svg {
      display: block;
    }

    &--top {
      margin-bottom: -1px;
    }

    &--bottom {
      margin-top: -1px;
    }
  }

  &__content {
    background-color: #0f172a;
    color: #ffffff;
    padding: 8px 12px;
    border-radius: 6px;
    font-size: 12px;
    font-weight: 500;
    line-height: 1.4;
    white-space: nowrap;
    box-shadow: 0 4px 6px -1px rgba(0, 0, 0, 0.1);
  }
}

.chart-tooltip-content {
  display: flex;
  flex-direction: column;
  gap: 3px;
}

.chart-tooltip-time {
  font-size: 11px;
  color: #94a3b8;
  font-weight: normal;
}

.chart-tooltip-row {
  display: flex;
  align-items: center;
  gap: 6px;
}

.chart-tooltip-badge {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  display: inline-block;
}

.chart-tooltip-name {
  color: #e2e8f0;
}

.chart-tooltip-val {
  color: #ffffff;
  font-family: monospace;
}

// Hiệu ứng Fade mượt mà đồng bộ BaseTooltip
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
