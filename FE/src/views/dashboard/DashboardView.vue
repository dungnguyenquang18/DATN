<template>
  <div class="dashboard-view">
    <!-- Header Section -->
    <div class="view-header">
      <div class="header-titles">
        <h2 class="view-title">Bảng Giám Sát Cảnh Báo Chu Kỳ</h2>
        <p class="view-desc">
          Chu kỳ suy luận tự động định kỳ 5 phút/lần dựa trên cửa sổ log 15 phút (Mô hình ART & LightGBM)
        </p>
      </div>

      <div class="header-actions">
        <BaseCombobox
          v-model="alertsStore.selectedRunId"
          :options="cycleOptions"
          label=""
          searchable
          search-placeholder="Gõ giờ hoặc từ khóa để tìm chu kỳ..."
          style="min-width: 340px;"
          @update:model-value="onCycleChange"
        />

        <BaseButton variant="secondary" size="md" :loading="alertsStore.loading" @click="refreshData">
          <template #icon>
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <path d="M21.5 2v6h-6M21.34 15.57a10 10 0 1 1-.57-8.38l5.67-5.67"></path>
            </svg>
          </template>
          Làm mới
        </BaseButton>

        <BaseTooltip content="Chạy tay một chu kỳ suy luận mới" placement="bottom">
          <BaseButton variant="outline" size="md" :loading="triggeringInference" @click="handleManualRun">
            <template #icon>
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <polygon points="5 3 19 12 5 21 5 3"></polygon>
              </svg>
            </template>
            Chạy chu kỳ
          </BaseButton>
        </BaseTooltip>
      </div>
    </div>

    <!-- Action Notice (Thông báo kết quả Chạy chu kỳ / thao tác) -->
    <BaseAlert
      v-if="actionNotice"
      :variant="actionNotice.variant"
      class="mb-4"
      :title="actionNotice.title"
      closable
      @close="actionNotice = null"
    >
      {{ actionNotice.message }}
    </BaseAlert>

    <!-- Cycle Warning Alert (nếu chu kỳ được chọn bị lỗi) -->
    <BaseAlert
      v-if="selectedRunInfo?.status === 'Failed'"
      variant="danger"
      class="mb-4"
      title="Cảnh báo: Chu kỳ này gặp sự cố suy luận!"
    >
      {{ selectedRunInfo?.error || 'Lỗi trong quá trình chạy chu kỳ suy luận.' }}
    </BaseAlert>

    <!-- Stat KPI Cards -->
    <div class="stats-grid">
      <BaseStatCard
        title="Thiết bị có nguy cơ sự cố"
        :value="selectedRunInfo?.alertCount ?? alertsStore.highRiskAlertsCount"
        unit="thiết bị"
        description="Vượt ngưỡng chính sách cảnh báo"
        :status="(selectedRunInfo?.alertCount ?? alertsStore.highRiskAlertsCount) > 0 ? 'danger' : 'success'"
      >
        <template #icon>
          <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <path d="m21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3Z"></path>
            <line x1="12" y1="9" x2="12" y2="13"></line>
            <line x1="12" y1="17" x2="12.01" y2="17"></line>
          </svg>
        </template>
      </BaseStatCard>

      <BaseStatCard
        title="Chu kỳ hoàn thành mới nhất"
        :value="latestRunTime"
        unit="giờ VN"
        :description="`Mô hình: ${selectedRunInfo?.modelVersionName || 'ART'}`"
        status="info"
      >
        <template #icon>
          <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <circle cx="12" cy="12" r="10"></circle>
            <polyline points="12 6 12 12 16 14"></polyline>
          </svg>
        </template>
      </BaseStatCard>

      <BaseStatCard
        title="Chính sách cảnh báo"
        :value="policyDisplayValue"
        unit=""
        :description="policyDisplayDesc"
        status="normal"
      >
        <template #icon>
          <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <circle cx="12" cy="12" r="3"></circle>
            <path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 0 1 0 2.83 2 2 0 0 1-2.83 0l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-2 2 2 2 0 0 1-2-2v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 0 1-2.83 0 2 2 0 0 1 0-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1-2-2 2 2 0 0 1 2-2h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 0 1 0-2.83 2 2 0 0 1 2.83 0l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 2-2 2 2 0 0 1 2 2v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 0 1 2.83 0 2 2 0 0 1 0 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 0 1 2 2 2 2 0 0 1-2 2h-.09a1.65 1.65 0 0 0-1.51 1z"></path>
          </svg>
        </template>
      </BaseStatCard>

      <BaseStatCard
        title="Tổng thiết bị đã dự báo"
        :value="selectedRunInfo?.predictionCount ?? alertsStore.alerts.length"
        unit="thiết bị"
        :description="`Thời gian cửa sổ: 15 phút`"
        status="success"
      >
        <template #icon>
          <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <polyline points="4 7 4 4 20 4 20 7"></polyline>
            <line x1="9" y1="20" x2="15" y2="20"></line>
            <line x1="12" y1="4" x2="12" y2="20"></line>
          </svg>
        </template>
      </BaseStatCard>
    </div>

    <!-- Alert List Table Card -->
    <BaseCard
      title="Danh Sách Thiết Bị Cảnh Báo Sự Cố"
      :subtitle="`Sắp xếp theo xác suất kết hợp (P_combined) giảm dần • Cửa sổ: ${windowRangeText}`"
    >
      <template #actions>
        <div class="filter-actions">
          <label class="toggle-filter">
            <input type="checkbox" v-model="alertsStore.onlyAlerts" @change="onToggleOnlyAlerts" />
            <span>Chỉ thiết bị cảnh báo</span>
          </label>

          <BaseInput
            v-model="alertsStore.search"
            placeholder="Tìm theo hostname hoặc IP..."
            style="width: 260px;"
            @update:model-value="onSearchChange"
          >
            <template #prefix>
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <circle cx="11" cy="11" r="8"></circle>
                <line x1="21" y1="21" x2="16.65" y2="16.65"></line>
              </svg>
            </template>
          </BaseInput>
        </div>
      </template>

      <!-- Alerts Table -->
      <BaseTable
        :columns="tableColumns"
        :data="alertsStore.alerts"
        :loading="alertsStore.loading"
        empty-text="Không có thiết bị có nguy cơ sự cố trong chu kỳ này"
      >
        <!-- Custom Columns -->
        <template #device="{ row }">
          <div class="device-cell">
            <span class="device-name">{{ row.hostname }}</span>
            <span class="device-ip">{{ row.ip }}</span>
          </div>
        </template>

        <template #pCombined="{ row }">
          <RiskBadge
            :probability="row.pCombined"
            :threshold="alertsStore.policyThreshold"
            :is-alert="row.isAlert"
            :show-label="true"
          />
        </template>

        <template #pArt="{ row }">
          <span class="prob-sub">{{ (row.pArt * 100).toFixed(1) }}%</span>
        </template>

        <template #pLgbm="{ row }">
          <span class="prob-sub">{{ row.pLgbm !== null && row.pLgbm !== undefined ? `${(row.pLgbm * 100).toFixed(1)}%` : '-' }}</span>
        </template>

        <template #isAlert="{ row }">
          <BaseBadge v-if="row.isAlert" variant="danger" dot pulse>
            Cảnh báo
          </BaseBadge>
          <BaseBadge v-else variant="success" dot>
            Bình thường
          </BaseBadge>
        </template>

        <template #actions="{ row }">
          <BaseButton
            variant="primary"
            size="sm"
            @click="viewRca(row.predictionId)"
          >
            Chi tiết nguyên nhân
          </BaseButton>
        </template>
      </BaseTable>
    </BaseCard>
  </div>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import { useRouter } from 'vue-router'
import { useAlertsStore } from '@/stores/alerts'
import { monitoringService } from '@/services/monitoringService'
import { formatDateTimeVN, formatWindowRange } from '@/utils/date'
import BaseCard from '@/components/base/BaseCard.vue'
import BaseTable from '@/components/base/BaseTable.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseBadge from '@/components/base/BaseBadge.vue'
import BaseInput from '@/components/base/BaseInput.vue'
import BaseSelect from '@/components/base/BaseSelect.vue'
import BaseCombobox from '@/components/base/BaseCombobox.vue'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseStatCard from '@/components/base/BaseStatCard.vue'
import BaseTooltip from '@/components/base/BaseTooltip.vue'
import RiskBadge from '@/components/common/RiskBadge.vue'

const router = useRouter()
const alertsStore = useAlertsStore()
const triggeringInference = ref(false)
const actionNotice = ref(null)

const tableColumns = [
  { key: 'device', label: 'Thiết bị & Địa chỉ IP', width: '240px' },
  { key: 'pCombined', label: 'Xác suất kết hợp (P)', width: '180px' },
  { key: 'pArt', label: 'P(ART)', width: '120px' },
  { key: 'pLgbm', label: 'P(LightGBM)', width: '120px' },
  { key: 'isAlert', label: 'Trạng thái', width: '140px' },
  { key: 'actions', label: 'Thao tác', width: '180px', align: 'center' }
]

const cycleOptions = computed(() => {
  return alertsStore.runs.map(r => {
    const timeLabel = formatWindowRange(r.windowStartUtc, r.windowEndUtc)
    const statusLabel = r.status === 'Failed' ? ' [LỖI]' : (r.status === 'Running' ? ' [ĐANG CHẠY]' : '')
    return {
      value: r.id,
      label: `${timeLabel}${statusLabel} (${r.alertCount} cảnh báo)`
    }
  })
})

const selectedRunInfo = computed(() => {
  return alertsStore.currentRun || alertsStore.runs.find(r => r.id === alertsStore.selectedRunId) || alertsStore.latestRun
})

const latestRunTime = computed(() => {
  if (!selectedRunInfo.value?.windowEndUtc) return '-'
  return formatDateTimeVN(selectedRunInfo.value.windowEndUtc, 'time-hm')
})

const windowRangeText = computed(() => {
  if (!selectedRunInfo.value) return 'Đang cập nhật'
  return formatWindowRange(selectedRunInfo.value.windowStartUtc, selectedRunInfo.value.windowEndUtc)
})

const policyDisplayValue = computed(() => {
  if (!alertsStore.policy) return '65%'
  if (alertsStore.policy.mode === 'Threshold') {
    return `${(alertsStore.policy.value * 100).toFixed(0)}%`
  }
  return `Top ${alertsStore.policy.value}`
})

const policyDisplayDesc = computed(() => {
  if (!alertsStore.policy) return 'Ngưỡng xác suất kết hợp'
  return alertsStore.policy.mode === 'Threshold' ? 'Ngưỡng xác suất cố định' : 'Số thiết bị xác suất cao nhất'
})

let searchDebounce = null
const onSearchChange = () => {
  clearTimeout(searchDebounce)
  searchDebounce = setTimeout(() => {
    alertsStore.fetchAlerts(alertsStore.selectedRunId)
  }, 300)
}

const onToggleOnlyAlerts = () => {
  alertsStore.fetchAlerts(alertsStore.selectedRunId)
}

const onCycleChange = async (newRunId) => {
  await alertsStore.selectRun(newRunId)
}

const refreshData = async () => {
  await Promise.all([
    alertsStore.fetchPolicy(),
    alertsStore.fetchRuns()
  ])
  await alertsStore.fetchAlerts(alertsStore.selectedRunId)
}

const handleManualRun = async () => {
  triggeringInference.value = true
  actionNotice.value = null
  try {
    const res = await monitoringService.runManualInference()

    // Cập nhật lại danh sách chu kỳ và ép chọn chu kỳ mới nhất
    await alertsStore.fetchRuns(true)
    if (res?.runId) {
      await alertsStore.selectRun(res.runId)
    } else if (alertsStore.latestRun?.id) {
      await alertsStore.selectRun(alertsStore.latestRun.id)
    } else {
      await alertsStore.fetchAlerts(alertsStore.selectedRunId)
    }
    await alertsStore.fetchPolicy()

    const predictedCount = res?.predicted ?? res?.predictionCount ?? 0
    const alertCount = res?.alerts ?? res?.alertCount ?? 0

    if (res?.skipped) {
      const windowTimeStr = res.windowEndUtc || alertsStore.latestRun?.windowEndUtc
      actionNotice.value = {
        variant: 'info',
        title: 'Chu kỳ đã hoàn thành trước đó',
        message: `Chu kỳ gần nhất kết thúc lúc ${windowTimeStr ? formatDateTimeVN(windowTimeStr, 'time-hm') : 'gần đây'} đã được thực hiện xong (${predictedCount} thiết bị được dự báo, ${alertCount} cảnh báo). Hệ thống đã tự động chọn và nạp kết quả của chu kỳ này. Bạn có thể đợi đến mốc 5 phút tiếp theo để chạy chu kỳ mới.`
      }
    } else {
      actionNotice.value = {
        variant: 'success',
        title: 'Chạy chu kỳ thành công',
        message: `Đã hoàn thành chu kỳ suy luận mới (${predictedCount} thiết bị được dự báo, ${alertCount} cảnh báo). Dropdown và bảng danh sách đã tự động cập nhật kết quả vừa suy luận.`
      }
    }
  } catch (err) {
    actionNotice.value = {
      variant: 'danger',
      title: 'Lỗi kích hoạt chu kỳ',
      message: err.message || 'Không thể kích hoạt chu kỳ suy luận: Lỗi server'
    }
  } finally {
    triggeringInference.value = false
  }
}

const viewRca = (predictionId) => {
  router.push({ name: 'RcaDetail', params: { id: predictionId } })
}

onMounted(async () => {
  alertsStore.initSignalRListener()
  await refreshData()
})
</script>

<style lang="scss" scoped>
.dashboard-view {
  display: flex;
  flex-direction: column;
  gap: $spacing-6;
}

.view-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: $spacing-4;
  flex-wrap: wrap;
}

.header-titles {
  display: flex;
  flex-direction: column;
  gap: 4px;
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

.header-actions {
  display: flex;
  align-items: center;
  gap: $spacing-3;
  flex-wrap: wrap;
}

.stats-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(240px, 1fr));
  gap: $spacing-4;
}

.filter-actions {
  display: flex;
  align-items: center;
  gap: $spacing-4;
  flex-wrap: wrap;
}

.toggle-filter {
  display: flex;
  align-items: center;
  gap: $spacing-2;
  font-size: $font-sm;
  color: $color-text-secondary;
  cursor: pointer;
  user-select: none;

  input {
    cursor: pointer;
  }
}

.device-cell {
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.device-name {
  font-weight: $font-weight-semibold;
  color: $color-text-main;
}

.device-ip {
  font-size: $font-xs;
  color: $color-text-muted;
  font-family: $font-mono;
}

.prob-sub {
  font-family: $font-mono;
  font-size: $font-xs;
  color: $color-text-secondary;
}

.mb-4 {
  margin-bottom: $spacing-4;
}
</style>
