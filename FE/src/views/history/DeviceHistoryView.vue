<template>
  <div class="history-view">
    <div class="view-header">
      <div class="header-titles">
        <h2 class="view-title">Tra Cứu Lịch Sử Dự Báo Thiết Bị</h2>
        <p class="view-desc">
          Theo dõi diễn biến xác suất sự cố của thiết bị mạng qua các chu kỳ suy luận 5 phút
        </p>
      </div>
    </div>

    <!-- Filter Card -->
    <BaseCard title="Bộ Lọc Tra Cứu" subtitle="Chọn thiết bị mạng và khoảng thời gian giám sát">
      <div class="filter-grid">
        <BaseCombobox
          v-model="selectedDeviceId"
          :options="deviceOptions"
          label="Chọn thiết bị cần tra cứu"
          placeholder="Tìm theo hostname hoặc IP..."
          :searchable="true"
          required
          @update:model-value="onDeviceChange"
        />

        <BaseDatePicker
          v-model="fromDate"
          label="Từ thời điểm (giờ VN)"
          placeholder="Chọn ngày & giờ bắt đầu"
          :enable-time="true"
          :error="fromDateError"
          @update:model-value="onDateChange"
        />

        <BaseDatePicker
          v-model="toDate"
          label="Đến thời điểm (giờ VN)"
          placeholder="Chọn ngày & giờ kết thúc"
          :enable-time="true"
          :error="toDateError"
          @update:model-value="onDateChange"
        />

        <div class="filter-btn-wrap">
          <BaseButton variant="primary" :loading="loading" @click="handleSearch">
            <template #icon>
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <circle cx="11" cy="11" r="8"></circle>
                <line x1="21" y1="21" x2="16.65" y2="16.65"></line>
              </svg>
            </template>
            Tra cứu
          </BaseButton>
        </div>
      </div>
    </BaseCard>

    <!-- Device Summary Card (2.2b) -->
    <BaseCard v-if="deviceSummary" title="Tóm Tắt Thiết Bị" subtitle="Chỉ số hoạt động và đánh giá gần nhất">
      <div class="summary-grid">
        <div class="summary-item">
          <span class="lbl">Hostname</span>
          <span class="val font-bold">{{ deviceSummary.hostname }}</span>
        </div>
        <div class="summary-item">
          <span class="lbl">Địa chỉ IP</span>
          <span class="val font-mono">{{ deviceSummary.ip }}</span>
        </div>
        <div class="summary-item">
          <span class="lbl">Trạng thái giám sát</span>
          <span class="val" :class="deviceSummary.isMonitored ? 'text-success' : 'text-muted'">
            {{ deviceSummary.isMonitored ? 'Đang giám sát' : 'Tạm dừng' }}
          </span>
        </div>
        <div class="summary-item">
          <span class="lbl">Số cảnh báo (24h qua)</span>
          <span class="val font-mono font-bold" :class="deviceSummary.alertsLast24h > 0 ? 'text-danger' : 'text-success'">
            {{ deviceSummary.alertsLast24h }} lần
          </span>
        </div>
        <div class="summary-item" v-if="deviceSummary.lastPrediction">
          <span class="lbl">Dự báo gần nhất</span>
          <span class="val font-mono">
            {{ (deviceSummary.lastPrediction.pCombined * 100).toFixed(1) }}% ({{ formatDateTimeVN(deviceSummary.lastPrediction.windowEndUtc, 'compact') }})
          </span>
        </div>
        <div class="summary-item" v-if="deviceSummary.lastQuality">
          <span class="lbl">Chất lượng log gần nhất</span>
          <span class="val font-mono">
            {{ deviceSummary.lastQuality.logCount }} log (UNK: {{ (deviceSummary.lastQuality.unkRate * 100).toFixed(1) }}%)
          </span>
        </div>
      </div>
    </BaseCard>

    <!-- Visual Chart Card -->
    <BaseCard
      title="Biểu Đồ Diễn Biến Xác Suất Sự Cố"
      subtitle="Nhấp vào một điểm cảnh báo trên biểu đồ để chuyển sang xem chi tiết nguyên nhân (RCA)"
    >
      <div v-if="chartTimestamps.length > 0" class="chart-wrapper">
        <LineChart
          :labels="chartTimestamps"
          :series="chartSeries"
          :threshold="policyThreshold"
          @point-click="handlePointClick"
        />
      </div>
      <div v-else class="chart-empty">
        <p>{{ loading ? 'Đang tải dữ liệu...' : 'Không có dữ liệu dự báo cho thiết bị trong khoảng thời gian đã chọn' }}</p>
      </div>
    </BaseCard>

    <!-- Historical Runs Table -->
    <BaseCard title="Danh Sách Các Chu Kỳ Dự Báo Của Thiết Bị" subtitle="Chi tiết xác suất từng chu kỳ (mới nhất trước)">
      <BaseTable
        :columns="historyColumns"
        :data="historicalRecords"
        :loading="loading"
        empty-text="Không có dữ liệu dự báo cho thiết bị trong khoảng thời gian đã chọn"
      >
        <template #windowEndUtc="{ row }">
          <span class="font-mono">{{ formatDateTimeVN(row.windowEndUtc, 'full') }}</span>
        </template>

        <template #isAlert="{ row }">
          <BaseBadge v-if="row.isAlert" variant="danger" dot pulse>
            Vượt ngưỡng cảnh báo
          </BaseBadge>
          <BaseBadge v-else variant="success" dot>
            Bình thường
          </BaseBadge>
        </template>

        <template #pCombined="{ row }">
          <span class="font-mono font-bold" :class="row.isAlert ? 'text-danger' : 'text-success'">
            {{ (row.pCombined * 100).toFixed(1) }}%
          </span>
        </template>

        <template #pArt="{ row }">
          <span class="font-mono">{{ (row.pArt * 100).toFixed(1) }}%</span>
        </template>

        <template #pLgbm="{ row }">
          <span class="font-mono">{{ row.pLgbm !== null && row.pLgbm !== undefined ? `${(row.pLgbm * 100).toFixed(1)}%` : '-' }}</span>
        </template>

        <template #actions="{ row }">
          <BaseButton
            v-if="row.predictionId"
            variant="outline"
            size="sm"
            @click="viewRca(row.predictionId)"
          >
            Xem RCA
          </BaseButton>
          <span v-else class="text-muted text-xs">-</span>
        </template>
      </BaseTable>
    </BaseCard>
  </div>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import { useRouter, useRoute } from 'vue-router'
import { deviceService } from '@/services/deviceService'
import { monitoringService } from '@/services/monitoringService'
import { alertPolicyService } from '@/services/alertPolicyService'
import { formatDateTimeVN, toUtcIsoString } from '@/utils/date'
import BaseCard from '@/components/base/BaseCard.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCombobox from '@/components/base/BaseCombobox.vue'
import BaseDatePicker from '@/components/base/BaseDatePicker.vue'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseTable from '@/components/base/BaseTable.vue'
import BaseBadge from '@/components/base/BaseBadge.vue'
import LineChart from '@/components/common/LineChart.vue'

const router = useRouter()
const route = useRoute()

const devices = ref([])
const selectedDeviceId = ref('')
const fromDate = ref('')
const toDate = ref('')
const fromDateError = ref('')
const toDateError = ref('')
const loading = ref(false)
const deviceSummary = ref(null)
const historicalRecords = ref([])
const policy = ref(null)

const policyThreshold = computed(() => {
  if (policy.value?.mode === 'Threshold') {
    return policy.value.value
  }
  return null
})

const onDateChange = () => {
  fromDateError.value = ''
  toDateError.value = ''
}

const deviceOptions = computed(() => {
  return devices.value.map(d => ({
    value: d.id,
    label: `${d.hostname} (${d.ip})`,
    sublabel: d.isMonitored ? 'Đang giám sát' : 'Tạm dừng'
  }))
})

const chartTimestamps = computed(() => {
  // Đảo ngược để vẽ biểu đồ theo chiều thời gian từ cũ -> mới
  return [...historicalRecords.value].reverse().map(r => formatDateTimeVN(r.windowEndUtc, 'compact'))
})

const chartSeries = computed(() => {
  if (historicalRecords.value.length === 0) return []
  const reversed = [...historicalRecords.value].reverse()
  return [
    {
      name: 'Xác suất kết hợp (P_combined)',
      color: '#ef4444',
      data: reversed.map(r => r.pCombined),
      alerts: reversed.map(r => r.isAlert),
      highlightThreshold: true,
      strokeWidth: 3
    },
    {
      name: 'P_ART (Log Anomaly)',
      color: '#2563eb',
      data: reversed.map(r => r.pArt)
    }
  ]
})

const historyColumns = [
  { key: 'windowEndUtc', label: 'Thời điểm kết thúc cửa sổ', width: '200px' },
  { key: 'isAlert', label: 'Trạng thái đánh giá', width: '180px' },
  { key: 'pCombined', label: 'P(Kết hợp)', width: '130px' },
  { key: 'pArt', label: 'P(ART)', width: '110px' },
  { key: 'pLgbm', label: 'P(LightGBM)', width: '120px' },
  { key: 'actions', label: 'Phân tích nguyên nhân', width: '150px', align: 'center' }
]

const loadDevices = async () => {
  try {
    const res = await deviceService.getDevices({ pageSize: 100 })
    devices.value = res?.items || []

    const queryDeviceId = route.query.deviceId
    if (queryDeviceId && devices.value.some(d => d.id === queryDeviceId)) {
      selectedDeviceId.value = queryDeviceId
    } else if (devices.value.length > 0) {
      selectedDeviceId.value = devices.value[0].id
    }

    if (selectedDeviceId.value) {
      await handleSearch()
    }
  } catch (err) {
    console.error('Lỗi nạp danh sách thiết bị:', err)
  }
}

const onDeviceChange = async () => {
  await handleSearch()
}

const handleSearch = async () => {
  if (!selectedDeviceId.value) return
  fromDateError.value = ''
  toDateError.value = ''

  if (fromDate.value && toDate.value && new Date(fromDate.value) > new Date(toDate.value)) {
    const errorMsg = 'Khoảng thời gian không hợp lệ, vui lòng chọn thời điểm bắt đầu trước thời điểm kết thúc.'
    fromDateError.value = errorMsg
    toDateError.value = errorMsg
    return
  }

  loading.value = true
  try {
    const fromUtc = fromDate.value ? toUtcIsoString(fromDate.value) : undefined
    const toUtc = toDate.value ? toUtcIsoString(toDate.value) : undefined

    const [summaryRes, predsRes] = await Promise.all([
      monitoringService.getDeviceSummary(selectedDeviceId.value),
      monitoringService.getDevicePredictions(selectedDeviceId.value, {
        from: fromUtc,
        to: toUtc,
        pageIndex: 1,
        pageSize: 50
      })
    ])

    deviceSummary.value = summaryRes
    historicalRecords.value = predsRes?.items || []
  } catch (err) {
    console.error('Lỗi tra cứu lịch sử:', err)
  } finally {
    loading.value = false
  }
}

const handlePointClick = (point) => {
  const idx = typeof point === 'object' && point !== null ? point.index : point
  const reversed = [...historicalRecords.value].reverse()
  const record = reversed[idx]
  if (record && record.predictionId) {
    viewRca(record.predictionId)
  }
}

const viewRca = (predictionId) => {
  router.push({ name: 'RcaDetail', params: { id: predictionId } })
}

onMounted(async () => {
  try {
    policy.value = await alertPolicyService.getPolicy()
  } catch (e) {
    console.warn('Could not load alert policy:', e)
  }
  loadDevices()
})
</script>

<style lang="scss" scoped>
.history-view {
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

.filter-grid {
  display: grid;
  grid-template-columns: 2fr 1.5fr 1.5fr auto;
  gap: $spacing-4;
  align-items: flex-end;

  @media (max-width: 900px) {
    grid-template-columns: 1fr;
  }
}

.filter-btn-wrap {
  padding-bottom: 2px;
}

.summary-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(200px, 1fr));
  gap: $spacing-4;
}

.summary-item {
  display: flex;
  flex-direction: column;
  gap: 4px;

  .lbl {
    font-size: $font-xs;
    color: $color-text-muted;
    text-transform: uppercase;
  }

  .val {
    font-size: $font-sm;
    color: $color-text-main;
  }
}

.chart-wrapper {
  padding: $spacing-4 0;
}

.chart-empty {
  padding: 48px 0;
  text-align: center;
  color: $color-text-muted;
  font-size: $font-sm;
}

.mt-3 {
  margin-top: $spacing-3;
}
</style>
