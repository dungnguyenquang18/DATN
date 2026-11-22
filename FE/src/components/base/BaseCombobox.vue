<template>
  <div
    ref="comboboxRef"
    :class="[
      'base-combobox-group',
      `base-combobox-group--${size}`,
      {
        'has-error': !!error,
        'is-disabled': disabled,
        'is-open': isOpen
      }
    ]"
  >
    <label v-if="label" class="base-combobox__label" @click="toggleDropdown">
      {{ label }}
      <span v-if="required" class="required-star">*</span>
    </label>

    <div class="base-combobox__wrapper">
      <!-- Trigger Button / Box -->
      <div
        tabindex="0"
        role="combobox"
        :aria-expanded="isOpen"
        :class="['base-combobox__trigger', { 'is-focused': isOpen }]"
        @click="toggleDropdown"
        @keydown.down.prevent="onKeyDown"
        @keydown.up.prevent="onKeyUp"
        @keydown.enter.prevent="onKeyEnter"
        @keydown.esc.prevent="closeDropdown"
      >
        <div class="base-combobox__selected">
          <span v-if="$slots.prefix" class="prefix-slot">
            <slot name="prefix"></slot>
          </span>

          <span v-if="selectedOption" class="selected-text font-medium">
            <slot name="selected" :option="selectedOption">
              {{ selectedOption.label }}
            </slot>
          </span>
          <span v-else class="placeholder-text">
            {{ placeholder || 'Vui lòng chọn...' }}
          </span>
        </div>

        <div class="base-combobox__actions">
          <BaseTooltip v-if="clearable && modelValue" content="Xóa lựa chọn" placement="top">
            <button
              type="button"
              class="action-btn clear-btn"
              @click.stop="clearSelection"
            >
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <line x1="18" y1="6" x2="6" y2="18"></line>
                <line x1="6" y1="6" x2="18" y2="18"></line>
              </svg>
            </button>
          </BaseTooltip>

          <span class="chevron-icon" :class="{ 'is-rotated': isOpen }">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <polyline points="6 9 12 15 18 9"></polyline>
            </svg>
          </span>
        </div>
      </div>

      <!-- Custom Dropdown Menu -->
      <Transition name="dropdown-slide">
        <div v-if="isOpen" :class="['base-combobox__dropdown', { 'is-dropup': isDropup }]">
          <!-- Search box inside dropdown if searchable -->
          <div v-if="searchable" class="dropdown-search">
            <svg class="search-icon" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <circle cx="11" cy="11" r="8"></circle>
              <line x1="21" y1="21" x2="16.65" y2="16.65"></line>
            </svg>
            <input
              ref="searchInputRef"
              v-model="searchQuery"
              type="text"
              class="search-input"
              :placeholder="searchPlaceholder || 'Gõ để tìm kiếm...'"
              @click.stop
              @keydown.down.prevent="onKeyDown"
              @keydown.up.prevent="onKeyUp"
              @keydown.enter.prevent="onKeyEnter"
              @keydown.esc.prevent="closeDropdown"
            />
            <button
              v-if="searchQuery"
              type="button"
              class="search-clear"
              @click.stop="searchQuery = ''"
            >
              <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <line x1="18" y1="6" x2="6" y2="18"></line>
                <line x1="6" y1="6" x2="18" y2="18"></line>
              </svg>
            </button>
          </div>

          <!-- Options List -->
          <ul class="options-list" role="listbox">
            <li
              v-for="(opt, idx) in filteredOptions"
              :key="opt.value"
              role="option"
              :aria-selected="opt.value === modelValue"
              :class="[
                'option-item',
                {
                  'is-selected': opt.value === modelValue,
                  'is-highlighted': idx === highlightedIndex,
                  'is-disabled': opt.disabled
                }
              ]"
              @mouseenter="highlightedIndex = idx"
              @click.stop="selectOption(opt)"
            >
              <div class="option-content">
                <slot name="option" :option="opt">
                  <span class="option-label">{{ opt.label }}</span>
                  <span v-if="opt.sublabel" class="option-sublabel">{{ opt.sublabel }}</span>
                </slot>
              </div>

              <span v-if="opt.value === modelValue" class="check-icon">
                <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
                  <polyline points="20 6 9 17 4 12"></polyline>
                </svg>
              </span>
            </li>

            <!-- Empty result -->
            <li v-if="filteredOptions.length === 0" class="option-empty">
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
                <circle cx="11" cy="11" r="8"></circle>
                <line x1="21" y1="21" x2="16.65" y2="16.65"></line>
              </svg>
              <span>Không tìm thấy mục phù hợp</span>
            </li>
          </ul>
        </div>
      </Transition>
    </div>

    <p v-if="error" class="base-combobox__error">{{ error }}</p>
    <p v-else-if="helperText" class="base-combobox__helper">{{ helperText }}</p>
  </div>
</template>

<script setup>
import { ref, computed, watch, nextTick, onMounted, onUnmounted } from 'vue'
import BaseTooltip from '@/components/base/BaseTooltip.vue'

const props = defineProps({
  modelValue: {
    type: [String, Number],
    default: ''
  },
  size: {
    type: String,
    default: 'md',
    validator: v => ['sm', 'md'].includes(v)
  },
  placement: {
    type: String,
    default: 'auto',
    validator: v => ['auto', 'top', 'bottom'].includes(v)
  },
  options: {
    type: Array,
    required: true
    // Formats:
    // 1. Array of objects: [{ value: '1', label: 'Item 1', sublabel: 'Sub text', disabled: false }]
    // 2. Array of primitives: ['Item 1', 'Item 2']
  },
  label: {
    type: String,
    default: ''
  },
  placeholder: {
    type: String,
    default: 'Vui lòng chọn...'
  },
  searchPlaceholder: {
    type: String,
    default: 'Gõ để tìm kiếm...'
  },
  searchable: {
    type: Boolean,
    default: true
  },
  clearable: {
    type: Boolean,
    default: false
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
  helperText: {
    type: String,
    default: ''
  }
})

const emit = defineEmits(['update:modelValue', 'change'])

const comboboxRef = ref(null)
const searchInputRef = ref(null)
const isOpen = ref(false)
const isDropup = ref(false)
const searchQuery = ref('')
const highlightedIndex = ref(-1)

const updatePlacement = () => {
  if (props.placement === 'top') {
    isDropup.value = true
    return
  }
  if (props.placement === 'bottom') {
    isDropup.value = false
    return
  }
  if (comboboxRef.value) {
    const rect = comboboxRef.value.getBoundingClientRect()
    const spaceBelow = window.innerHeight - rect.bottom
    const spaceAbove = rect.top
    isDropup.value = spaceBelow < 220 && spaceAbove > spaceBelow
  }
}

// Normalize options
const normalizedOptions = computed(() => {
  return props.options.map(opt => {
    if (typeof opt === 'object' && opt !== null) {
      return {
        value: opt.value !== undefined ? opt.value : opt.id,
        label: opt.label !== undefined ? opt.label : opt.name || String(opt.value),
        sublabel: opt.sublabel || '',
        disabled: !!opt.disabled,
        raw: opt
      }
    }
    return {
      value: opt,
      label: String(opt),
      sublabel: '',
      disabled: false,
      raw: opt
    }
  })
})

const filteredOptions = computed(() => {
  if (!props.searchable || !searchQuery.value.trim()) {
    return normalizedOptions.value
  }
  const q = searchQuery.value.toLowerCase().trim()
  return normalizedOptions.value.filter(opt =>
    opt.label.toLowerCase().includes(q) || (opt.sublabel && opt.sublabel.toLowerCase().includes(q))
  )
})

const selectedOption = computed(() => {
  return normalizedOptions.value.find(opt => opt.value === props.modelValue) || null
})

const toggleDropdown = () => {
  if (props.disabled) return
  if (isOpen.value) {
    closeDropdown()
  } else {
    openDropdown()
  }
}

const openDropdown = () => {
  updatePlacement()
  isOpen.value = true
  searchQuery.value = ''
  highlightedIndex.value = filteredOptions.value.findIndex(opt => opt.value === props.modelValue)
  if (highlightedIndex.value === -1) highlightedIndex.value = 0

  nextTick(() => {
    if (props.searchable && searchInputRef.value) {
      searchInputRef.value.focus()
    }
  })
}

const closeDropdown = () => {
  isOpen.value = false
  searchQuery.value = ''
}

const selectOption = (opt) => {
  if (opt.disabled) return
  emit('update:modelValue', opt.value)
  emit('change', opt.value, opt)
  closeDropdown()
}

const clearSelection = () => {
  emit('update:modelValue', '')
  emit('change', '', null)
}

// Keyboard navigation
const onKeyDown = () => {
  if (!isOpen.value) {
    openDropdown()
    return
  }
  if (filteredOptions.value.length === 0) return
  highlightedIndex.value = (highlightedIndex.value + 1) % filteredOptions.value.length
}

const onKeyUp = () => {
  if (!isOpen.value) {
    openDropdown()
    return
  }
  if (filteredOptions.value.length === 0) return
  highlightedIndex.value = (highlightedIndex.value - 1 + filteredOptions.value.length) % filteredOptions.value.length
}

const onKeyEnter = () => {
  if (!isOpen.value) {
    openDropdown()
    return
  }
  if (highlightedIndex.value >= 0 && highlightedIndex.value < filteredOptions.value.length) {
    selectOption(filteredOptions.value[highlightedIndex.value])
  }
}

// Click outside handling
const handleClickOutside = (event) => {
  if (comboboxRef.value && !comboboxRef.value.contains(event.target)) {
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
.base-combobox-group {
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

.base-combobox__label {
  font-size: $font-xs;
  font-weight: $font-weight-medium;
  color: $color-text-secondary;
  cursor: pointer;

  .required-star {
    color: $color-danger;
    margin-left: 2px;
  }
}

.base-combobox__wrapper {
  position: relative;
  width: 100%;
}

.base-combobox__trigger {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: $spacing-2;
  min-height: 40px;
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

  &.is-focused {
    border-color: $color-primary;
    box-shadow: 0 0 0 3px rgba(37, 99, 235, 0.12);
  }

  .has-error & {
    border-color: $color-danger;
    &:focus-within {
      box-shadow: 0 0 0 3px rgba(239, 68, 68, 0.12);
    }
  }
}

.base-combobox__selected {
  flex: 1;
  display: flex;
  align-items: center;
  gap: $spacing-2;
  min-width: 0;

  .selected-text {
    font-size: $font-sm;
    color: $color-text-main;
    @include text-truncate;
  }

  .placeholder-text {
    font-size: $font-sm;
    color: $color-text-muted;
  }
}

.base-combobox__actions {
  display: flex;
  align-items: center;
  gap: 4px;
  flex-shrink: 0;

  .action-btn {
    display: flex;
    align-items: center;
    justify-content: center;
    color: $color-text-muted;
    padding: 2px;
    border-radius: $radius-xs;

    &:hover {
      color: $color-text-main;
      background-color: $color-bg-subtle;
    }
  }

  .chevron-icon {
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

// Dropdown Popover
.base-combobox__dropdown {
  position: absolute;
  top: calc(100% + 4px);
  left: 0;
  right: 0;
  z-index: 250;
  background-color: $color-bg-surface;
  border: 1px solid $color-border;
  border-radius: $radius-md;
  box-shadow: $shadow-dropdown;
  overflow: hidden;
  display: flex;
  flex-direction: column;

  &.is-dropup {
    top: auto;
    bottom: calc(100% + 4px);
    box-shadow: 0 -6px 20px rgba(0, 0, 0, 0.12);
  }
}

.base-combobox-group--sm {
  .base-combobox__trigger {
    min-height: 28px;
    height: 28px;
    padding: 0 8px;
    border-radius: $radius-sm;
  }

  .base-combobox__selected {
    .selected-text {
      font-size: 12px;
    }
    .placeholder-text {
      font-size: 12px;
    }
  }

  .chevron-icon svg {
    width: 13px;
    height: 13px;
  }

  .option-item {
    padding: 6px 10px;
    font-size: 12px;
  }
}

.dropdown-search {
  position: relative;
  display: flex;
  align-items: center;
  padding: $spacing-2 $spacing-3;
  border-bottom: 1px solid $color-border-light;
  background-color: #fafbfd;

  .search-icon {
    color: $color-text-muted;
    margin-right: $spacing-2;
    flex-shrink: 0;
  }

  .search-input {
    width: 100%;
    border: none;
    background: transparent;
    font-size: $font-xs;
    color: $color-text-main;

    &::placeholder {
      color: $color-text-muted;
    }
  }

  .search-clear {
    color: $color-text-muted;
    display: flex;
    align-items: center;
    padding: 2px;

    &:hover {
      color: $color-text-main;
    }
  }
}

.options-list {
  list-style: none;
  margin: 0;
  padding: 4px;
  max-height: 240px;
  overflow-y: auto;
  @include custom-scrollbar(5px);
}

.option-item {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 8px 12px;
  border-radius: $radius-sm;
  cursor: pointer;
  font-size: $font-sm;
  color: $color-text-main;
  transition: all $transition-fast;

  &:hover, &.is-highlighted {
    background-color: $color-bg-subtle;
    color: $color-primary;
  }

  &.is-selected {
    background-color: $color-primary-light;
    color: $color-primary;
    font-weight: $font-weight-medium;
  }

  &.is-disabled {
    opacity: 0.5;
    cursor: not-allowed;
    pointer-events: none;
  }
}

.option-content {
  display: flex;
  flex-direction: column;
  gap: 2px;
  min-width: 0;
  flex: 1;
}

.option-label {
  @include text-truncate;
}

.option-sublabel {
  font-size: 11px;
  color: $color-text-muted;
  @include text-truncate;
}

.check-icon {
  display: flex;
  align-items: center;
  color: $color-primary;
  margin-left: $spacing-2;
  flex-shrink: 0;
}

.option-empty {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: $spacing-2;
  padding: $spacing-6 $spacing-3;
  color: $color-text-muted;
  font-size: $font-xs;
}

.base-combobox__error {
  font-size: 11px;
  color: $color-danger;
}

.base-combobox__helper {
  font-size: 11px;
  color: $color-text-muted;
}

// Transitions
.dropdown-slide-enter-active,
.dropdown-slide-leave-active {
  transition: opacity $transition-fast, transform $transition-fast;
}

.dropdown-slide-enter-from,
.dropdown-slide-leave-to {
  opacity: 0;
  transform: translateY(-6px);
}
</style>
