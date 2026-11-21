<template>
  <div
    ref="selectRef"
    :class="[
      'base-select-group',
      {
        'has-error': !!error,
        'is-disabled': disabled,
        'is-open': isOpen
      }
    ]"
  >
    <label v-if="label" class="base-select__label" @click="toggleDropdown">
      {{ label }}
      <span v-if="required" class="required-star">*</span>
    </label>

    <div class="base-select__wrapper">
      <!-- Custom Trigger -->
      <div
        tabindex="0"
        role="button"
        :aria-expanded="isOpen"
        class="base-select__trigger"
        @click="toggleDropdown"
        @keydown.down.prevent="onKeyDown"
        @keydown.up.prevent="onKeyUp"
        @keydown.enter.prevent="onKeyEnter"
        @keydown.esc.prevent="closeDropdown"
      >
        <div class="base-select__selected">
          <span v-if="selectedOption" class="selected-text">
            {{ selectedOption.label }}
          </span>
          <span v-else class="placeholder-text">
            {{ placeholder || 'Vui lòng chọn...' }}
          </span>
        </div>

        <div class="base-select__arrow" :class="{ 'is-rotated': isOpen }">
          <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <polyline points="6 9 12 15 18 9"></polyline>
          </svg>
        </div>
      </div>

      <!-- Custom Dropdown Menu -->
      <Transition name="dropdown-slide">
        <div v-if="isOpen" class="base-select__dropdown">
          <ul class="options-list" role="listbox">
            <li
              v-for="(opt, idx) in normalizedOptions"
              :key="opt.value"
              role="option"
              :aria-selected="opt.value === modelValue"
              :class="[
                'option-item',
                {
                  'is-selected': opt.value === modelValue,
                  'is-highlighted': idx === highlightedIndex
                }
              ]"
              @mouseenter="highlightedIndex = idx"
              @click.stop="selectOption(opt)"
            >
              <span class="option-label">{{ opt.label }}</span>
              <span v-if="opt.value === modelValue" class="check-icon">
                <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
                  <polyline points="20 6 9 17 4 12"></polyline>
                </svg>
              </span>
            </li>
          </ul>
        </div>
      </Transition>
    </div>

    <p v-if="error" class="base-select__error">{{ error }}</p>
  </div>
</template>

<script setup>
import { ref, computed, onMounted, onUnmounted } from 'vue'

const props = defineProps({
  modelValue: {
    type: [String, Number],
    default: ''
  },
  options: {
    type: Array,
    default: () => []
  },
  label: {
    type: String,
    default: ''
  },
  placeholder: {
    type: String,
    default: ''
  },
  error: {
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
  }
})

const emit = defineEmits(['update:modelValue', 'change'])

const selectRef = ref(null)
const isOpen = ref(false)
const highlightedIndex = ref(-1)

const normalizedOptions = computed(() => {
  return props.options.map(opt => {
    if (typeof opt === 'object' && opt !== null) {
      return {
        value: opt.value !== undefined ? opt.value : opt.id,
        label: opt.label !== undefined ? opt.label : String(opt.value)
      }
    }
    return {
      value: opt,
      label: String(opt)
    }
  })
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
  isOpen.value = true
  highlightedIndex.value = normalizedOptions.value.findIndex(opt => opt.value === props.modelValue)
}

const closeDropdown = () => {
  isOpen.value = false
}

const selectOption = (opt) => {
  emit('update:modelValue', opt.value)
  emit('change', opt.value)
  closeDropdown()
}

const onKeyDown = () => {
  if (!isOpen.value) {
    openDropdown()
    return
  }
  if (normalizedOptions.value.length === 0) return
  highlightedIndex.value = (highlightedIndex.value + 1) % normalizedOptions.value.length
}

const onKeyUp = () => {
  if (!isOpen.value) {
    openDropdown()
    return
  }
  if (normalizedOptions.value.length === 0) return
  highlightedIndex.value = (highlightedIndex.value - 1 + normalizedOptions.value.length) % normalizedOptions.value.length
}

const onKeyEnter = () => {
  if (!isOpen.value) {
    openDropdown()
    return
  }
  if (highlightedIndex.value >= 0 && highlightedIndex.value < normalizedOptions.value.length) {
    selectOption(normalizedOptions.value[highlightedIndex.value])
  }
}

const handleClickOutside = (event) => {
  if (selectRef.value && !selectRef.value.contains(event.target)) {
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
.base-select-group {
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

.base-select__label {
  font-size: $font-xs;
  font-weight: $font-weight-medium;
  color: $color-text-secondary;
  cursor: pointer;

  .required-star {
    color: $color-danger;
    margin-left: 2px;
  }
}

.base-select__wrapper {
  position: relative;
  width: 100%;
}

.base-select__trigger {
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
    border-color: $color-danger;
    box-shadow: 0 0 0 3px rgba(239, 68, 68, 0.12);
  }
}

.base-select__selected {
  flex: 1;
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

.base-select__arrow {
  display: flex;
  align-items: center;
  color: $color-text-muted;
  transition: transform $transition-fast;

  &.is-rotated {
    transform: rotate(180deg);
    color: $color-primary;
  }
}

.base-select__dropdown {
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
}

.option-label {
  @include text-truncate;
}

.check-icon {
  display: flex;
  align-items: center;
  color: $color-primary;
  margin-left: $spacing-2;
  flex-shrink: 0;
}

.base-select__error {
  font-size: 11px;
  color: $color-danger;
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
