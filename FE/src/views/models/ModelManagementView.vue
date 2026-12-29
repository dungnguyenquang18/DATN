<template>
  <div class="models-view">
    <div class="view-header">
      <div class="header-titles">
        <h2 class="view-title">Quản lý phiên bản mô hình dự báo (AI Registry)</h2>
        <p class="view-desc">
          Đăng ký và kích hoạt phiên bản mô hình suy luận (Mô hình học sâu ART). Dịch vụ sẽ tự động nạp phiên bản kích hoạt ở chu kỳ kế tiếp.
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
      Phiên bản đang kích hoạt: <strong>{{ modelVersionLabel(activeModel.name) }}</strong> (Từ điển concept token: <code>{{ activeModel.dictionaryVersion }}</code>).
      Tại một thời điểm, duy nhất một phiên bản được phục vụ cho các chu kỳ suy luận.
    </BaseAlert>

    <!-- Models Table Card -->
    <BaseCard title="Danh sách các phiên bản mô hình" subtitle="Quản lý và kích hoạt phiên bản mô hình trực tiếp">
      <BaseTable
        :columns="modelColumns"
        :data="models"
        :loading="loading"
        empty-text="Chưa có phiên bản mô hình nào"
      >
        <template #name="{ row }">
          <span class="model-title font-semibold">{{ modelVersionLabel(row.name) }}</span>
        </template>

        <template #paths="{ row }">
          <div class="weights-cell">
            <span class="weight-item">ART: <code>{{ row.artPath }}</code></span>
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
      title="Đăng ký phiên bản mô hình mới"
      subtitle="Khai báo đường dẫn tệp mô hình và phiên bản từ điển concept token"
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
          placeholder="Ví dụ: art-v2"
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
          v-model="newModel.dictionaryVersion"
          label="Phiên bản từ điển mẫu log (Dictionary Version)"
          placeholder="Ví dụ: v1 hoặc v2"
          helper-text="Phải trùng với phiên bản từ điển đã được nạp trong cơ sở dữ liệu"
          required
          :error="dictionaryVersionError"
          @update:model-value="dictionaryVersionError = ''"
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
import { modelVersionLabel } from '@/utils/modelVersion'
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
const dictionaryVersionError = ref('')

const newModel = ref({
  name: '',
  artPath: '',
  dictionaryVersion: 'v1'
})

watch(() => newModel.value.name, () => {
  nameError.value = ''
})
watch(() => newModel.value.artPath, () => {
  artPathError.value = ''
})
watch(() => newModel.value.dictionaryVersion, () => {
  dictionaryVersionError.value = ''
})

const activeModel = computed(() => {
  return models.value.find(m => m.isActive)
})

const modelColumns = [
  { key: 'name', label: 'Tên phiên bản', width: '220px' },
  { key: 'paths', label: 'Đường dẫn trọng số ART' },
  { key: 'dictionaryVersion', label: 'Phiên bản từ điển', width: '160px' },
  { key: 'createdAt', label: 'Ngày tạo', width: '140px' },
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
    dictionaryVersion: 'v1'
  }
  registerError.value = ''
  nameError.value = ''
  artPathError.value = ''
  dictionaryVersionError.value = ''
  registerModalOpen.value = true
}

const handleRegister = async () => {
  registerError.value = ''
  nameError.value = ''
  artPathError.value = ''
  dictionaryVersionError.value = ''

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

  if (hasClientError) return

  registering.value = true
  try {
    await modelService.createModel({
      name: nameVal,
      artPath: artPathVal,
      lgbmPath: null,
      combineWeight: 1.0,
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
  const confirmed = await messageBox.confirm(`Bạn có chắc chắn muốn kích hoạt phiên bản mô hình "${modelVersionLabel(row.name)}" không?`, {
    title: 'Xác nhận kích hoạt mô hình',
    confirmText: 'Kích hoạt',
    confirmType: 'primary'
  })
  if (!confirmed) return

  row._activating = true
  try {
    await modelService.activateModel(row.id)
    await fetchModels()
    toast.success(`Đã kích hoạt thành công phiên bản mô hình "${modelVersionLabel(row.name)}"!`)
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
