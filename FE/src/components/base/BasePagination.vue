<template>
  <div class="base-pagination">
    <!-- Left: Tổng số bản ghi -->
    <div class="base-pagination__left">
      <span class="base-pagination__total">
        Tổng số: <strong>{{ activeTotal.toLocaleString('vi-VN') }}</strong>
      </span>
    </div>

    <!-- Right: Phân trang & Điều hướng -->
    <div class="base-pagination__right">
      <!-- Chọn số dòng / trang -->
      <div v-if="showSizeChanger" class="base-pagination__size-changer">
        <span class="base-pagination__size-label">Số dòng/trang</span>
        <div class="base-pagination__select-wrapper">
          <select
            :value="activePageSize"
            class="base-pagination__select"
            @change="onSizeChange($event.target.value)"
          >
            <option v-for="opt in pageSizeOptions" :key="opt" :value="opt">
              {{ opt }}
            </option>
          </select>
          <svg
            class="base-pagination__select-arrow"
            width="12"
            height="12"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            stroke-width="2"
            stroke-linecap="round"
            stroke-linejoin="round"
          >
            <polyline points="6 9 12 15 18 9"></polyline>
          </svg>
        </div>
      </div>

      <!-- Hiển thị trang hiện tại và tổng số trang -->
      <div class="base-pagination__pages-text">
        {{ pageDisplayText }}
      </div>

      <!-- 4 Nút điều hướng -->
      <div class="base-pagination__nav">
        <!-- 1. Trang đầu -->
        <BaseTooltip content="Trang đầu" placement="top">
          <button
            type="button"
            class="pagination-nav-btn"
            :disabled="activePage <= 1"
            aria-label="Trang đầu"
            @click="goToPage(1)"
          >
            <svg
              width="15"
              height="15"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              stroke-width="2"
              stroke-linecap="round"
              stroke-linejoin="round"
            >
              <line x1="5" y1="5" x2="5" y2="19"></line>
              <polyline points="19 19 12 12 19 5"></polyline>
            </svg>
          </button>
        </BaseTooltip>

        <!-- 2. Trang trước -->
        <BaseTooltip content="Trang trước" placement="top">
          <button
            type="button"
            class="pagination-nav-btn"
            :disabled="activePage <= 1"
            aria-label="Trang trước"
            @click="goToPage(activePage - 1)"
          >
            <svg
              width="15"
              height="15"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              stroke-width="2"
              stroke-linecap="round"
              stroke-linejoin="round"
            >
              <polyline points="15 18 9 12 15 6"></polyline>
            </svg>
          </button>
        </BaseTooltip>

        <!-- 3. Trang sau -->
        <BaseTooltip content="Trang sau" placement="top">
          <button
            type="button"
            class="pagination-nav-btn"
            :disabled="activePage >= totalPages"
            aria-label="Trang sau"
            @click="goToPage(activePage + 1)"
          >
            <svg
              width="15"
              height="15"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              stroke-width="2"
              stroke-linecap="round"
              stroke-linejoin="round"
            >
              <polyline points="9 18 15 12 9 6"></polyline>
            </svg>
          </button>
        </BaseTooltip>

        <!-- 4. Trang cuối -->
        <BaseTooltip content="Trang cuối" placement="top">
          <button
            type="button"
            class="pagination-nav-btn"
            :disabled="activePage >= totalPages"
            aria-label="Trang cuối"
            @click="goToPage(totalPages)"
          >
            <svg
              width="15"
              height="15"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              stroke-width="2"
              stroke-linecap="round"
              stroke-linejoin="round"
            >
              <polyline points="5 5 12 12 5 19"></polyline>
              <line x1="19" y1="5" x2="19" y2="19"></line>
            </svg>
          </button>
        </BaseTooltip>
      </div>
    </div>
  </div>
</template>

<script setup>
import { computed } from 'vue'
import BaseTooltip from '@/components/base/BaseTooltip.vue'

const props = defineProps({
  currentPage: {
    type: Number,
    default: 1
  },
  modelValue: {
    type: Number,
    default: null
  },
  total: {
    type: Number,
    default: 0
  },
  totalItems: {
    type: Number,
    default: null
  },
  pageSize: {
    type: Number,
    default: 20
  },
  pageSizeOptions: {
    type: Array,
    default: () => [10, 20, 50, 100]
  },
  showTotal: {
    type: Boolean,
    default: true
  },
  showSizeChanger: {
    type: Boolean,
    default: true
  }
})

const emit = defineEmits([
  'update:currentPage',
  'update:modelValue',
  'update:pageSize',
  'change',
  'page-change',
  'size-change'
])

// Xác định trang hiện tại
const activePage = computed(() => {
  if (props.modelValue !== null && props.modelValue !== undefined) {
    return Number(props.modelValue) || 1
  }
  return Number(props.currentPage) || 1
})

// Xác định tổng số bản ghi
const activeTotal = computed(() => {
  if (props.totalItems !== null && props.totalItems !== undefined) {
    return Number(props.totalItems) || 0
  }
  return Number(props.total) || 0
})

// Xác định kích thước trang
const activePageSize = computed(() => {
  return Number(props.pageSize) || 20
})

// Tính tổng số trang
const totalPages = computed(() => {
  const size = activePageSize.value || 20
  if (activeTotal.value <= 0) return 1
  return Math.ceil(activeTotal.value / size) || 1
})

// Chuỗi hiển thị trang:
// - Nếu chỉ có 1 trang (hoặc 0 bản ghi): hiển thị "1" (hoặc "0")
// - Nếu nhiều hơn 1 trang: hiển thị "{trangHiệnTại} - {tổngSốTrang}" (ví dụ "1 - 2", "2 - 3")
const pageDisplayText = computed(() => {
  if (activeTotal.value <= 0) return '0'
  if (totalPages.value <= 1) return '1'
  return `${activePage.value} - ${totalPages.value}`
})

const goToPage = (page) => {
  const targetPage = Math.max(1, Math.min(page, totalPages.value))
  if (targetPage === activePage.value && page !== 1 && page !== totalPages.value) return

  emit('update:currentPage', targetPage)
  emit('update:modelValue', targetPage)
  emit('page-change', targetPage)
  emit('change', { page: targetPage, pageSize: activePageSize.value })
}

const onSizeChange = (newSize) => {
  const size = Number(newSize) || 20
  emit('update:pageSize', size)
  emit('size-change', size)

  // Đưa về trang 1 khi đổi số dòng/trang để tránh lệch trang
  emit('update:currentPage', 1)
  emit('update:modelValue', 1)
  emit('change', { page: 1, pageSize: size })
}
</script>

<style lang="scss" scoped>
.base-pagination {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: $spacing-3 $spacing-4;
  border-top: 1px solid $color-border;
  background-color: $color-bg-surface;
  user-select: none;
}

.base-pagination__left {
  display: flex;
  align-items: center;
}

.base-pagination__total {
  font-size: $font-sm;
  color: $color-text-secondary;

  strong {
    font-weight: $font-weight-bold;
    color: $color-text-main;
  }
}

.base-pagination__right {
  display: flex;
  align-items: center;
  gap: $spacing-5;
}

.base-pagination__size-changer {
  display: flex;
  align-items: center;
  gap: $spacing-2;
}

.base-pagination__size-label {
  font-size: $font-sm;
  color: $color-text-secondary;
  white-space: nowrap;
}

.base-pagination__select-wrapper {
  position: relative;
  display: inline-flex;
  align-items: center;
}

.base-pagination__select {
  appearance: none;
  -webkit-appearance: none;
  background-color: #ffffff;
  border: 1px solid $color-border;
  border-radius: $radius-sm;
  padding: 4px 28px 4px 10px;
  font-size: $font-sm;
  color: $color-text-main;
  cursor: pointer;
  outline: none;
  transition: border-color $transition-fast, box-shadow $transition-fast;
  line-height: 1.5;

  &:hover {
    border-color: #94a3b8;
  }

  &:focus {
    border-color: $color-primary;
    box-shadow: 0 0 0 2px rgba(37, 99, 235, 0.15);
  }
}

.base-pagination__select-arrow {
  position: absolute;
  right: 8px;
  pointer-events: none;
  color: $color-text-muted;
}

.base-pagination__pages-text {
  font-size: $font-sm;
  font-weight: $font-weight-medium;
  color: $color-text-main;
  min-width: 36px;
  text-align: center;
  white-space: nowrap;
}

.base-pagination__nav {
  display: flex;
  align-items: center;
  gap: 4px;

  :deep(.base-tooltip-trigger) {
    display: inline-flex;
    width: auto;
  }
}

.pagination-nav-btn {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 30px;
  height: 30px;
  border-radius: $radius-sm;
  border: 1px solid transparent;
  background-color: transparent;
  color: $color-text-secondary;
  cursor: pointer;
  transition: all $transition-fast;
  padding: 0;

  &:hover:not(:disabled) {
    background-color: $color-bg-subtle;
    color: $color-text-main;
    border-color: $color-border-light;
  }

  &:disabled {
    opacity: 0.35;
    cursor: not-allowed;
  }
}
</style>
