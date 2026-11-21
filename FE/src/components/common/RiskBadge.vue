<template>
  <div :class="['risk-badge', `risk-${level}`]">
    <span class="risk-dot" :class="{ 'pulse': level === 'danger' }"></span>
    <span class="risk-prob">{{ (probability * 100).toFixed(1) }}%</span>
    <span v-if="showLabel" class="risk-text">({{ label }})</span>
  </div>
</template>

<script setup>
import { computed } from 'vue'

const props = defineProps({
  probability: {
    type: Number,
    required: true
  },
  threshold: {
    type: Number,
    default: 0.65
  },
  showLabel: {
    type: Boolean,
    default: false
  }
})

const level = computed(() => {
  if (props.probability >= props.threshold) return 'danger'
  if (props.probability >= props.threshold * 0.7) return 'warning'
  return 'normal'
})

const label = computed(() => {
  if (level.value === 'danger') return 'Nguy cơ cao'
  if (level.value === 'warning') return 'Cảnh giác'
  return 'Bình thường'
})
</script>

<style lang="scss" scoped>
.risk-badge {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  padding: 4px 10px;
  border-radius: $radius-full;
  font-size: $font-xs;
  font-weight: $font-weight-semibold;
  font-family: $font-mono;
  border: 1px solid transparent;

  &.risk-danger {
    background-color: $color-danger-bg;
    color: $color-danger;
    border-color: $color-danger-border;
    .risk-dot { background-color: $color-danger; }
  }

  &.risk-warning {
    background-color: $color-warning-bg;
    color: #b45309;
    border-color: $color-warning-border;
    .risk-dot { background-color: $color-warning; }
  }

  &.risk-normal {
    background-color: $color-success-bg;
    color: #047857;
    border-color: $color-success-border;
    .risk-dot { background-color: $color-success; }
  }
}

.risk-dot {
  width: 6px;
  height: 6px;
  border-radius: 50%;

  &.pulse {
    animation: pulse-ring 1.5s infinite;
  }
}
</style>
