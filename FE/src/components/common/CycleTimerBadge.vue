<template>
  <div class="cycle-timer-badge">
    <div class="cycle-status">
      <span class="live-indicator"></span>
      <span class="cycle-label">Chu kỳ:</span>
      <span class="cycle-id">{{ currentCycle }}</span>
    </div>

    <div class="cycle-countdown">
      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
        <circle cx="12" cy="12" r="10"></circle>
        <polyline points="12 6 12 12 16 14"></polyline>
      </svg>
      <span>Kế tiếp: <strong>{{ formattedCountdown }}</strong></span>
    </div>

    <BaseTooltip content="Chạy đồng bộ chu kỳ mới" placement="bottom">
      <button class="cycle-refresh-btn" :disabled="refreshing" @click="handleRefresh">
        <svg :class="{ 'is-spinning': refreshing }" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <path d="M21.5 2v6h-6M21.34 15.57a10 10 0 1 1-.57-8.38l5.67-5.67"></path>
        </svg>
      </button>
    </BaseTooltip>
  </div>
</template>

<script setup>
import { ref, computed, onMounted, onUnmounted } from 'vue'
import BaseTooltip from '@/components/base/BaseTooltip.vue'

const props = defineProps({
  currentCycle: {
    type: String,
    default: '2026-11-15 09:50'
  }
})

const emit = defineEmits(['cycle-trigger'])

const remainingSeconds = ref(285) // 4 min 45 sec
const refreshing = ref(false)
let interval = null

const formattedCountdown = computed(() => {
  const m = Math.floor(remainingSeconds.value / 60)
  const s = remainingSeconds.value % 60
  return `${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}`
})

const tick = () => {
  if (remainingSeconds.value > 0) {
    remainingSeconds.value--
  } else {
    remainingSeconds.value = 300 // reset 5 minutes
    emit('cycle-trigger')
  }
}

const handleRefresh = () => {
  refreshing.value = true
  setTimeout(() => {
    remainingSeconds.value = 300
    refreshing.value = false
    emit('cycle-trigger')
  }, 800)
}

onMounted(() => {
  interval = setInterval(tick, 1000)
})

onUnmounted(() => {
  if (interval) clearInterval(interval)
})
</script>

<style lang="scss" scoped>
.cycle-timer-badge {
  display: inline-flex;
  align-items: center;
  gap: $spacing-3;
  padding: 6px 12px;
  background-color: $color-bg-surface;
  border: 1px solid $color-border;
  border-radius: $radius-full;
  font-size: $font-xs;
  box-shadow: $shadow-xs;
  white-space: nowrap;
  flex-shrink: 0;
}

.cycle-status {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  white-space: nowrap;
  flex-shrink: 0;
}

.live-indicator {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background-color: $color-success;
  box-shadow: 0 0 0 2px rgba(16, 185, 129, 0.2);
  flex-shrink: 0;
}

.cycle-label {
  color: $color-text-secondary;
  white-space: nowrap;
}

.cycle-id {
  font-weight: $font-weight-semibold;
  color: $color-text-main;
  font-family: $font-mono;
  white-space: nowrap;
}

.cycle-countdown {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  color: $color-primary;
  border-left: 1px solid $color-border;
  padding-left: $spacing-3;
  white-space: nowrap;
  flex-shrink: 0;

  strong {
    font-family: $font-mono;
    font-size: 13px;
    white-space: nowrap;
  }
}

.cycle-refresh-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 24px;
  height: 24px;
  min-width: 24px;
  min-height: 24px;
  flex-shrink: 0;
  color: $color-text-secondary;
  padding: 0;
  border: none;
  background: transparent;
  border-radius: $radius-sm;
  cursor: pointer;
  transition: all $transition-fast;

  &:hover:not(:disabled) {
    color: $color-primary;
    background-color: $color-bg-subtle;
  }

  .is-spinning {
    animation: spin 0.8s linear infinite;
  }
}

@keyframes spin {
  to { transform: rotate(360deg); }
}
</style>
