<template>
  <div class="quality-view">
    <div class="view-header">
      <div class="header-titles">
        <h2 class="view-title">Giám Sát Chất Lượng Dữ Liệu Đầu Vào</h2>
        <p class="view-desc">
          Theo dõi tổng lượng log, tỉ lệ mã chưa biết [UNK] và chỉ số trôi phân phối PSI theo chu kỳ suy luận
        </p>
      </div>

      <div class="header-actions">
        <BaseButton variant="secondary" size="md" :loading="loading" @click="fetchData">
          <template #icon>
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <path d="M21.5 2v6h-6M21.34 15.57a10 10 0 1 1-.57-8.38l5.67-5.67"></path>
            </svg>
          </template>
          Làm mới
        </BaseButton>
      </div>
    </div>

    <!-- Data Drift Alert (khi PSI > 0.25 hoặc UNK > 5% theo UC05) -->
    <BaseAlert
      v-if="latestQuality && ((latestQuality.psi !== null && latestQuality.psi >= 0.25) || latestQuality.unkRate > 0.05)"
      variant="warning"
      title="Cảnh báo Trôi Phân Phối Dữ Liệu"
    >
      Phân phối mã khái niệm log đã trôi đáng kể so với dữ liệu huấn luyện, cần xem xét cập nhật từ điển và huấn luyện lại mô hình (Tỉ lệ UNK: {{ (latestQuality.unkRate * 100).toFixed(1) }}%<span v-if="latestQuality.psi !== null">, PSI: {{ latestQuality.psi.toFixed(3) }}</span>).
    </BaseAlert>

    <!-- KPI Summary Cards: 4 Thẻ KPI chuẩn theo TC_QUAL_01 -->
    <div class="stats-grid">
      <!-- 1. Tổng log thu thập -->
      <BaseStatCard
        title="Tổng log thu thập (Chu kỳ gần nhất)"
        :value="latestQuality?.totalLogs?.toLocaleString() || '0'"
        unit="dòng log"
        description="Toàn bộ thiết bị đang giám sát"
        status="info"
      >
        <template #icon>
          <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <polyline points="4 7 4 4 20 4 20 7"></polyline>
            <line x1="9" y1="20" x2="15" y2="20"></line>
            <line x1="12" y1="4" x2="12" y2="20"></line>
          </svg>
        </template>
      </BaseStatCard>

      <!-- 2. Tỉ lệ mã chưa biết [UNK] -->
      <BaseStatCard
        title="Tỉ lệ mã chưa biết [UNK]"
        :value="latestQuality ? `${(latestQuality.unkRate * 100).toFixed(2)}%` : '-'"
        unit=""
        description="Mẫu log chưa xuất hiện trong từ điển"
        :status="latestQuality?.unkRate > 0.05 ? 'warning' : 'success'"
      >
        <template #icon>
          <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <path d="m21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3Z"></path>
            <line x1="12" y1="9" x2="12" y2="13"></line>
            <line x1="12" y1="17" x2="12.01" y2="17"></line>
          </svg>
        </template>
      </BaseStatCard>

      <!-- 3. Chỉ số trôi phân phối (PSI) -->
      <BaseStatCard
        title="Chỉ số trôi phân phối (PSI)"
        :value="latestQuality?.psi !== null && latestQuality?.psi !== undefined ? latestQuality.psi.toFixed(3) : 'Chưa có'"
        unit=""
        :description="latestQuality?.psi !== null && latestQuality?.psi !== undefined ? 'Mức độ trôi phân phối so với mẫu tham chiếu' : 'Cần file phân phối tham chiếu để kích hoạt'"
        :status="latestQuality?.psi !== null && latestQuality?.psi !== undefined ? (latestQuality.psi >= 0.25 ? 'danger' : 'success') : 'normal'"
      >
        <template #icon>
          <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <path d="M3 3v18h18"></path>
            <path d="m19 9-5 5-4-4-3 3"></path>
          </svg>
        </template>
      </BaseStatCard>

      <!-- 4. Trạng thái giám sát -->
      <BaseStatCard
        title="Trạng thái giám sát"
        :value="monitoringStatus.text"
        unit=""
        :description="monitoringStatus.desc"
        :status="monitoringStatus.status"
      >
        <template #icon>
          <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"></path>
          </svg>
        </template>
      </BaseStatCard>
    </div>

    <!-- Biểu đồ Diễn Biến Chỉ Số Ổn Định Quần Thể (PSI) & Tỷ Lệ [UNK] theo TC_QUAL_01 -->
    <BaseCard
      title="Diễn Biến Chỉ Số Ổn Định Quần Thể (PSI) & Tỷ Lệ [UNK]"
      subtitle="Theo dõi biến thiên phân phối log và tỷ lệ mẫu chưa biết qua các chu kỳ suy luận"
    >
      <LineChart
        v-if="qualityHistory && qualityHistory.length > 0"
        :labels="chartLabels"
        :series="chartSeries"
        :threshold="0.25"
        :format-y="(val) => val.toFixed(2)"
        :height="260"
      />
      <div v-else class="chart-empty">
        <p class="text-muted text-sm">Chưa có đủ dữ liệu chu kỳ để vẽ biểu đồ trôi phân phối</p>
      </div>
    </BaseCard>

    <!-- Bảng Lịch Sử Chất Lượng Dữ Liệu Các Chu Kỳ Suy Luận theo TC_QUAL_01 -->
    <BaseCard
      title="Lịch Sử Chất Lượng Dữ Liệu Các Chu Kỳ Suy Luận"
      subtitle="Chi tiết tổng log, tỷ lệ UNK và chỉ số PSI từng chu kỳ (mới nhất trước)"
    >
      <BaseTable
        :columns="cycleQualityColumns"
        :data="qualityHistory"
        :loading="loading"
        :max-height="'420px'"
        empty-text="Chưa có dữ liệu chất lượng chu kỳ"
      >
        <template #windowEndUtc="{ row }">
          <span class="font-mono">{{ formatDateTimeVN(row.windowEndUtc, 'full') }}</span>
        </template>

        <template #totalLogs="{ row }">
          <span class="font-mono font-medium">{{ row.totalLogs?.toLocaleString() }} dòng</span>
        </template>

        <template #unkRate="{ row }">
          <span class="font-mono" :class="row.unkRate > 0.05 ? 'text-warning font-bold' : ''">
            {{ (row.unkRate * 100).toFixed(2) }}%
          </span>
        </template>

        <template #psi="{ row }">
          <span class="font-mono" :class="row.psi !== null && row.psi >= 0.25 ? 'text-danger font-bold' : ''">
            {{ row.psi !== null && row.psi !== undefined ? row.psi.toFixed(3) : '-' }}
          </span>
        </template>

        <template #actions="{ row }">
          <BaseButton
            variant="secondary"
            size="sm"
            @click="viewDeviceDetails(row.runId)"
          >
            Chi tiết thiết bị
          </BaseButton>
        </template>
      </BaseTable>
    </BaseCard>

    <!-- Modal Chi Tiết Chất Lượng Thiết Bị Trong Chu Kỳ -->
    <BaseModal
      v-model="modalOpen"
      title="Chất Lượng Dữ Liệu Thiết Bị Trong Chu Kỳ"
      subtitle="Thống kê số lượng log và tỷ lệ UNK của từng thiết bị"
      width="780px"
    >
      <!-- Bộ lọc thiết bị trong Modal (hỗ trợ TC_QUAL_04) -->
      <div class="modal-filter-bar">
        <div class="filter-tabs">
          <button
            type="button"
            :class="['filter-tab', { active: filterMode === 'all' }]"
            @click="filterMode = 'all'"
          >
            Tất cả thiết bị ({{ selectedRunDeviceQualities.length }})
          </button>
          <button
            type="button"
            :class="['filter-tab', { active: filterMode === 'issues' }]"
            @click="filterMode = 'issues'"
          >
            Chỉ thiết bị bất thường ({{ issueDevicesCount }})
          </button>
        </div>
      </div>

      <BaseTable
        :columns="deviceQualityColumns"
        :data="filteredModalDevices"
        :loading="loadingDevices"
        :max-height="'360px'"
        empty-text="Tất cả thiết bị đang giám sát đều có chất lượng dữ liệu ổn định (OK)"
      >
        <template #status="{ row }">
          <BaseBadge v-if="row.status === 'MissingLog'" variant="danger" dot pulse>
            Mất log
          </BaseBadge>
          <BaseBadge v-else-if="row.status === 'HighUnk'" variant="warning" dot>
            UNK cao
          </BaseBadge>
          <BaseBadge v-else variant="success" dot>
            Bình thường
          </BaseBadge>
        </template>

        <template #logCount="{ row }">
          <span class="font-mono font-medium">{{ row.logCount?.toLocaleString() }}</span>
        </template>

        <template #unkRate="{ row }">
          <span class="font-mono">{{ (row.unkRate * 100).toFixed(2) }}%</span>
        </template>
      </BaseTable>

      <template #footer>
        <BaseButton variant="secondary" @click="modalOpen = false">Đóng</BaseButton>
      </template>
    </BaseModal>
  </div>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import { monitoringService } from '@/services/monitoringService'
import { formatDateTimeVN } from '@/utils/date'
import BaseCard from '@/components/base/BaseCard.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseStatCard from '@/components/base/BaseStatCard.vue'
import BaseTable from '@/components/base/BaseTable.vue'
import BaseBadge from '@/components/base/BaseBadge.vue'
import BaseModal from '@/components/base/BaseModal.vue'
import LineChart from '@/components/common/LineChart.vue'

const loading = ref(false)
const qualityHistory = ref([])
const modalOpen = ref(false)
const selectedRunDeviceQualities = ref([])
const loadingDevices = ref(false)
const filterMode = ref('all') // 'all' | 'issues'

const issueDevicesCount = computed(() => {
  return selectedRunDeviceQualities.value.filter(d => d.status !== 'Ok').length
})

const filteredModalDevices = computed(() => {
  if (filterMode.value === 'issues') {
    return selectedRunDeviceQualities.value.filter(d => d.status !== 'Ok')
  }
  return selectedRunDeviceQualities.value
})

const latestQuality = computed(() => {
  return qualityHistory.value[0] || null
})

// Tính toán trạng thái giám sát cho thẻ KPI thứ 4
const monitoringStatus = computed(() => {
  if (!latestQuality.value) {
    return { text: 'Chưa có dữ liệu', desc: 'Đang chờ chu kỳ đầu tiên', status: 'normal' }
  }
  const timeStr = formatDateTimeVN(latestQuality.value.windowEndUtc, 'time-hm')
  if (latestQuality.value.psi !== null && latestQuality.value.psi !== undefined && latestQuality.value.psi >= 0.25) {
    return { text: 'Trôi phân phối', desc: `Chu kỳ ${timeStr} vượt ngưỡng PSI (>= 0.25)`, status: 'danger' }
  }
  if (latestQuality.value.unkRate > 0.05) {
    return { text: 'UNK vượt ngưỡng', desc: `Chu kỳ ${timeStr} có UNK > 5%`, status: 'warning' }
  }
  // Nếu PSI chưa đo (null/undefined): Không được kết luận Ổn định (OK)
  if (latestQuality.value.psi === null || latestQuality.value.psi === undefined) {
    return {
      text: 'Chưa đo PSI',
      desc: `Chu kỳ ${timeStr} chưa tính PSI (UNK: ${(latestQuality.value.unkRate * 100).toFixed(1)}%)`,
      status: 'normal'
    }
  }
  return { text: 'Ổn định (OK)', desc: `Chu kỳ ${timeStr} dữ liệu tốt`, status: 'success' }
})

// Dữ liệu nhãn thời gian cho biểu đồ (từ cũ đến mới)
const chartLabels = computed(() => {
  return [...qualityHistory.value].reverse().map(q => formatDateTimeVN(q.windowEndUtc, 'compact'))
})

// Các chuỗi dữ liệu vẽ biểu đồ: PSI và UNK
const chartSeries = computed(() => {
  if (qualityHistory.value.length === 0) return []
  const reversed = [...qualityHistory.value].reverse()
  return [
    {
      name: 'Chỉ số PSI (Drift)',
      color: '#2563eb',
      data: reversed.map(q => q.psi !== null && q.psi !== undefined ? q.psi : null),
      highlightThreshold: true,
      strokeWidth: 3
    },
    {
      name: 'Tỷ lệ [UNK]',
      color: '#f59e0b',
      data: reversed.map(q => q.unkRate || 0),
      strokeWidth: 2
    }
  ]
})

const cycleQualityColumns = [
  { key: 'windowEndUtc', label: 'Thời điểm chu kỳ', width: '220px' },
  { key: 'totalLogs', label: 'Tổng log thu thập', width: '180px' },
  { key: 'unkRate', label: 'Tỉ lệ [UNK]', width: '150px' },
  { key: 'psi', label: 'Chỉ số PSI', width: '140px' },
  { key: 'actions', label: 'Thao tác', width: '160px', align: 'center' }
]

const deviceQualityColumns = [
  { key: 'hostname', label: 'Tên thiết bị (Hostname)' },
  { key: 'logCount', label: 'Số log', width: '130px' },
  { key: 'unkRate', label: 'Tỉ lệ [UNK]', width: '130px' },
  { key: 'status', label: 'Trạng thái', width: '150px' }
]

const fetchData = async () => {
  loading.value = true
  try {
    const data = await monitoringService.getDataQuality()
    qualityHistory.value = data || []
  } catch (err) {
    console.error('Lỗi nạp chất lượng dữ liệu:', err)
  } finally {
    loading.value = false
  }
}

const viewDeviceDetails = async (runId) => {
  filterMode.value = 'all'
  modalOpen.value = true
  loadingDevices.value = true
  try {
    const devices = await monitoringService.getDeviceQuality(runId)
    selectedRunDeviceQualities.value = devices || []
  } catch (err) {
    alert('Không thể tải chi tiết thiết bị: ' + (err.message || 'Lỗi server'))
  } finally {
    loadingDevices.value = false
  }
}

onMounted(() => {
  fetchData()
})
</script>

<style lang="scss" scoped>
.quality-view {
  display: flex;
  flex-direction: column;
  gap: $spacing-6;
}

.view-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: $spacing-4;
}

.view-title {
  font-size: $font-xl;
  font-weight: $font-weight-bold;
  color: $color-text-main;
}

.view-desc {
  font-size: $font-sm;
  color: $color-text-secondary;
}

.stats-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
  gap: $spacing-4;
}

.chart-empty {
  padding: $spacing-10 $spacing-4;
  text-align: center;
}

.modal-filter-bar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: $spacing-3;
}

.filter-tabs {
  display: inline-flex;
  padding: 3px;
  background-color: $color-bg-subtle;
  border-radius: $radius-md;
  gap: 2px;
}

.filter-tab {
  padding: 5px 14px;
  font-size: $font-xs;
  font-weight: $font-weight-medium;
  color: $color-text-secondary;
  border: none;
  background: transparent;
  border-radius: $radius-sm;
  cursor: pointer;
  transition: all $transition-fast;

  &:hover {
    color: $color-text-main;
  }

  &.active {
    background-color: #ffffff;
    color: $color-primary;
    font-weight: $font-weight-semibold;
    box-shadow: $shadow-xs;
  }
}
</style>
