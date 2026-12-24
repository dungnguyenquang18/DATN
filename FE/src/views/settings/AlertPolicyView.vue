<template>
  <div class="policy-view">
    <div class="view-header">
      <div class="header-titles">
        <h2 class="view-title">Cấu hình chính sách cảnh báo</h2>
        <p class="view-desc">
          Thiết lập ngưỡng xác suất để cảnh báo thiết bị và số nguyên nhân (Top N) hiển thị cho mỗi cảnh báo
        </p>
      </div>
    </div>

    <!-- Active Policy Overview Card -->
    <BaseCard title="Chính sách cảnh báo hiện hành" subtitle="Đang áp dụng trực tiếp cho các chu kỳ suy luận 5 phút">
      <div class="policy-overview-grid">
        <div class="meta-item">
          <span class="meta-label">Ngưỡng cảnh báo thiết bị</span>
          <span class="meta-val font-mono font-bold font-lg text-primary">
            {{ `${(configStore.policy.value * 100).toFixed(0)}% (${configStore.policy.value})` }}
          </span>
        </div>

        <div class="meta-item">
          <span class="meta-label">Số nguyên nhân mỗi thiết bị</span>
          <span class="meta-val font-mono font-bold font-lg text-primary">Top {{ configStore.policy.causeTopN ?? 5 }}</span>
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
    <BaseCard title="Điều chỉnh cấu hình chính sách" subtitle="Chính sách mới sẽ được áp dụng từ chu kỳ suy luận kế tiếp">
      <form @submit.prevent="handleSave" class="policy-form" novalidate>
        <BaseAlert v-if="errorMsg" variant="danger" :closable="true" @close="errorMsg = ''">
          {{ errorMsg }}
        </BaseAlert>

        <div class="param-input-box">
          <BaseInput
            v-model.number="thresholdValue"
            type="number"
            step="0.01"
            label="Ngưỡng xác suất cảnh báo (lớn hơn 0, tối đa 1)"
            placeholder="0.65"
            helper-text="Thiết bị có xác suất sự cố lớn hơn hoặc bằng ngưỡng sẽ được cảnh báo"
            required
            :error="thresholdError"
            @update:model-value="thresholdError = ''"
          />
        </div>

        <div class="param-input-box">
          <BaseInput
            v-model.number="causeTopN"
            type="number"
            step="1"
            label="Số nguyên nhân mỗi thiết bị (Top N, từ 1 đến 20)"
            placeholder="5"
            helper-text="Số mẫu log có xác suất gây sự cố cao nhất được giữ lại cho mỗi thiết bị bị cảnh báo"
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
import { ref, watch, onMounted } from 'vue'
import { useConfigStore } from '@/stores/config'
import { toast } from '@/services/toast'
import { formatDateTimeVN } from '@/utils/date'
import BaseCard from '@/components/base/BaseCard.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseInput from '@/components/base/BaseInput.vue'
import BaseAlert from '@/components/base/BaseAlert.vue'

const configStore = useConfigStore()

const thresholdValue = ref(0.65)
const causeTopN = ref(5)

const errorMsg = ref('')
const thresholdError = ref('')
const topNError = ref('')

watch(thresholdValue, () => {
  thresholdError.value = ''
  errorMsg.value = ''
})

watch(causeTopN, () => {
  topNError.value = ''
  errorMsg.value = ''
})

const handleSave = async () => {
  errorMsg.value = ''
  thresholdError.value = ''
  topNError.value = ''

  // Ô trống cho Number('') = 0 nên cũng bị chặn ở đây
  const value = Number(thresholdValue.value)
  if (!(value > 0 && value <= 1)) {
    thresholdError.value = 'Ngưỡng xác suất phải nằm trong khoảng (0, 1].'
    return
  }

  const topN = Number(causeTopN.value)
  if (!Number.isInteger(topN) || topN < 1 || topN > 20) {
    topNError.value = 'Top N phải là số nguyên từ 1 đến 20.'
    return
  }

  try {
    await configStore.savePolicy({
      mode: 'Threshold',
      value,
      causeTopN: topN
    })
    toast.success('Cập nhật chính sách cảnh báo thành công! Chính sách mới sẽ áp dụng từ chu kỳ tiếp theo.')
  } catch (err) {
    const msg = err.message || 'Lưu chính sách không thành công'
    const lower = msg.toLowerCase()
    if (lower.includes('top n')) {
      topNError.value = msg
    } else if (lower.includes('threshold') || lower.includes('ngưỡng') || lower.includes('xác suất')) {
      thresholdError.value = msg
    } else {
      errorMsg.value = msg
    }
  }
}

onMounted(async () => {
  try {
    await configStore.fetchPolicy()
    thresholdValue.value = configStore.policy.value
    causeTopN.value = configStore.policy.causeTopN ?? 5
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

.param-input-box {
  max-width: 450px;
}

.form-actions {
  display: flex;
  justify-content: flex-start;
  padding-top: $spacing-2;
}
</style>
