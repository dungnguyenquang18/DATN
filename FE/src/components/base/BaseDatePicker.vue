<template>
  <div
    ref="pickerRef"
    :class="[
      'base-datepicker-group',
      {
        'has-error': !!error,
        'is-disabled': disabled,
        'is-open': isOpen
      }
    ]"
  >
    <label v-if="label" class="base-datepicker__label" @click="toggleDropdown">
      {{ label }}
      <span v-if="required" class="required-star">*</span>
    </label>

    <div class="base-datepicker__wrapper">
      <!-- Tooltip tích hợp: Khi có error hiển thị tooltip đỏ, bình thường hiển thị tooltip đen nếu có -->
      <BaseTooltip
        block
        :content="activeTooltipContent"
        :variant="activeTooltipVariant"
        :disabled="!activeTooltipContent"
        placement="auto"
      >
        <!-- Input Trigger -->
        <div
          tabindex="0"
          role="button"
          :aria-expanded="isOpen"
          class="base-datepicker__trigger"
          @click="toggleDropdown"
        >
        <div class="trigger-content">
          <span class="calendar-icon">
            <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <rect width="18" height="18" x="3" y="4" rx="2" ry="2"></rect>
              <line x1="16" x2="16" y1="2" y2="6"></line>
              <line x1="8" x2="8" y1="2" y2="6"></line>
              <line x1="3" x2="21" y1="10" y2="10"></line>
            </svg>
          </span>

          <span v-if="formattedDisplay" class="selected-val font-mono">
            {{ formattedDisplay }}
          </span>
          <span v-else class="placeholder-val">
            {{ placeholder || (enableTime ? 'Chọn ngày & giờ...' : 'Chọn ngày...') }}
          </span>
        </div>

        <div class="trigger-actions">
          <BaseTooltip v-if="clearable && modelValue" content="Xóa lựa chọn" placement="top">
            <button
              type="button"
              class="clear-btn"
              @click.stop="clearDate"
            >
              <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <line x1="18" y1="6" x2="6" y2="18"></line>
                <line x1="6" y1="6" x2="18" y2="18"></line>
              </svg>
            </button>
          </BaseTooltip>

          <span class="arrow-icon" :class="{ 'is-rotated': isOpen }">
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <polyline points="6 9 12 15 18 9"></polyline>
            </svg>
          </span>
        </div>
      </div>
      </BaseTooltip>

      <!-- Custom Datepicker Popup Menu -->
      <Transition name="picker-fade">
        <div v-if="isOpen" class="base-datepicker__popup">
          <div class="popup-layout">
            <!-- Calendar Grid Section -->
            <div class="calendar-section">
              <!-- Calendar Navigation Header -->
              <div class="calendar-header">
                <div class="nav-group">
                  <BaseTooltip content="Năm trước" placement="top">
                    <button type="button" class="nav-btn" @click="prevYear">
                      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                        <polyline points="11 17 6 12 11 7"></polyline>
                        <polyline points="18 17 13 12 18 7"></polyline>
                      </svg>
                    </button>
                  </BaseTooltip>
                  <BaseTooltip content="Tháng trước" placement="top">
                    <button type="button" class="nav-btn" @click="prevMonth">
                      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                        <polyline points="15 18 9 12 15 6"></polyline>
                      </svg>
                    </button>
                  </BaseTooltip>
                </div>

                <div class="current-month-year">
                  <span class="month-title">Tháng {{ viewMonth + 1 }}, {{ viewYear }}</span>
                </div>

                <div class="nav-group">
                  <BaseTooltip content="Tháng sau" placement="top">
                    <button type="button" class="nav-btn" @click="nextMonth">
                      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                        <polyline points="9 18 15 12 9 6"></polyline>
                      </svg>
                    </button>
                  </BaseTooltip>
                  <BaseTooltip content="Năm sau" placement="top">
                    <button type="button" class="nav-btn" @click="nextYear">
                      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                        <polyline points="13 17 18 12 13 7"></polyline>
                        <polyline points="6 17 11 12 6 7"></polyline>
                      </svg>
                    </button>
                  </BaseTooltip>
                </div>
              </div>

              <!-- Weekdays -->
              <div class="weekdays-grid">
                <span v-for="w in weekDays" :key="w" class="weekday-cell">{{ w }}</span>
              </div>

              <!-- Days Grid -->
              <div class="days-grid">
                <button
                  v-for="(cell, idx) in calendarDays"
                  :key="idx"
                  type="button"
                  :disabled="cell.disabled"
                  :class="[
                    'day-cell',
                    {
                      'is-other-month': cell.isOtherMonth,
                      'is-selected': isSelectedDay(cell.date),
                      'is-today': isToday(cell.date)
                    }
                  ]"
                  @click="selectDay(cell.date)"
                >
                  {{ cell.day }}
                </button>
              </div>
            </div>

            <!-- Time Picker Section (Nếu enableTime = true) -->
            <div v-if="enableTime" class="time-section">
              <div class="time-header">Thời gian (Giờ : Phút)</div>
              
              <div class="time-controls">
                <div class="time-spinner">
                  <button type="button" class="spinner-arrow" @click="adjustHour(1)">▲</button>
                  <input
                    type="number"
                    min="0"
                    max="23"
                    class="time-num font-mono"
                    :value="String(selectedHour).padStart(2, '0')"
                    @change="onHourInput"
                  />
                  <button type="button" class="spinner-arrow" @click="adjustHour(-1)">▼</button>
                </div>

                <span class="time-colon">:</span>

                <div class="time-spinner">
                  <button type="button" class="spinner-arrow" @click="adjustMinute(5)">▲</button>
                  <input
                    type="number"
                    min="0"
                    max="59"
                    step="5"
                    class="time-num font-mono"
                    :value="String(selectedMinute).padStart(2, '0')"
                    @change="onMinuteInput"
                  />
                  <button type="button" class="spinner-arrow" @click="adjustMinute(-5)">▼</button>
                </div>
              </div>

              <!-- Quick NOC Cycle Steps (5 min intervals) -->
              <div class="time-quick-presets">
                <span class="quick-label">Bước 5p:</span>
                <div class="quick-chips">
                  <button type="button" class="chip" @click="setMinute(0)">:00</button>
                  <button type="button" class="chip" @click="setMinute(15)">:15</button>
                  <button type="button" class="chip" @click="setMinute(30)">:30</button>
                  <button type="button" class="chip" @click="setMinute(45)">:45</button>
                  <button type="button" class="chip" @click="setMinute(50)">:50</button>
                </div>
              </div>
            </div>
          </div>

          <!-- Footer Actions & Presets -->
          <div class="popup-footer">
            <div class="preset-links">
              <button type="button" class="footer-link" @click="setToday">Hôm nay</button>
              <button type="button" class="footer-link" @click="setNow">Hiện tại</button>
            </div>

            <div class="footer-btns">
              <button type="button" class="btn-cancel" @click="closeDropdown">Đóng</button>
            </div>
          </div>
        </div>
      </Transition>
    </div>

    <p v-if="helperText" class="base-datepicker__helper">{{ helperText }}</p>
  </div>
</template>

<script setup>
import { ref, computed, watch, onMounted, onUnmounted } from 'vue'
import BaseTooltip from '@/components/base/BaseTooltip.vue'

const props = defineProps({
  modelValue: {
    type: String,
    default: ''
    // Expects formatted "YYYY-MM-DDTHH:mm" or "YYYY-MM-DD"
  },
  label: {
    type: String,
    default: ''
  },
  placeholder: {
    type: String,
    default: ''
  },
  enableTime: {
    type: Boolean,
    default: true
  },
  clearable: {
    type: Boolean,
    default: true
  },
  disabled: {
    type: Boolean,
    default: false
  },
  required: {
    type: Boolean,
    default: false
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
  }
})

const emit = defineEmits(['update:modelValue', 'change'])

// Tooltip computed
const activeTooltipContent = computed(() => {
  if (props.error) return props.error
  if (props.tooltip) return props.tooltip
  return ''
})

const activeTooltipVariant = computed(() => {
  if (props.error) return 'error'
  return 'default'
})

const pickerRef = ref(null)
const isOpen = ref(false)

const weekDays = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN']

// Internal selected date state
const selectedDate = ref(new Date())
const selectedHour = ref(9)
const selectedMinute = ref(50)

// Calendar view month & year
const viewMonth = ref(new Date().getMonth())
const viewYear = ref(new Date().getFullYear())

const parseValue = (val) => {
  if (!val) return null
  const d = new Date(val)
  return isNaN(d.getTime()) ? null : d
}

// Sync with modelValue
watch(
  () => props.modelValue,
  (val) => {
    const parsed = parseValue(val)
    if (parsed) {
      selectedDate.value = parsed
      selectedHour.value = parsed.getHours()
      selectedMinute.value = parsed.getMinutes()
      viewMonth.value = parsed.getMonth()
      viewYear.value = parsed.getFullYear()
    }
  },
  { immediate: true }
)

const formattedDisplay = computed(() => {
  if (!props.modelValue) return ''
  const d = parseValue(props.modelValue)
  if (!d) return props.modelValue
  
  const dd = String(d.getDate()).padStart(2, '0')
  const mm = String(d.getMonth() + 1).padStart(2, '0')
  const yyyy = d.getFullYear()

  if (!props.enableTime) {
    return `${dd}/${mm}/${yyyy}`
  }

  const hh = String(d.getHours()).padStart(2, '0')
  const min = String(d.getMinutes()).padStart(2, '0')
  return `${dd}/${mm}/${yyyy} ${hh}:${min}`
})

const calendarDays = computed(() => {
  const days = []
  const firstDayOfMonth = new Date(viewYear.value, viewMonth.value, 1)
  const lastDayOfMonth = new Date(viewYear.value, viewMonth.value + 1, 0)
  
  // In Vietnam/Europe, week starts on Monday (0=Mon, 6=Sun)
  let firstDayIndex = firstDayOfMonth.getDay() - 1
  if (firstDayIndex < 0) firstDayIndex = 6

  // Previous month padding
  const prevMonthLastDay = new Date(viewYear.value, viewMonth.value, 0).getDate()
  for (let i = firstDayIndex - 1; i >= 0; i--) {
    const pDate = new Date(viewYear.value, viewMonth.value - 1, prevMonthLastDay - i)
    days.push({
      day: prevMonthLastDay - i,
      date: pDate,
      isOtherMonth: true
    })
  }

  // Current month days
  for (let d = 1; d <= lastDayOfMonth.getDate(); d++) {
    const cDate = new Date(viewYear.value, viewMonth.value, d)
    days.push({
      day: d,
      date: cDate,
      isOtherMonth: false
    })
  }

  // Next month padding to fill grid (42 cells = 6 rows)
  const remaining = 42 - days.length
  for (let n = 1; n <= remaining; n++) {
    const nDate = new Date(viewYear.value, viewMonth.value + 1, n)
    days.push({
      day: n,
      date: nDate,
      isOtherMonth: true
    })
  }

  return days
})

const toggleDropdown = () => {
  if (props.disabled) return
  isOpen.value = !isOpen.value
}

const closeDropdown = () => {
  isOpen.value = false
}

const prevYear = () => {
  viewYear.value--
}

const nextYear = () => {
  viewYear.value++
}

const prevMonth = () => {
  if (viewMonth.value === 0) {
    viewMonth.value = 11
    viewYear.value--
  } else {
    viewMonth.value--
  }
}

const nextMonth = () => {
  if (viewMonth.value === 11) {
    viewMonth.value = 0
    viewYear.value++
  } else {
    viewMonth.value++
  }
}

const emitValue = (shouldClose = false) => {
  if (!selectedDate.value) return
  const d = new Date(selectedDate.value)
  const yyyy = d.getFullYear()
  const mm = String(d.getMonth() + 1).padStart(2, '0')
  const dd = String(d.getDate()).padStart(2, '0')

  let result = `${yyyy}-${mm}-${dd}`
  if (props.enableTime) {
    const hh = String(selectedHour.value).padStart(2, '0')
    const min = String(selectedMinute.value).padStart(2, '0')
    result = `${yyyy}-${mm}-${dd}T${hh}:${min}`
  }

  emit('update:modelValue', result)
  emit('change', result)
  if (shouldClose) {
    closeDropdown()
  }
}

const selectDay = (date) => {
  selectedDate.value = new Date(date)
  emitValue(true)
}

const isSelectedDay = (date) => {
  if (!selectedDate.value) return false
  return (
    date.getDate() === selectedDate.value.getDate() &&
    date.getMonth() === selectedDate.value.getMonth() &&
    date.getFullYear() === selectedDate.value.getFullYear()
  )
}

const isToday = (date) => {
  const today = new Date()
  return (
    date.getDate() === today.getDate() &&
    date.getMonth() === today.getMonth() &&
    date.getFullYear() === today.getFullYear()
  )
}

// Time Adjusters
const adjustHour = (delta) => {
  let h = selectedHour.value + delta
  if (h < 0) h = 23
  if (h > 23) h = 0
  selectedHour.value = h
  emitValue(false)
}

const adjustMinute = (delta) => {
  let m = selectedMinute.value + delta
  if (m < 0) m = 55
  if (m > 59) m = 0
  selectedMinute.value = m
  emitValue(false)
}

const onHourInput = (e) => {
  let val = parseInt(e.target.value) || 0
  selectedHour.value = Math.max(0, Math.min(23, val))
  emitValue(false)
}

const onMinuteInput = (e) => {
  let val = parseInt(e.target.value) || 0
  selectedMinute.value = Math.max(0, Math.min(59, val))
  emitValue(false)
}

const setMinute = (m) => {
  selectedMinute.value = m
  emitValue(false)
}

const setToday = () => {
  const now = new Date()
  selectedDate.value = now
  viewMonth.value = now.getMonth()
  viewYear.value = now.getFullYear()
  emitValue(true)
}

const setNow = () => {
  const now = new Date()
  selectedDate.value = now
  selectedHour.value = now.getHours()
  selectedMinute.value = now.getMinutes()
  viewMonth.value = now.getMonth()
  viewYear.value = now.getFullYear()
  emitValue(true)
}

const applySelection = () => {
  emitValue(true)
}

const clearDate = () => {
  emit('update:modelValue', '')
  emit('change', '')
}

const handleClickOutside = (e) => {
  if (pickerRef.value && !pickerRef.value.contains(e.target)) {
    closeDropdown()
  }
}

onMounted(() => {
  document.addEventListener('click', handleClickOutside)
})

onUnmounted(() => {
  document.removeEventListener('click', handleClickOutside)
})
</script>

<style lang="scss" scoped>
.base-datepicker-group {
  display: flex;
  flex-direction: column;
  gap: 6px;
  width: 100%;
  position: relative;

  &.is-disabled {
    opacity: 0.6;
    pointer-events: none;
  }
}

.base-datepicker__label {
  font-size: $font-xs;
  font-weight: $font-weight-medium;
  color: $color-text-secondary;
  cursor: pointer;

  .required-star {
    color: $color-danger;
    margin-left: 2px;
  }
}

.base-datepicker__wrapper {
  position: relative;
  width: 100%;
}

.base-datepicker__trigger {
  display: flex;
  align-items: center;
  justify-content: space-between;
  width: 100%;
  height: 40px;
  padding: 0 $spacing-3;
  background-color: $color-bg-surface;
  border: 1px solid $color-border;
  border-radius: $radius-md;
  cursor: pointer;
  outline: none;
  transition: all $transition-fast;

  &:hover {
    border-color: $color-border-strong;
  }

  .is-open & {
    border-color: $color-primary;
    box-shadow: 0 0 0 3px rgba(37, 99, 235, 0.12);
  }

  .has-error & {
    border-color: #ef4444 !important;
    box-shadow: 0 0 0 3px rgba(239, 68, 68, 0.15);
  }
}

.trigger-content {
  display: flex;
  align-items: center;
  gap: $spacing-2;
  flex: 1;
  min-width: 0;

  .calendar-icon {
    display: flex;
    align-items: center;
    color: $color-text-muted;
    flex-shrink: 0;
  }

  .selected-val {
    font-size: $font-sm;
    color: $color-text-main;
    font-weight: $font-weight-medium;
    @include text-truncate;
  }

  .placeholder-val {
    font-size: $font-sm;
    color: $color-text-muted;
  }
}

.trigger-actions {
  display: flex;
  align-items: center;
  gap: 4px;

  .clear-btn {
    color: $color-text-muted;
    padding: 2px;
    display: flex;
    align-items: center;
    border-radius: $radius-xs;

    &:hover {
      color: $color-text-main;
      background-color: $color-bg-subtle;
    }
  }

  .arrow-icon {
    display: flex;
    align-items: center;
    color: $color-text-muted;
    transition: transform $transition-fast;

    &.is-rotated {
      transform: rotate(180deg);
      color: $color-primary;
    }
  }
}

// Popup Dropdown
.base-datepicker__popup {
  position: absolute;
  top: calc(100% + 4px);
  left: 0;
  z-index: 300;
  background-color: $color-bg-surface;
  border: 1px solid $color-border;
  border-radius: $radius-lg;
  box-shadow: $shadow-dropdown;
  overflow: hidden;
  display: flex;
  flex-direction: column;
  min-width: 320px;
}

.popup-layout {
  display: flex;
  border-bottom: 1px solid $color-border-light;
}

.calendar-section {
  padding: $spacing-3;
  width: 270px;
}

.calendar-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: $spacing-2;

  .nav-group {
    display: flex;
    align-items: center;
    gap: 1px;
  }

  .month-title {
    font-size: $font-xs;
    font-weight: $font-weight-bold;
    color: $color-text-main;
  }

  .nav-btn {
    display: flex;
    align-items: center;
    justify-content: center;
    width: 26px;
    height: 26px;
    border-radius: $radius-sm;
    color: $color-text-secondary;
    transition: all $transition-fast;

    &:hover {
      background-color: $color-bg-subtle;
      color: $color-text-main;
    }
  }
}

.weekdays-grid {
  display: grid;
  grid-template-columns: repeat(7, 1fr);
  text-align: center;
  margin-bottom: 4px;

  .weekday-cell {
    font-size: 11px;
    font-weight: $font-weight-semibold;
    color: $color-text-muted;
    padding: 4px 0;
  }
}

.days-grid {
  display: grid;
  grid-template-columns: repeat(7, 1fr);
  gap: 2px;

  .day-cell {
    display: flex;
    align-items: center;
    justify-content: center;
    height: 30px;
    font-size: 12px;
    border-radius: $radius-sm;
    color: $color-text-main;
    transition: all $transition-fast;

    &:hover:not(:disabled) {
      background-color: $color-bg-subtle;
      color: $color-primary;
    }

    &.is-other-month {
      color: #cbd5e1;
    }

    &.is-today {
      border: 1px solid $color-primary-border;
      font-weight: $font-weight-bold;
    }

    &.is-selected {
      background-color: $color-primary !important;
      color: #ffffff !important;
      font-weight: $font-weight-bold;
    }
  }
}

// Time Section
.time-section {
  width: 140px;
  background-color: #fafbfd;
  border-left: 1px solid $color-border-light;
  padding: $spacing-3;
  display: flex;
  flex-direction: column;
  gap: $spacing-3;
}

.time-header {
  font-size: 11px;
  font-weight: $font-weight-bold;
  color: $color-text-secondary;
  text-align: center;
}

.time-controls {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 4px;
}

.time-spinner {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 2px;

  .spinner-arrow {
    font-size: 9px;
    color: $color-text-muted;
    padding: 2px 6px;
    border-radius: 2px;
    &:hover {
      background-color: $color-bg-hover;
      color: $color-primary;
    }
  }

  .time-num {
    width: 38px;
    height: 32px;
    text-align: center;
    font-size: $font-sm;
    font-weight: $font-weight-bold;
    border: 1px solid $color-border;
    border-radius: $radius-sm;
    background-color: #ffffff;
    color: $color-text-main;

    &:focus {
      border-color: $color-primary;
    }
  }
}

.time-colon {
  font-weight: $font-weight-bold;
  font-size: 16px;
  color: $color-text-secondary;
  margin: 0 1px;
}

.time-quick-presets {
  display: flex;
  flex-direction: column;
  gap: 4px;

  .quick-label {
    font-size: 10px;
    color: $color-text-muted;
  }

  .quick-chips {
    display: flex;
    flex-wrap: wrap;
    gap: 3px;

    .chip {
      padding: 2px 6px;
      font-size: 10px;
      font-family: $font-mono;
      border: 1px solid $color-border;
      border-radius: 3px;
      background-color: #ffffff;
      color: $color-text-secondary;

      &:hover {
        border-color: $color-primary;
        color: $color-primary;
      }
    }
  }
}

// Popup Footer
.popup-footer {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: $spacing-2 $spacing-3;
  background-color: $color-bg-subtle;
}

.preset-links {
  display: flex;
  align-items: center;
  gap: $spacing-2;

  .footer-link {
    font-size: 11px;
    color: $color-primary;
    font-weight: $font-weight-medium;
    &:hover {
      text-decoration: underline;
    }
  }
}

.footer-btns {
  display: flex;
  align-items: center;
  gap: $spacing-2;

  .btn-cancel {
    font-size: 11px;
    padding: 4px 8px;
    border-radius: $radius-sm;
    color: $color-text-secondary;
    &:hover {
      background-color: $color-bg-hover;
    }
  }

  .btn-apply {
    font-size: 11px;
    font-weight: $font-weight-semibold;
    padding: 4px 10px;
    border-radius: $radius-sm;
    background-color: $color-primary;
    color: #ffffff;
    &:hover {
      background-color: $color-primary-hover;
    }
  }
}

.base-datepicker__error {
  font-size: 11px;
  color: $color-danger;
}

.base-datepicker__helper {
  font-size: 11px;
  color: $color-text-muted;
}

// Transitions
.picker-fade-enter-active,
.picker-fade-leave-active {
  transition: opacity $transition-fast, transform $transition-fast;
}

.picker-fade-enter-from,
.picker-fade-leave-to {
  opacity: 0;
  transform: translateY(-6px);
}
</style>
