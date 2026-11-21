<template>
  <div :class="['base-card', { 'is-hoverable': hoverable, 'no-padding': noPadding }]">
    <div v-if="$slots.header || title" class="base-card__header">
      <div class="base-card__title-group">
        <h3 v-if="title" class="base-card__title">{{ title }}</h3>
        <p v-if="subtitle" class="base-card__subtitle">{{ subtitle }}</p>
        <slot name="header"></slot>
      </div>
      <div v-if="$slots.actions" class="base-card__actions">
        <slot name="actions"></slot>
      </div>
    </div>
    
    <div class="base-card__body">
      <slot></slot>
    </div>

    <div v-if="$slots.footer" class="base-card__footer">
      <slot name="footer"></slot>
    </div>
  </div>
</template>

<script setup>
defineProps({
  title: {
    type: String,
    default: ''
  },
  subtitle: {
    type: String,
    default: ''
  },
  hoverable: {
    type: Boolean,
    default: false
  },
  noPadding: {
    type: Boolean,
    default: false
  }
})
</script>

<style lang="scss" scoped>
.base-card {
  background-color: $color-bg-surface;
  border: 1px solid $color-border;
  border-radius: $radius-lg;
  box-shadow: $shadow-xs;
  transition: box-shadow $transition-fast, border-color $transition-fast;

  &.is-hoverable:hover {
    border-color: $color-border-strong;
    box-shadow: $shadow-md;
  }

  &__header {
    display: flex;
    align-items: center;
    justify-content: space-between;
    padding: $spacing-4 $spacing-5;
    border-bottom: 1px solid $color-border-light;
    gap: $spacing-3;
  }

  &__title-group {
    display: flex;
    flex-direction: column;
    gap: 2px;
  }

  &__title {
    font-size: $font-base;
    font-weight: $font-weight-semibold;
    color: $color-text-main;
  }

  &__subtitle {
    font-size: $font-xs;
    color: $color-text-secondary;
  }

  &__actions {
    display: flex;
    align-items: center;
    gap: $spacing-2;
  }

  &__body {
    padding: $spacing-5;
  }

  &.no-padding &__body {
    padding: 0;
  }

  &__footer {
    padding: $spacing-3 $spacing-5;
    background-color: $color-bg-subtle;
    border-top: 1px solid $color-border-light;
    border-bottom-left-radius: $radius-lg;
    border-bottom-right-radius: $radius-lg;
  }
}
</style>
