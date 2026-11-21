<template>
  <div class="base-tabs">
    <div class="tabs-nav">
      <button
        v-for="tab in tabs"
        :key="tab.key"
        :class="['tab-item', { 'is-active': modelValue === tab.key }]"
        @click="$emit('update:modelValue', tab.key)"
      >
        <span v-if="tab.icon" class="tab-icon">
          <component :is="tab.icon" />
        </span>
        <span class="tab-label">{{ tab.label }}</span>
        <span v-if="tab.badge !== undefined" class="tab-badge">{{ tab.badge }}</span>
      </button>
    </div>
    <div class="tabs-content">
      <slot></slot>
    </div>
  </div>
</template>

<script setup>
defineProps({
  modelValue: {
    type: String,
    required: true
  },
  tabs: {
    type: Array,
    required: true
    // Structure: [{ key: 'tab1', label: 'Tab 1', icon: Component, badge: 3 }]
  }
})

defineEmits(['update:modelValue'])
</script>

<style lang="scss" scoped>
.base-tabs {
  display: flex;
  flex-direction: column;
  gap: $spacing-4;
}

.tabs-nav {
  display: flex;
  align-items: center;
  gap: $spacing-1;
  border-bottom: 1px solid $color-border;
  overflow-x: auto;
}

.tab-item {
  display: flex;
  align-items: center;
  gap: 6px;
  padding: $spacing-3 $spacing-4;
  font-size: $font-sm;
  font-weight: $font-weight-medium;
  color: $color-text-secondary;
  border-bottom: 2px solid transparent;
  transition: all $transition-fast;
  margin-bottom: -1px;
  white-space: nowrap;

  &:hover {
    color: $color-text-main;
  }

  &.is-active {
    color: $color-primary;
    border-bottom-color: $color-primary;
    font-weight: $font-weight-semibold;
  }
}

.tab-badge {
  background-color: $color-bg-subtle;
  color: $color-text-secondary;
  padding: 1px 6px;
  border-radius: $radius-full;
  font-size: 11px;
  font-weight: $font-weight-semibold;

  .is-active & {
    background-color: $color-primary-light;
    color: $color-primary;
  }
}

.tabs-content {
  width: 100%;
}
</style>
