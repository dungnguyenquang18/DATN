<template>
  <div class="base-table-container">
    <div v-if="loading" class="table-loading-overlay">
      <div class="spinner"></div>
      <span>Đang tải dữ liệu...</span>
    </div>

    <!-- 1. Header cố định: không có thanh cuộn dọc, cố định ở trên cùng của bảng -->
    <div
      ref="headerWrapperRef"
      class="table-header-wrapper"
      :class="{ 'has-scroll-gutter': hasVerticalScroll }"
    >
      <table class="base-table base-table--header" :style="{ minWidth: tableMinWidth }">
        <colgroup>
          <col
            v-for="col in columns"
            :key="col.key"
            :style="col.width ? { width: col.width } : {}"
          />
        </colgroup>
        <thead>
          <tr>
            <th
              v-for="col in columns"
              :key="col.key"
              :style="{ width: col.width, textAlign: col.align || 'left' }"
              :class="['table-th', col.class]"
            >
              {{ col.label }}
            </th>
          </tr>
        </thead>
      </table>
    </div>

    <!-- 2. Body cuộn độc lập: chỉ vùng này có thanh cuộn dọc (bắt đầu dưới header, kết thúc trên footer) -->
    <div
      ref="bodyWrapperRef"
      class="table-body-wrapper"
      :style="scrollWrapperStyle"
      @scroll="onBodyScroll"
    >
      <table class="base-table base-table--body" :style="{ minWidth: tableMinWidth }">
        <colgroup>
          <col
            v-for="col in columns"
            :key="col.key"
            :style="col.width ? { width: col.width } : {}"
          />
        </colgroup>
        <tbody v-if="displayData && displayData.length > 0">
          <tr
            v-for="(row, index) in displayData"
            :key="row.id || index"
            :class="['table-row', { 'is-clickable': rowClickable }]"
            @click="rowClickable && $emit('row-click', row)"
          >
            <td
              v-for="col in columns"
              :key="col.key"
              :style="{ textAlign: col.align || 'left' }"
              :class="['table-td', col.tdClass]"
            >
              <slot :name="col.key" :row="row" :index="index">
                {{ row[col.key] !== undefined ? row[col.key] : '-' }}
              </slot>
            </td>
          </tr>
        </tbody>
        <tbody v-else-if="!loading">
          <tr>
            <td :colspan="columns.length" class="table-empty">
              <slot name="empty">
                <div class="empty-state">
                  <svg width="40" height="40" viewBox="0 0 24 24" fill="none" stroke="#94a3b8" stroke-width="1.5">
                    <circle cx="12" cy="12" r="10"></circle>
                    <line x1="8" y1="12" x2="16" y2="12"></line>
                  </svg>
                  <p>{{ emptyText }}</p>
                </div>
              </slot>
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <!-- 3. Footer phân trang cố định ở dưới đáy bảng -->
    <BasePagination
      v-if="pagination"
      :current-page="activePage"
      :total="effectiveTotal"
      :page-size="activePageSize"
      :page-size-options="pageSizeOptions"
      @page-change="handlePageChange"
      @size-change="handleSizeChange"
      @change="handlePaginationChange"
    />
  </div>
</template>

<script setup>
import { ref, computed, watch, onMounted, onBeforeUnmount, nextTick } from 'vue'
import BasePagination from '@/components/base/BasePagination.vue'

const props = defineProps({
  columns: {
    type: Array,
    required: true
    // Structure: [{ key: 'name', label: 'Tên', width: '200px', align: 'left' | 'center' | 'right' }]
  },
  data: {
    type: Array,
    default: () => []
  },
  loading: {
    type: Boolean,
    default: false
  },
  emptyText: {
    type: String,
    default: 'Không có dữ liệu trong khoảng thời gian này'
  },
  rowClickable: {
    type: Boolean,
    default: false
  },
  // Chiều cao cuộn của body bảng
  maxHeight: {
    type: String,
    default: '540px'
  },
  height: {
    type: String,
    default: null
  },
  // Cấu hình phân trang
  pagination: {
    type: Boolean,
    default: true
  },
  serverSide: {
    type: Boolean,
    default: false
  },
  currentPage: {
    type: Number,
    default: 1
  },
  pageSize: {
    type: Number,
    default: 20
  },
  pageSizeOptions: {
    type: Array,
    default: () => [10, 20, 50, 100]
  },
  total: {
    type: Number,
    default: undefined
  }
})

const emit = defineEmits([
  'row-click',
  'update:currentPage',
  'update:pageSize',
  'page-change',
  'size-change',
  'pagination-change'
])

const headerWrapperRef = ref(null)
const bodyWrapperRef = ref(null)
const hasVerticalScroll = ref(false)

// Tính tổng độ rộng tối thiểu để bảng không bị co dúm khi màn hình hẹp
const tableMinWidth = computed(() => {
  let totalWidth = 0
  for (const col of props.columns) {
    if (col.width) {
      const match = col.width.match(/(\d+)px/)
      if (match) {
        totalWidth += parseInt(match[1], 10)
      } else {
        totalWidth += 120
      }
    } else {
      totalWidth += 180
    }
  }
  return `${totalWidth}px`
})

// Đồng bộ thanh cuộn ngang giữa header và body
const onBodyScroll = (e) => {
  if (headerWrapperRef.value) {
    headerWrapperRef.value.scrollLeft = e.target.scrollLeft
  }
}

// Kiểm tra xem body có xuất hiện thanh cuộn dọc hay không để bù padding cho header
const checkScroll = () => {
  if (bodyWrapperRef.value) {
    hasVerticalScroll.value =
      bodyWrapperRef.value.scrollHeight > bodyWrapperRef.value.clientHeight
  }
}

// Style áp dụng cho vùng cuộn nội dung bảng
const scrollWrapperStyle = computed(() => {
  const styles = {}
  if (props.height) {
    styles.height = props.height
  }
  if (props.maxHeight) {
    styles.maxHeight = props.maxHeight
  }
  return styles
})

// Trạng thái phân trang nội bộ cho client-side
const internalCurrentPage = ref(props.currentPage || 1)
const internalPageSize = ref(props.pageSize || 20)

// Đồng bộ khi props thay đổi
watch(() => props.currentPage, (val) => {
  if (val !== undefined && val !== null) {
    internalCurrentPage.value = Number(val) || 1
  }
})

watch(() => props.pageSize, (val) => {
  if (val !== undefined && val !== null) {
    internalPageSize.value = Number(val) || 20
  }
})

// Kiểm tra khi dữ liệu thay đổi để không bị out-of-range trang
watch(() => props.data, (newData) => {
  if (!props.serverSide && newData) {
    const maxPage = Math.ceil(newData.length / internalPageSize.value) || 1
    if (internalCurrentPage.value > maxPage) {
      internalCurrentPage.value = 1
    }
  }
  nextTick(checkScroll)
}, { deep: true })

// Tính tổng số bản ghi
const effectiveTotal = computed(() => {
  if (props.total !== undefined && props.total !== null) {
    return Number(props.total) || 0
  }
  return props.data ? props.data.length : 0
})

// Trang hiện tại đang kích hoạt
const activePage = computed(() => {
  return props.serverSide ? (props.currentPage || 1) : internalCurrentPage.value
})

// Số dòng/trang đang kích hoạt
const activePageSize = computed(() => {
  return props.serverSide ? (props.pageSize || 20) : internalPageSize.value
})

// Dữ liệu hiển thị (tự động cắt trang nếu là client-side)
const displayData = computed(() => {
  if (!props.pagination || props.serverSide) {
    return props.data || []
  }
  const page = internalCurrentPage.value
  const size = internalPageSize.value
  const start = (page - 1) * size
  return (props.data || []).slice(start, start + size)
})

watch(displayData, () => {
  nextTick(checkScroll)
})

const handlePageChange = (newPage) => {
  if (!props.serverSide) {
    internalCurrentPage.value = newPage
  }
  emit('update:currentPage', newPage)
  emit('page-change', newPage)
  // Cuộn body về đầu khi đổi trang
  if (bodyWrapperRef.value) {
    bodyWrapperRef.value.scrollTop = 0
  }
}

const handleSizeChange = (newSize) => {
  if (!props.serverSide) {
    internalPageSize.value = newSize
    internalCurrentPage.value = 1
  }
  emit('update:pageSize', newSize)
  emit('update:currentPage', 1)
  emit('size-change', newSize)
  if (bodyWrapperRef.value) {
    bodyWrapperRef.value.scrollTop = 0
  }
}

const handlePaginationChange = (payload) => {
  emit('pagination-change', payload)
}

let resizeObserver = null
onMounted(() => {
  nextTick(() => {
    checkScroll()
    if (bodyWrapperRef.value) {
      resizeObserver = new ResizeObserver(() => {
        checkScroll()
      })
      resizeObserver.observe(bodyWrapperRef.value)
    }
  })
})

onBeforeUnmount(() => {
  if (resizeObserver) {
    resizeObserver.disconnect()
  }
})
</script>

<style lang="scss" scoped>
.base-table-container {
  position: relative;
  width: 100%;
  display: flex;
  flex-direction: column;
  border: 1px solid $color-border;
  border-radius: $radius-lg;
  background-color: $color-bg-surface;
  overflow: hidden;
}

// 1. Header Wrapper: Không có thanh cuộn dọc
.table-header-wrapper {
  overflow-x: hidden;
  overflow-y: hidden;
  flex-shrink: 0;
  background-color: #f8fafc;
  border-bottom: 1px solid $color-border;
  transition: padding-right $transition-fast;

  // Khi body có scrollbar 6px thì header tự bù 6px padding để 2 bảng khớp pixel 100%
  &.has-scroll-gutter {
    padding-right: 6px;
  }
}

// 2. Body Wrapper: Chỉ vùng này có thanh cuộn dọc (bắt đầu dưới header, kết thúc trên footer)
.table-body-wrapper {
  overflow-x: auto;
  overflow-y: auto;
  flex: 1 1 auto;
  min-height: 0;
  @include custom-scrollbar(6px);
}

.base-table {
  width: 100%;
  border-collapse: separate;
  border-spacing: 0;
  font-size: $font-sm;
  table-layout: fixed;
}

.table-th {
  background-color: #f8fafc;
  color: $color-text-secondary;
  font-weight: $font-weight-semibold;
  font-size: $font-xs;
  text-transform: uppercase;
  letter-spacing: 0.03em;
  padding: $spacing-3 $spacing-4;
  white-space: nowrap;
  border: none;
}

.table-td {
  padding: $spacing-3 $spacing-4;
  border-bottom: 1px solid $color-border-light;
  color: $color-text-main;
  vertical-align: middle;
  word-break: break-word;
}

.table-row {
  transition: background-color $transition-fast;

  &:hover {
    background-color: #f8fafc;
  }

  &.is-clickable {
    cursor: pointer;
  }

  &:last-child .table-td {
    border-bottom: none;
  }
}

.table-empty {
  padding: $spacing-10 $spacing-4;
  text-align: center;
}

.empty-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: $spacing-2;
  color: $color-text-muted;
  font-size: $font-sm;
}

.table-loading-overlay {
  position: absolute;
  inset: 0;
  background: rgba(255, 255, 255, 0.7);
  backdrop-filter: blur(1px);
  z-index: 20;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: $spacing-3;
  color: $color-primary;
  font-size: $font-sm;
  font-weight: $font-weight-medium;
}

.spinner {
  width: 28px;
  height: 28px;
  border: 3px solid $color-primary-light;
  border-top-color: $color-primary;
  border-radius: 50%;
  animation: spin 0.8s linear infinite;
}

@keyframes spin {
  to { transform: rotate(360deg); }
}
</style>
