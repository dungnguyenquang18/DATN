<template>
  <div class="rca-view">
    <!-- Navigation Back & Header -->
    <div class="view-header">
      <div class="header-left">
        <BaseButton variant="ghost" size="sm" @click="goBack">
          <template #icon>
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <line x1="19" y1="12" x2="5" y2="12"></line>
              <polyline points="12 19 5 12 12 5"></polyline>
            </svg>
          </template>
          Quay lại danh sách
        </BaseButton>

        <div class="title-wrap">
          <h2 class="view-title">Phân Tích Nguyên Nhân Sự Cố (Root Cause Analysis - RCA)</h2>
          <span class="sub-badge" v-if="predictionData">Dự báo: {{ predictionId }}</span>
        </div>
      </div>

      <div class="header-right" v-if="predictionData">
        <BaseButton variant="outline" size="md" @click="goToDeviceHistory">
          <template #icon>
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <polyline points="22 12 18 12 15 21 9 3 6 12 2 12"></polyline>
            </svg>
          </template>
          Xem lịch sử dự báo thiết bị
        </BaseButton>
      </div>
    </div>

    <!-- Loading State -->
    <div v-if="loading" class="loading-state">
      <BaseCard>
        <p style="text-align: center; padding: 24px;">Đang tải chi tiết phân tích nguyên nhân...</p>
      </BaseCard>
    </div>

    <!-- Error State -->
    <BaseAlert v-else-if="error" variant="danger" title="Không thể tải chi tiết dự báo">
      {{ error }}
    </BaseAlert>

    <template v-else-if="predictionData">
      <!-- General Overview Info Card -->
      <BaseCard title="Thông Tin Tổng Quan Cảnh Báo" subtitle="Dữ liệu cửa sổ suy luận và đánh giá mô hình">
        <div class="overview-grid">
          <div class="meta-item">
            <span class="meta-label">Tên thiết bị (Hostname)</span>
            <span class="meta-val font-bold">{{ predictionData.hostname }}</span>
          </div>
          <div class="meta-item">
            <span class="meta-label">Địa chỉ IP quản trị</span>
            <span class="meta-val font-mono">{{ predictionData.ip }}</span>
          </div>
          <div class="meta-item">
            <span class="meta-label">Khoảng thời gian cửa sổ</span>
            <span class="meta-val">{{ formatWindowRange(predictionData.run?.windowStartUtc, predictionData.run?.windowEndUtc) }}</span>
          </div>
          <div class="meta-item">
            <span class="meta-label">Phiên bản mô hình</span>
            <span class="meta-val">{{ predictionData.run?.modelVersionName || 'ART-Standard' }}</span>
          </div>
          <div class="meta-item highlight">
            <span class="meta-label">Xác suất kết hợp (P_combined)</span>
            <span class="meta-val text-danger font-mono font-bold font-lg">
              {{ ((predictionData.pCombined || 0) * 100).toFixed(1) }}%
            </span>
          </div>
          <div class="meta-item">
            <span class="meta-label">P(ART) / P(LightGBM)</span>
            <span class="meta-val font-mono">
              {{ ((predictionData.pArt || 0) * 100).toFixed(1) }}% / {{ predictionData.pLgbm !== null && predictionData.pLgbm !== undefined ? `${(predictionData.pLgbm * 100).toFixed(1)}%` : '-' }}
            </span>
          </div>
          <div class="meta-item">
            <span class="meta-label">Trạng thái đánh giá</span>
            <span class="meta-val font-bold" :class="predictionData.isAlert ? 'text-danger' : 'text-success'">
              {{ predictionData.isAlert ? 'CẢNH BÁO NGUY CƠ' : 'BÌNH THƯỜNG' }}
            </span>
          </div>
          <div class="meta-item">
            <span class="meta-label">Thời điểm hoàn thành chu kỳ</span>
            <span class="meta-val font-mono">{{ formatDateTimeVN(predictionData.run?.finishedAtUtc) }}</span>
          </div>
        </div>
      </BaseCard>

      <!-- Chất lượng dữ liệu thiết bị (Khớp UC03) -->
      <BaseCard title="Chất Lượng Dữ Liệu Thiết Bị Trong Chu Kỳ" subtitle="Đánh giá số lượng log và tỷ lệ mã chưa biết [UNK] của thiết bị">
        <div class="overview-grid">
          <div class="meta-item">
            <span class="meta-label">Tổng số log thu thập</span>
            <span class="meta-val font-mono font-bold">{{ deviceQuality?.logCount !== undefined ? `${deviceQuality.logCount.toLocaleString()} dòng` : 'Đang cập nhật' }}</span>
          </div>
          <div class="meta-item">
            <span class="meta-label">Tỉ lệ mã chưa biết [UNK]</span>
            <span class="meta-val font-mono font-bold" :class="(deviceQuality?.unkRate || 0) > 0.05 ? 'text-warning' : 'text-success'">
              {{ deviceQuality?.unkRate !== undefined ? `${(deviceQuality.unkRate * 100).toFixed(2)}%` : '0%' }}
            </span>
          </div>
          <div class="meta-item">
            <span class="meta-label">Trạng thái dữ liệu</span>
            <span class="meta-val font-bold">
              <BaseBadge v-if="deviceQuality?.status === 'MissingLog'" variant="danger" dot pulse>Mất log</BaseBadge>
              <BaseBadge v-else-if="deviceQuality?.status === 'HighUnk' || (deviceQuality?.unkRate || 0) > 0.05" variant="warning" dot>UNK cao</BaseBadge>
              <BaseBadge v-else variant="success" dot>Ổn định (OK)</BaseBadge>
            </span>
          </div>
        </div>
      </BaseCard>

      <!-- RCA Log Pattern Table -->
      <BaseCard
        title="Bảng Xếp Hạng Mẫu Log Nguyên Nhân (RCA Ranking - Ước lượng xấp xỉ)"
        subtitle="Mức độ giảm xác suất khi che mẫu khái niệm (chỉ số c_t). Giá trị được tính toán ước lượng từ mô hình."
      >
        <template #actions>
          <BaseInput
            v-model="patternFilter"
            placeholder="Lọc theo mẫu log hoặc mã khái niệm..."
            style="width: 340px;"
          >
            <template #prefix>
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <circle cx="11" cy="11" r="8"></circle>
                <line x1="21" y1="21" x2="16.65" y2="16.65"></line>
              </svg>
            </template>
          </BaseInput>
        </template>

        <!-- Cảnh báo khi tỷ lệ UNK cao theo UC03 (Luồng thay thế 2.1) -->
        <BaseAlert
          v-if="deviceQuality?.status === 'HighUnk' || (deviceQuality?.unkRate || 0) > 0.05"
          variant="warning"
          title="Lưu ý về chất lượng dữ liệu"
          style="margin-bottom: 16px;"
        >
          Nhiều log chưa có trong từ điển, gợi ý nguyên nhân có thể kém tin cậy.
        </BaseAlert>

        <!-- Trạng thái chưa có gợi ý nguyên nhân theo UC03 (Luồng thay thế 2.2) -->
        <BaseAlert
          v-if="!predictionData.causes || predictionData.causes.length === 0"
          variant="info"
          title="Không ghi nhận mẫu log bất thường"
        >
          Không ghi nhận mẫu log bất thường nổi bật từ ART, vui lòng kiểm tra chỉ số SNMP của thiết bị.
        </BaseAlert>

        <BaseTable
          v-else
          :columns="patternColumns"
          :data="filteredCauses"
          :loading="loading"
          empty-text="Không tìm thấy mẫu log nào khớp với từ khóa lọc"
        >
          <template #rank="{ row }">
            <span class="rank-badge" :class="{ 'top-1': row.rank === 1 }">#{{ row.rank }}</span>
          </template>

          <template #conceptId="{ row }">
            <span class="concept-code font-mono">{{ row.conceptId }}</span>
          </template>

          <template #ct="{ row }">
            <div class="ct-score-bar">
              <span class="ct-val font-mono">{{ row.ct.toFixed(3) }}</span>
              <div class="progress-track">
                <div class="progress-fill" :style="{ width: `${Math.min(100, Math.max(0, row.ct * 100))}%` }"></div>
              </div>
            </div>
          </template>

          <template #occurrences="{ row }">
            <span class="font-mono font-medium">{{ row.occurrences }} lần</span>
          </template>

          <template #template="{ row }">
            <div class="template-content font-mono">
              {{ row.template || 'Chưa có từ điển cho mã khái niệm này' }}
            </div>
          </template>

          <template #actions="{ row }">
            <BaseButton variant="secondary" size="sm" @click="viewSampleLog(row)">
              Chi tiết
            </BaseButton>
          </template>
        </BaseTable>
      </BaseCard>

      <!-- Raw Recent Logs Section -->
      <BaseCard
        title="Nhật Ký Log Gần Nhất Của Thiết Bị"
        subtitle="Dữ liệu đọc trực tiếp từ MongoDB (mới nhất trước)"
      >
        <template #actions>
          <BaseButton variant="outline" size="sm" :loading="loadingLogs" @click="fetchRecentLogs">
            Tải log thiết bị
          </BaseButton>
        </template>

        <div v-if="deviceLogs.length > 0" class="raw-logs-box font-mono">
          <div v-for="(log, idx) in deviceLogs" :key="idx" class="raw-log-line">
            <span class="log-time">{{ formatDateTimeVN(log.tsUtc, 'full') }}</span>
            <span class="log-concept">[Mã: {{ log.conceptId }}]</span>
            <span class="log-tmpl">{{ log.template || '(Chưa có từ điển)' }}</span>
          </div>
        </div>
        <p v-else class="text-muted text-sm" style="text-align: center; padding: 16px;">
          Nhấn "Tải log thiết bị" để xem các dòng log gần đây từ MongoDB.
        </p>
      </BaseCard>
    </template>

    <!-- Modal Xem Log Mẫu Chi Tiết -->
    <BaseModal
      v-model="modalOpen"
      :title="`Chi Tiết Mẫu Log Khái Niệm ${selectedCause?.conceptId}`"
      :subtitle="`Đóng góp c_t: ${selectedCause?.ct?.toFixed(3)} • Số lần xuất hiện: ${selectedCause?.occurrences}`"
      width="650px"
    >
      <div class="log-modal-body" v-if="selectedCause">
        <div class="modal-field">
          <label>Mã khái niệm (Concept ID):</label>
          <p class="font-mono font-bold">{{ selectedCause.conceptId }}</p>
        </div>

        <div class="modal-field">
          <label>Mẫu log chuẩn hóa (Drain3 Template):</label>
          <pre class="code-box">{{ selectedCause.template || 'Chưa có template trong từ điển của mô hình' }}</pre>
        </div>

        <div class="modal-field-row">
          <div>
            <label>Số lần xuất hiện trong cửa sổ:</label>
            <p class="font-mono font-bold">{{ selectedCause.occurrences }} lần / 15 phút</p>
          </div>
          <div>
            <label>Điểm đóng góp ước lượng (c_t):</label>
            <p class="font-mono font-bold text-danger">{{ selectedCause.ct.toFixed(4) }}</p>
          </div>
        </div>
      </div>

      <template #footer>
        <BaseButton variant="secondary" @click="modalOpen = false">Đóng</BaseButton>
      </template>
    </BaseModal>
  </div>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { monitoringService } from '@/services/monitoringService'
import { formatDateTimeVN, formatWindowRange } from '@/utils/date'
import BaseCard from '@/components/base/BaseCard.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseInput from '@/components/base/BaseInput.vue'
import BaseTable from '@/components/base/BaseTable.vue'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseModal from '@/components/base/BaseModal.vue'
import BaseBadge from '@/components/base/BaseBadge.vue'

const route = useRoute()
const router = useRouter()

const predictionId = ref(route.params.id)
const predictionData = ref(null)
const deviceQuality = ref(null)
const loading = ref(false)
const error = ref('')
const patternFilter = ref('')
const modalOpen = ref(false)
const selectedCause = ref(null)
const deviceLogs = ref([])
const loadingLogs = ref(false)

const patternColumns = [
  { key: 'rank', label: 'Thứ hạng', width: '90px', align: 'center' },
  { key: 'conceptId', label: 'Mã khái niệm', width: '130px' },
  { key: 'ct', label: 'Đóng góp ước lượng (c_t)', width: '220px' },
  { key: 'occurrences', label: 'Tần suất', width: '120px' },
  { key: 'template', label: 'Mẫu log chuẩn hóa (Template)' },
  { key: 'actions', label: 'Thao tác', width: '110px', align: 'center' }
]

const filteredCauses = computed(() => {
  if (!predictionData.value?.causes) return []
  if (!patternFilter.value) return predictionData.value.causes
  const q = patternFilter.value.toLowerCase()
  return predictionData.value.causes.filter(c =>
    String(c.conceptId).includes(q) ||
    (c.template && c.template.toLowerCase().includes(q))
  )
})

const fetchPredictionDetail = async () => {
  loading.value = true
  error.value = ''
  try {
    predictionData.value = await monitoringService.getPrediction(predictionId.value)
    const targetRunId = predictionData.value?.run?.id
    const targetDeviceId = predictionData.value?.deviceId

    if (targetRunId && targetDeviceId) {
      try {
        // Lấy đúng chất lượng dữ liệu của thiết bị trong chu kỳ suy luận này
        const qualityList = await monitoringService.getDeviceQuality(targetRunId)
        const matched = qualityList?.find(q => q.deviceId === targetDeviceId)
        if (matched) {
          deviceQuality.value = matched
        } else {
          // Fallback nếu chu kỳ chưa lưu bảng device-quality
          const summary = await monitoringService.getDeviceSummary(targetDeviceId)
          if (summary?.lastQuality) {
            deviceQuality.value = summary.lastQuality
          }
        }
      } catch (qErr) {
        console.warn('Lỗi lấy chất lượng theo chu kỳ, fallback sang summary:', qErr)
        try {
          const summary = await monitoringService.getDeviceSummary(targetDeviceId)
          if (summary?.lastQuality) {
            deviceQuality.value = summary.lastQuality
          }
        } catch (_) {}
      }
    } else if (targetDeviceId) {
      const summary = await monitoringService.getDeviceSummary(targetDeviceId)
      if (summary?.lastQuality) {
        deviceQuality.value = summary.lastQuality
      }
    }
  } catch (err) {
    error.value = err.message || 'Không thể lấy thông tin chi tiết dự báo.'
  } finally {
    loading.value = false
  }
}

const fetchRecentLogs = async () => {
  if (!predictionData.value?.deviceId) return
  loadingLogs.value = true
  try {
    deviceLogs.value = await monitoringService.getDeviceLogs(predictionData.value.deviceId, { limit: 100 })
  } catch (err) {
    alert('Không thể tải log: ' + (err.message || 'Lỗi server'))
  } finally {
    loadingLogs.value = false
  }
}

const viewSampleLog = (cause) => {
  selectedCause.value = cause
  modalOpen.value = true
}

const goBack = () => {
  router.push('/dashboard')
}

const goToDeviceHistory = () => {
  if (predictionData.value?.deviceId) {
    router.push({
      name: 'DeviceHistory',
      query: { deviceId: predictionData.value.deviceId }
    })
  }
}

onMounted(() => {
  fetchPredictionDetail()
})
</script>

<style lang="scss" scoped>
.rca-view {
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

.header-left {
  display: flex;
  align-items: center;
  gap: $spacing-4;
}

.header-right {
  display: flex;
  align-items: center;
  gap: $spacing-3;
}

.title-wrap {
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.view-title {
  font-size: $font-xl;
  font-weight: $font-weight-bold;
  color: $color-text-main;
}

.sub-badge {
  font-size: $font-xs;
  color: $color-text-muted;
  font-family: $font-mono;
}

.overview-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
  gap: $spacing-4;
}

.meta-item {
  display: flex;
  flex-direction: column;
  gap: 4px;

  &.highlight {
    background-color: rgba($color-danger, 0.05);
    padding: $spacing-3;
    border-radius: $radius-md;
    border: 1px solid rgba($color-danger, 0.2);
  }
}

.meta-label {
  font-size: $font-xs;
  color: $color-text-muted;
  text-transform: uppercase;
  font-weight: $font-weight-medium;
}

.meta-val {
  font-size: $font-sm;
  color: $color-text-main;
}

.rank-badge {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 28px;
  height: 28px;
  border-radius: $radius-full;
  background-color: $color-bg-base;
  font-weight: $font-weight-bold;
  font-size: $font-xs;
  font-family: $font-mono;

  &.top-1 {
    background-color: rgba($color-danger, 0.15);
    color: $color-danger;
  }
}

.concept-code {
  font-weight: $font-weight-semibold;
  color: $color-primary;
}

.ct-score-bar {
  display: flex;
  align-items: center;
  gap: $spacing-3;
}

.ct-val {
  font-size: $font-xs;
  font-weight: $font-weight-bold;
  color: $color-danger;
  width: 48px;
}

.progress-track {
  flex: 1;
  height: 6px;
  background-color: $color-bg-base;
  border-radius: $radius-full;
  overflow: hidden;
}

.progress-fill {
  height: 100%;
  background: linear-gradient(90deg, #f59e0b, $color-danger);
  border-radius: $radius-full;
}

.template-content {
  font-size: $font-xs;
  color: $color-text-main;
  background-color: $color-bg-base;
  padding: 6px 10px;
  border-radius: $radius-sm;
  line-height: 1.4;
  word-break: break-all;
}

.raw-logs-box {
  background-color: #0f172a;
  color: #f8fafc;
  padding: $spacing-4;
  border-radius: $radius-md;
  max-height: 320px;
  overflow-y: auto;
  font-size: $font-xs;
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.raw-log-line {
  display: flex;
  gap: $spacing-3;
  line-height: 1.4;

  .log-time {
    color: #94a3b8;
    flex-shrink: 0;
  }
  .log-concept {
    color: #38bdf8;
    flex-shrink: 0;
  }
  .log-tmpl {
    color: #f1f5f9;
  }
}

.log-modal-body {
  display: flex;
  flex-direction: column;
  gap: $spacing-4;
}

.modal-field {
  display: flex;
  flex-direction: column;
  gap: 6px;

  label {
    font-size: $font-xs;
    color: $color-text-secondary;
    font-weight: $font-weight-medium;
  }
}

.code-box {
  background-color: $color-bg-base;
  border: 1px solid $color-border;
  padding: 10px;
  border-radius: $radius-md;
  font-family: $font-mono;
  font-size: $font-xs;
  white-space: pre-wrap;
  word-break: break-all;
}

.modal-field-row {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: $spacing-4;
  background-color: $color-bg-base;
  padding: $spacing-3;
  border-radius: $radius-md;

  label {
    font-size: $font-xs;
    color: $color-text-muted;
  }
}
</style>
