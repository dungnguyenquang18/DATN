<template>
  <div class="policy-view">
    <div class="view-header">
      <div class="header-titles">
        <h2 class="view-title">Cấu Hình Chính Sách Cảnh Báo</h2>
        <p class="view-desc">
          Thiết lập quy tắc xác định thiết bị được đưa vào danh sách cảnh báo từ xác suất suy luận (Ngưỡng xác suất cố định hoặc Top N)
        </p>
      </div>
    </div>

    <!-- Active Policy Overview Card -->
    <BaseCard title="Chính Sách Cảnh Báo Hiện Hành" subtitle="Đang áp dụng trực tiếp cho các chu kỳ suy luận 5 phút">
      <div class="policy-overview-grid">
        <div class="meta-item">
          <span class="meta-label">Chế độ đang áp dụng</span>
          <span class="meta-val font-bold">
            <BaseBadge :variant="configStore.policy.mode === 'Threshold' ? 'primary' : 'warning'" size="md">
              {{ configStore.policy.mode === 'Threshold' ? 'Ngưỡng xác suất cố định (Threshold)' : 'Top N thiết bị xác suất cao nhất (TopN)' }}
            </BaseBadge>
          </span>
        </div>

        <div class="meta-item">
          <span class="meta-label">Giá trị thiết lập</span>
          <span class="meta-val font-mono font-bold font-lg text-primary">
            {{ configStore.policy.mode === 'Threshold' ? `${(configStore.policy.value * 100).toFixed(0)}% (τ = ${configStore.policy.value})` : `Top ${configStore.policy.value} thiết bị` }}
          </span>
        </div>

        <div class="meta-item">
          <span class="meta-label">Người cập nhật gần nhất</span>
          <span class="meta-val">{{ configStore.policy.lastModifiedBy || 'Quản trị viên' }}</span>
        </div>

        <div class="meta-item">
          <span class="meta-label">Thời điểm cập nhật</span>
          <span class="meta-val font-mono">{{ formatDateTimeVN(configStore.policy.lastModifiedAt, 'full') }}</span>
        </div>
      </div>
    </BaseCard>

    <!-- Policy Edit Form Card -->
    <BaseCard title="Điều Chỉnh Cấu Hình Chính Sách" subtitle="Chính sách mới sẽ được áp dụng từ chu kỳ suy luận kế tiếp">
      <form @submit.prevent="handleSave" class="policy-form" novalidate>
        <BaseAlert v-if="errorMsg" variant="danger" :closable="true" @close="errorMsg = ''">
          {{ errorMsg }}
        </BaseAlert>

        <!-- Mode Selection Radios -->
        <div class="mode-select-group">
          <label class="group-label">Chọn chế độ cảnh báo:</label>

          <div class="mode-options">
            <label :class="['mode-card', { 'is-selected': editForm.mode === 'Threshold' }]">
              <input
                type="radio"
                v-model="editForm.mode"
                value="Threshold"
                name="alertMode"
              />
              <div class="mode-info">
                <strong>Theo ngưỡng xác suất cố định (Threshold)</strong>
                <p>Mọi thiết bị có xác suất kết hợp P_combined lớn hơn hoặc bằng ngưỡng sẽ kích hoạt cảnh báo sự cố.</p>
              </div>
            </label>

            <label :class="['mode-card', { 'is-selected': editForm.mode === 'TopN' }]">
              <input
                type="radio"
                v-model="editForm.mode"
                value="TopN"
                name="alertMode"
              />
              <div class="mode-info">
                <strong>Theo Top N thiết bị có xác suất cao nhất (TopN)</strong>
                <p>Giới hạn tối đa N thiết bị có xác suất cao nhất chu kỳ để phù hợp với năng lực xử lý của kíp trực NOC.</p>
              </div>
            </label>
          </div>
        </div>

        <!-- Conditional Input Based on Mode -->
        <div class="param-input-box" v-if="editForm.mode === 'Threshold'">
          <BaseInput
            v-model.number="editForm.thresholdValue"
            type="number"
            step="0.01"
            label="Ngưỡng xác suất cảnh báo (0 < τ ≤ 1)"
            placeholder="0.65"
            helper-text="Khuyến nghị giá trị 0.65 để cân bằng độ chính xác và tránh quá tải cảnh báo"
            required
            :error="thresholdError"
            @update:model-value="thresholdError = ''"
          />
        </div>

        <div class="param-input-box" v-else>
          <BaseInput
            v-model.number="editForm.topNValue"
            type="number"
            step="1"
            label="Số lượng thiết bị tối đa cảnh báo (Top N)"
            placeholder="5"
            helper-text="Chỉ lấy N thiết bị có nguy cơ cao nhất mỗi chu kỳ"
            required
            :error="topNError"
            @update:model-value="topNError = ''"
          />
        </div>

        <div class="form-actions">
          <BaseButton
            type="submit"
            variant="primary"
            size="md"
            :loading="configStore.loading"
          >
            Lưu chính sách cảnh báo
          </BaseButton>
        </div>
      </form>
    </BaseCard>
  </div>
</template>

<script setup>
import { ref, reactive, watch, onMounted } from 'vue'
import { useConfigStore } from '@/stores/config'
import { toast } from '@/services/toast'
import { formatDateTimeVN } from '@/utils/date'
import BaseCard from '@/components/base/BaseCard.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseInput from '@/components/base/BaseInput.vue'
import BaseBadge from '@/components/base/BaseBadge.vue'
import BaseAlert from '@/components/base/BaseAlert.vue'

const configStore = useConfigStore()

const editForm = reactive({
  mode: 'Threshold',
  thresholdValue: 0.65,
  topNValue: 5
})

const errorMsg = ref('')
const thresholdError = ref('')
const topNError = ref('')

watch(() => editForm.thresholdValue, () => {
  thresholdError.value = ''
  errorMsg.value = ''
})

watch(() => editForm.topNValue, () => {
  topNError.value = ''
  errorMsg.value = ''
})

watch(() => editForm.mode, () => {
  thresholdError.value = ''
  topNError.value = ''
  errorMsg.value = ''
})

const syncFormWithStore = () => {
  editForm.mode = configStore.policy.mode || 'Threshold'
  if (editForm.mode === 'Threshold') {
    editForm.thresholdValue = configStore.policy.value || 0.65
  } else {
    editForm.topNValue = configStore.policy.value || 5
  }
}

const handleSave = async () => {
  errorMsg.value = ''
  thresholdError.value = ''
  topNError.value = ''

  let valueToSend = 0
  if (editForm.mode === 'Threshold') {
    if (editForm.thresholdValue === null || editForm.thresholdValue === undefined || editForm.thresholdValue === '') {
      thresholdError.value = 'Ngưỡng xác suất phải nằm trong khoảng (0, 1].'
      return
    }

    valueToSend = Number(editForm.thresholdValue)
    if (isNaN(valueToSend) || valueToSend <= 0 || valueToSend > 1) {
      thresholdError.value = 'Ngưỡng xác suất phải nằm trong khoảng (0, 1].'
      return
    }
  } else {
    if (editForm.topNValue === null || editForm.topNValue === undefined || editForm.topNValue === '') {
      topNError.value = 'Giá trị Top N phải là số nguyên dương lớn hơn hoặc bằng 1.'
      return
    }

    const num = Number(editForm.topNValue)
    valueToSend = parseInt(editForm.topNValue, 10)
    if (isNaN(num) || num < 1 || !Number.isInteger(num)) {
      topNError.value = 'Giá trị Top N phải là số nguyên dương lớn hơn hoặc bằng 1.'
      return
    }
  }

  try {
    await configStore.savePolicy({
      mode: editForm.mode,
      value: valueToSend
    })
    toast.success('Cập nhật chính sách cảnh báo thành công! Chính sách mới sẽ áp dụng từ chu kỳ tiếp theo.')
  } catch (err) {
    const msg = err.message || 'Lưu chính sách không thành công'
    const lower = msg.toLowerCase()
    if (lower.includes('threshold') || lower.includes('ngưỡng') || lower.includes('xác suất')) {
      thresholdError.value = msg
    } else if (lower.includes('topn') || lower.includes('top n') || lower.includes('số lượng')) {
      topNError.value = msg
    } else {
      errorMsg.value = msg
    }
  }
}

onMounted(async () => {
  try {
    await configStore.fetchPolicy()
    syncFormWithStore()
  } catch (e) {
    // lỗi đã lưu trong store
  }
})
</script>

<style lang="scss" scoped>
.policy-view {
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

.policy-overview-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
  gap: $spacing-4;
}

.meta-item {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.meta-label {
  font-size: $font-xs;
  color: $color-text-muted;
  text-transform: uppercase;
}

.meta-val {
  font-size: $font-sm;
  color: $color-text-main;
}

.policy-form {
  display: flex;
  flex-direction: column;
  gap: $spacing-5;
}

.mode-select-group {
  display: flex;
  flex-direction: column;
  gap: $spacing-3;
}

.group-label {
  font-size: $font-sm;
  font-weight: $font-weight-semibold;
  color: $color-text-main;
}

.mode-options {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: $spacing-4;

  @media (max-width: 768px) {
    grid-template-columns: 1fr;
  }
}

.mode-card {
  display: flex;
  align-items: flex-start;
  gap: $spacing-3;
  padding: $spacing-4;
  border: 1.5px solid $color-border;
  border-radius: $radius-lg;
  cursor: pointer;
  transition: all 0.2s;

  input[type="radio"] {
    margin-top: 3px;
  }

  &.is-selected {
    border-color: $color-primary;
    background-color: rgba($color-primary, 0.03);
  }

  .mode-info {
    display: flex;
    flex-direction: column;
    gap: 4px;

    strong {
      font-size: $font-sm;
      color: $color-text-main;
    }

    p {
      font-size: $font-xs;
      color: $color-text-secondary;
      margin: 0;
      line-height: 1.4;
    }
  }
}

.param-input-box {
  max-width: 450px;
}

.form-actions {
  display: flex;
  justify-content: flex-start;
  padding-top: $spacing-2;
}
</style>
