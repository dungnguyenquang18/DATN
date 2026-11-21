<template>
  <div class="models-view">
    <div class="view-header">
      <div class="header-titles">
        <h2 class="view-title">Quản Lý Phiên Bản Mô Hình Dự Báo (AI Registry)</h2>
        <p class="view-desc">
          Đăng ký và kích hoạt phiên bản mô hình suy luận (ART Deep Learning & LightGBM). Dịch vụ sẽ tự động nạp phiên bản kích hoạt ở chu kỳ kế tiếp.
        </p>
      </div>

      <div class="header-actions">
        <BaseButton variant="primary" size="md" @click="openRegisterModal">
          <template #icon>
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <line x1="12" y1="5" x2="12" y2="19"></line>
              <line x1="5" y1="12" x2="19" y2="12"></line>
            </svg>
          </template>
          Đăng ký phiên bản mới
        </BaseButton>
      </div>
    </div>

    <!-- Active Model Notice -->
    <BaseAlert variant="info" :show-default-icon="true" v-if="activeModel">
      Phiên bản đang kích hoạt: <strong>{{ activeModel.name }}</strong> (Từ điển log Drain3: <code>{{ activeModel.dictionaryVersion }}</code>, Trọng số kết hợp: <code>w = {{ activeModel.combineWeight }}</code>).
      Tại một thời điểm, duy nhất một phiên bản được phục vụ cho các chu kỳ suy luận.
    </BaseAlert>

    <!-- Models Table Card -->
    <BaseCard title="Danh Sách Các Phiên Bản Mô Hình" subtitle="Quản lý và kích hoạt phiên bản mô hình trực tiếp">
      <BaseTable
        :columns="modelColumns"
        :data="models"
        :loading="loading"
        empty-text="Chưa có phiên bản mô hình nào"
      >
        <template #name="{ row }">
          <span class="model-title font-semibold">{{ row.name }}</span>
        </template>

        <template #combineWeight="{ row }">
          <div class="alpha-display">
            <span class="font-mono font-bold">{{ row.combineWeight }}</span>
          </div>
        </template>

        <template #paths="{ row }">
          <div class="weights-cell">
            <span class="weight-item">ART: <code>{{ row.artPath }}</code></span>
            <span class="weight-item" v-if="row.lgbmPath">LGBM: <code>{{ row.lgbmPath }}</code></span>
          </div>
        </template>

        <template #dictionaryVersion="{ row }">
          <span class="dict-tag font-mono">{{ row.dictionaryVersion }}</span>
        </template>

        <template #createdAt="{ row }">
          <span class="font-mono text-xs">{{ formatDateTimeVN(row.createdAt, 'date') }}</span>
        </template>

        <template #status="{ row }">
          <BaseBadge v-if="row.isActive" variant="success" dot pulse>
            Đang kích hoạt
          </BaseBadge>
          <BaseBadge v-else variant="neutral">
            Sẵn sàng
          </BaseBadge>
        </template>

        <template #actions="{ row }">
          <span v-if="row.isActive" class="text-success font-semibold text-xs">
            Đang phục vụ
          </span>
          <BaseButton
            v-else
            variant="outline"
            size="sm"
            :loading="row._activating"
            @click="activateModel(row)"
          >
            Kích hoạt sử dụng
          </BaseButton>
        </template>
      </BaseTable>
    </BaseCard>

    <!-- Modal Đăng Ký Phiên Bản Mới -->
    <BaseModal
      v-model="registerModalOpen"
      title="Đăng Ký Phiên Bản Mô Hình Mới"
      subtitle="Khai báo đường dẫn tệp mô hình và phiên bản từ điển Drain3"
      width="600px"
    >
      <form @submit.prevent="handleRegister" class="modal-form" novalidate>
        <!-- Thông báo lỗi chung nếu không thuộc về ô input cụ thể -->
        <BaseAlert v-if="registerError" variant="danger" :closable="true" @close="registerError = ''">
          {{ registerError }}
        </BaseAlert>

        <BaseInput
          v-model="newModel.name"
          label="Tên phiên bản mô hình"
          placeholder="Ví dụ: art-v1 hoặc v2.5.0-ensemble"
          required
          :error="nameError"
          @update:model-value="nameError = ''"
        />

        <BaseInput
          v-model="newModel.artPath"
          label="Đường dẫn tệp trọng số ART"
          placeholder="Ví dụ: /models/art/best_weights.pt"
          required
          :error="artPathError"
          @update:model-value="artPathError = ''"
        />

        <BaseInput
          v-model="newModel.lgbmPath"
          label="Đường dẫn mô hình LightGBM (tùy chọn)"
          placeholder="Ví dụ: /models/lgbm/model.txt"
          :error="lgbmPathError"
          @update:model-value="lgbmPathError = ''"
        />

        <BaseInput
          v-model="newModel.dictionaryVersion"
          label="Phiên bản từ điển mẫu log (Dictionary Version)"
          placeholder="Ví dụ: v1 hoặc v2"
          helper-text="Phải trùng với phiên bản từ điển đã được nạp trong cơ sở dữ liệu"
          required
          :error="dictionaryVersionError"
          @update:model-value="dictionaryVersionError = ''"
        />

        <BaseInput
          v-model.number="newModel.combineWeight"
          type="number"
          step="0.05"
          min="0"
          max="1"
          label="Trọng số kết hợp (Combine Weight)"
          placeholder="1.0"
          required
          :error="combineWeightError"
          @update:model-value="combineWeightError = ''"
        />

        <div class="modal-buttons">
          <BaseButton variant="secondary" type="button" @click="registerModalOpen = false">Hủy</BaseButton>
          <BaseButton variant="primary" type="submit" :loading="registering">Đăng ký mô hình</BaseButton>
        </div>
      </form>
    </BaseModal>
  </div>
</template>

<script setup>
import { ref, computed, watch, onMounted } from 'vue'
import { modelService } from '@/services/modelService'
import { messageBox } from '@/services/messageBox'
import { toast } from '@/services/toast'
import { formatDateTimeVN } from '@/utils/date'
import BaseCard from '@/components/base/BaseCard.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseInput from '@/components/base/BaseInput.vue'
import BaseTable from '@/components/base/BaseTable.vue'
import BaseBadge from '@/components/base/BaseBadge.vue'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseModal from '@/components/base/BaseModal.vue'

const models = ref([])
const loading = ref(false)
const registerModalOpen = ref(false)
const registering = ref(false)
const registerError = ref('')

const nameError = ref('')
const artPathError = ref('')
const lgbmPathError = ref('')
const dictionaryVersionError = ref('')
const combineWeightError = ref('')

const newModel = ref({
  name: '',
  artPath: '',
  lgbmPath: '',
  combineWeight: 1.0,
  dictionaryVersion: 'v1'
})

watch(() => newModel.value.name, () => {
  nameError.value = ''
})
watch(() => newModel.value.artPath, () => {
  artPathError.value = ''
})
watch(() => newModel.value.lgbmPath, () => {
  lgbmPathError.value = ''
})
watch(() => newModel.value.dictionaryVersion, () => {
  dictionaryVersionError.value = ''
})
watch(() => newModel.value.combineWeight, () => {
  combineWeightError.value = ''
})

const activeModel = computed(() => {
  return models.value.find(m => m.isActive)
})

const modelColumns = [
  { key: 'name', label: 'Tên phiên bản', width: '180px' },
  { key: 'combineWeight', label: 'Trọng số kết hợp (α)', width: '160px', align: 'center' },
  { key: 'paths', label: 'Đường dẫn trọng số ART & LGBM' },
  { key: 'dictionaryVersion', label: 'Phiên bản từ điển', width: '160px' },
  { key: 'createdAt', label: 'Ngày tạo', width: '130px' },
  { key: 'status', label: 'Trạng thái', width: '140px', align: 'center' },
  { key: 'actions', label: 'Thao tác', width: '150px', align: 'center' }
]

const fetchModels = async () => {
  loading.value = true
  try {
    const res = await modelService.getModels({ pageSize: 50 })
    models.value = res?.items || []
  } catch (err) {
    console.error('Lỗi nạp phiên bản mô hình:', err)
  } finally {
    loading.value = false
  }
}

const openRegisterModal = () => {
  newModel.value = {
    name: '',
    artPath: '',
    lgbmPath: '',
    combineWeight: 1.0,
    dictionaryVersion: 'v1'
  }
  registerError.value = ''
  nameError.value = ''
  artPathError.value = ''
  lgbmPathError.value = ''
  dictionaryVersionError.value = ''
  combineWeightError.value = ''
  registerModalOpen.value = true
}

const handleRegister = async () => {
  registerError.value = ''
  nameError.value = ''
  artPathError.value = ''
  lgbmPathError.value = ''
  dictionaryVersionError.value = ''
  combineWeightError.value = ''

  let hasClientError = false

  // 1. Tên phiên bản mô hình (bắt buộc, không trùng lặp)
  const nameVal = newModel.value.name ? newModel.value.name.trim() : ''
  if (!nameVal) {
    nameError.value = 'Tên phiên bản không được để trống'
    hasClientError = true
  } else if (models.value.some(m => m.name && m.name.trim().toLowerCase() === nameVal.toLowerCase())) {
    nameError.value = 'Tên phiên bản mô hình đã tồn tại trong hệ thống'
    hasClientError = true
  }

  // 2. Đường dẫn tệp trọng số ART (bắt buộc)
  const artPathVal = newModel.value.artPath ? newModel.value.artPath.trim() : ''
  if (!artPathVal) {
    artPathError.value = 'Đường dẫn tệp trọng số ART không được để trống'
    hasClientError = true
  }

  // 3. Phiên bản từ điển mẫu log (bắt buộc)
  const dictVal = newModel.value.dictionaryVersion ? newModel.value.dictionaryVersion.trim() : ''
  if (!dictVal) {
    dictionaryVersionError.value = 'Phiên bản từ điển mẫu log không được để trống'
    hasClientError = true
  }

  // 4. Trọng số kết hợp (Combine Weight) (bắt buộc, 0 <= w <= 1)
  if (newModel.value.combineWeight === null || newModel.value.combineWeight === undefined || newModel.value.combineWeight === '') {
    combineWeightError.value = 'Trọng số kết hợp không được để trống'
    hasClientError = true
  } else {
    const w = Number(newModel.value.combineWeight)
    if (isNaN(w) || w < 0 || w > 1) {
      combineWeightError.value = 'Trọng số kết hợp phải nằm trong khoảng từ 0 đến 1 (0 <= w <= 1)'
      hasClientError = true
    }
  }

  // Nếu có lỗi ở bất kỳ trường nào, dừng lại và hiển thị đồng thời viền đỏ + tooltip cho tất cả trường lỗi
  if (hasClientError) return

  registering.value = true
  try {
    await modelService.createModel({
      name: nameVal,
      artPath: artPathVal,
      lgbmPath: newModel.value.lgbmPath ? newModel.value.lgbmPath.trim() : null,
      combineWeight: Number(newModel.value.combineWeight),
      dictionaryVersion: dictVal
    })
    registerModalOpen.value = false
    await fetchModels()
    toast.success('Đăng ký phiên bản mô hình mới thành công!')
  } catch (err) {
    const data = err.data || {}
    const msg = err.message || 'Lỗi khi đăng ký mô hình'
    const lower = msg.toLowerCase()

    // Bắt cấu trúc lỗi từ Dictionary (ValidationProblemDetails)
    if (data.errors && typeof data.errors === 'object') {
      let matched = false
      if (data.errors.Name || data.errors.name) {
        nameError.value = [].concat(data.errors.Name || data.errors.name).join(', ')
        matched = true
      }
      if (data.errors.ArtPath || data.errors.artPath) {
        artPathError.value = [].concat(data.errors.ArtPath || data.errors.artPath).join(', ')
        matched = true
      }
      if (data.errors.DictionaryVersion || data.errors.dictionaryVersion) {
        dictionaryVersionError.value = [].concat(data.errors.DictionaryVersion || data.errors.dictionaryVersion).join(', ')
        matched = true
      }
      if (data.errors.CombineWeight || data.errors.combineWeight) {
        combineWeightError.value = [].concat(data.errors.CombineWeight || data.errors.combineWeight).join(', ')
        matched = true
      }
      if (matched) return
    }

    // Nếu trả về message chuỗi duy nhất, ưu tiên map theo thứ tự từ trên xuống
    if (lower.includes('tên phiên bản') || lower.includes('tên') || lower.includes('name')) {
      nameError.value = msg
    } else if (lower.includes('art') || lower.includes('trọng số art')) {
      artPathError.value = msg
    } else if (lower.includes('từ điển') || lower.includes('dictionary')) {
      dictionaryVersionError.value = msg
    } else if (lower.includes('trọng số kết hợp') || lower.includes('trọng số') || lower.includes('weight') || lower.includes('alpha')) {
      combineWeightError.value = msg
    } else {
      registerError.value = msg
    }
  } finally {
    registering.value = false
  }
}

const activateModel = async (row) => {
  const confirmed = await messageBox.confirm(`Bạn có chắc chắn muốn kích hoạt phiên bản mô hình "${row.name}" không?`, {
    title: 'Xác nhận kích hoạt mô hình',
    confirmText: 'Kích hoạt',
    confirmType: 'primary'
  })
  if (!confirmed) return

  row._activating = true
  try {
    await modelService.activateModel(row.id)
    await fetchModels()
    toast.success(`Đã kích hoạt thành công phiên bản mô hình "${row.name}"!`)
  } catch (err) {
    messageBox.error('Không thể kích hoạt mô hình: ' + (err.message || 'Lỗi server'))
  } finally {
    row._activating = false
  }
}

onMounted(() => {
  fetchModels()
})
</script>

<style lang="scss" scoped>
.models-view {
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

.model-name-cell {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.weights-cell {
  display: flex;
  flex-direction: column;
  gap: 2px;
  font-size: $font-xs;

  code {
    background-color: $color-bg-base;
    padding: 2px 6px;
    border-radius: $radius-sm;
    font-family: $font-mono;
  }
}

.dict-tag {
  background-color: $color-bg-base;
  padding: 4px 8px;
  border-radius: $radius-sm;
  font-size: $font-xs;
}

.modal-form {
  display: flex;
  flex-direction: column;
  gap: $spacing-4;
}

.modal-buttons {
  display: flex;
  justify-content: flex-end;
  gap: $spacing-3;
  margin-top: $spacing-3;
}
</style>
