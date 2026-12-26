<template>
  <div class="models-view">
    <div class="view-header">
      <div class="header-titles">
        <h2 class="view-title">Quản lý mô hình dự báo</h2>
        <p class="view-desc">
          Đăng ký, kiểm tra và đổi mô hình phục vụ dự báo. Khi kích hoạt, AI server nạp mô hình mới xong thì hệ thống mới chuyển; nạp lỗi thì mô hình cũ vẫn chạy.
        </p>
      </div>

      <div class="header-actions">
        <BaseButton variant="outline" size="md" :disabled="busy" @click="dictModalOpen = true">Từ điển mẫu log</BaseButton>
        <BaseButton v-if="canRollback" variant="outline" size="md" :disabled="busy" @click="rollback">Quay về bản trước</BaseButton>
        <BaseButton variant="primary" size="md" :disabled="busy" @click="openRegisterModal()">Đăng ký phiên bản mới</BaseButton>
      </div>
    </div>

    <!-- Bản kích hoạt trong CSDL so với mô hình AI server đang chạy thật -->
    <BaseAlert v-if="server" :variant="serverAlert.variant" :show-default-icon="true">
      <template v-if="activeModel">
        Đang kích hoạt: <strong>{{ activeModel.name }}</strong> (từ điển <code>{{ activeModel.dictionaryVersion }}</code>).
      </template>
      <template v-else>Chưa kích hoạt phiên bản nào.</template>
      {{ serverAlert.text }}
    </BaseAlert>

    <BaseCard title="Các phiên bản đã đăng ký">
      <template #actions>
        <label class="archived-toggle">
          <input v-model="showArchived" type="checkbox" />
          Hiện bản đã lưu trữ
        </label>
      </template>
      <BaseTable :columns="modelColumns" :data="visibleModels" :loading="loading" empty-text="Chưa có phiên bản mô hình nào">
        <template #name="{ row }">
          <div class="name-cell">
            <span class="font-semibold">{{ row.name }}</span>
            <span v-if="row.description" class="sub-text">{{ row.description }}</span>
          </div>
        </template>

        <template #source="{ row }">
          <div class="name-cell">
            <code>{{ row.modelKey || row.artPath }}</code>
            <span class="sub-text">{{ typeLabel(row.modelType) }}<template v-if="row.sha256"> · {{ row.sha256.slice(0, 12) }}</template></span>
          </div>
        </template>

        <template #metrics="{ row }">
          <span v-if="metricText(row)" class="text-xs">{{ metricText(row) }}</span>
          <span v-else class="sub-text">Chưa có</span>
        </template>

        <template #recommendedThreshold="{ row }">{{ row.recommendedThreshold ?? '—' }}</template>

        <template #dictionaryVersion="{ row }"><code>{{ row.dictionaryVersion }}</code></template>

        <template #status="{ row }">
          <BaseBadge v-if="row.isActive" variant="success" dot pulse>Đang kích hoạt</BaseBadge>
          <BaseBadge v-else-if="row.isArchived" variant="neutral">Đã lưu trữ</BaseBadge>
          <BaseBadge v-else variant="info">Sẵn sàng</BaseBadge>
        </template>

        <template #actions="{ row }">
          <div class="row-actions">
            <BaseButton v-if="!row.isActive && !row.isArchived" variant="primary" size="sm"
              :loading="running === `activate:${row.id}`" :disabled="busy" @click="activate(row)">Kích hoạt</BaseButton>
            <BaseButton v-if="row.isActive && server?.inSync === false" variant="warning" size="sm"
              :loading="running === `activate:${row.id}`" :disabled="busy" @click="activate(row)">Nạp lại</BaseButton>
            <BaseButton v-if="row.modelKey && !row.isActive && !row.isArchived" variant="outline" size="sm"
              :loading="running === `check:${row.id}`" :disabled="busy" @click="check(row)">Nạp thử</BaseButton>
            <BaseButton variant="ghost" size="sm" :disabled="busy" @click="openEditModal(row)">Sửa</BaseButton>
            <BaseButton v-if="!row.isActive" variant="ghost" size="sm" :disabled="busy" @click="toggleArchive(row)">
              {{ row.isArchived ? 'Bỏ lưu trữ' : 'Lưu trữ' }}
            </BaseButton>
            <BaseButton v-if="!row.isActive" variant="ghost" size="sm" :disabled="busy" @click="remove(row)">Xóa</BaseButton>
          </div>
        </template>
      </BaseTable>
    </BaseCard>

    <BaseCard v-if="server?.supportsRegistry" title="Mô hình có trên AI server" subtitle="Mỗi mô hình là một thư mục trong MODELS_DIR của AI server">
      <BaseTable :columns="serverColumns" :data="serverRows" empty-text="AI server chưa có mô hình nào">
        <template #name="{ row }">
          <div class="name-cell">
            <code>{{ row.name }}</code>
            <span v-if="row.error" class="error-text">{{ row.error }}</span>
            <span v-else-if="row.description" class="sub-text">{{ row.description }}</span>
          </div>
        </template>
        <template #type="{ row }">{{ typeLabel(row.type) }}</template>
        <template #vocabSize="{ row }">{{ row.vocabSize ?? '—' }}</template>
        <template #hasConceptStats="{ row }">{{ row.hasConceptStats ? 'Có' : 'Không' }}</template>
        <template #status="{ row }">
          <BaseBadge v-if="row.error" variant="danger">Lỗi</BaseBadge>
          <BaseBadge v-else-if="row.name === server.loadedModel" variant="success" dot>Đang chạy</BaseBadge>
          <BaseBadge v-else-if="row.registered" variant="neutral">Đã đăng ký</BaseBadge>
          <BaseButton v-else variant="outline" size="sm" :disabled="busy" @click="openRegisterModal(row)">Đăng ký</BaseButton>
        </template>
      </BaseTable>
    </BaseCard>

    <BaseCard title="Lịch sử kích hoạt">
      <BaseTable :columns="historyColumns" :data="activations" empty-text="Chưa có lần đổi mô hình nào">
        <template #activatedAt="{ row }">{{ formatDateTimeVN(row.activatedAt) }}</template>
        <template #previousModelName="{ row }">{{ row.previousModelName || '—' }}</template>
        <template #activatedBy="{ row }">{{ row.activatedBy || '—' }}</template>
        <template #isRollback="{ row }">
          <BaseBadge :variant="row.isRollback ? 'warning' : 'neutral'">{{ row.isRollback ? 'Quay về' : 'Kích hoạt' }}</BaseBadge>
        </template>
      </BaseTable>
    </BaseCard>

    <!-- Đăng ký / sửa -->
    <BaseModal v-model="formOpen" :title="form.id ? 'Sửa thông tin phiên bản' : 'Đăng ký phiên bản mô hình'"
      :subtitle="form.id ? 'Muốn đổi mô hình hoặc từ điển, hãy đăng ký phiên bản mới' : ''" width="600px">
      <form class="modal-form" novalidate @submit.prevent="submitForm">
        <BaseAlert v-if="formError" variant="danger">{{ formError }}</BaseAlert>

        <template v-if="!form.id">
          <BaseSelect v-if="server?.supportsRegistry" v-model="form.modelKey" label="Mô hình trên AI server"
            placeholder="Chọn mô hình" required :options="registerOptions" :error="errors.modelKey" />
          <BaseInput v-else v-model="form.artPath" label="Đường dẫn tệp trọng số" placeholder="Ví dụ: /models/art/model.safetensors"
            helper-text="AI server chưa bật quản lý nhiều mô hình nên phải tự thay tệp trên AI server" required :error="errors.artPath" />
        </template>

        <BaseInput v-model="form.name" label="Tên phiên bản" placeholder="Ví dụ: art-v2" required :error="errors.name" />
        <BaseSelect v-if="!form.id" v-model="form.dictionaryVersion" label="Từ điển mẫu log" placeholder="Chọn từ điển"
          required :options="dictionaryOptions" :error="errors.dictionaryVersion" />
        <BaseInput v-model="form.description" label="Mô tả" placeholder="Ví dụ: huấn luyện trên dữ liệu 21/11 đến 10/12" />
        <div class="metric-grid">
          <BaseInput v-for="m in METRICS" :key="m.key" v-model="form[m.key]" :label="m.label" type="number" min="0" max="1" step="0.0001" :error="errors[m.key]" />
        </div>
        <p v-if="!form.id && form.modelKey" class="sub-text">Ô để trống sẽ lấy theo thông tin đi kèm mô hình, nếu có.</p>

        <div class="modal-buttons">
          <BaseButton variant="secondary" type="button" @click="formOpen = false">Hủy</BaseButton>
          <BaseButton variant="primary" type="submit" :loading="saving">{{ form.id ? 'Lưu' : 'Đăng ký' }}</BaseButton>
        </div>
      </form>
    </BaseModal>

    <!-- Từ điển -->
    <BaseModal v-model="dictModalOpen" title="Từ điển mẫu log" subtitle="Từ điển đã nhập không sửa được vì dự báo cũ tra nội dung mẫu log qua nó" width="600px">
      <div class="modal-form">
        <BaseTable :columns="dictColumns" :data="dictionaries" empty-text="Chưa có từ điển nào">
          <template #version="{ row }"><code>{{ row.version }}</code></template>
          <template #createdAt="{ row }">{{ formatDateTimeVN(row.createdAt, 'date') }}</template>
        </BaseTable>

        <form class="modal-form" novalidate @submit.prevent="importDictionary">
          <BaseAlert v-if="dictError" variant="danger">{{ dictError }}</BaseAlert>
          <BaseInput v-model="dictVersion" label="Tên phiên bản mới" placeholder="Ví dụ: v2" required />
          <div>
            <input type="file" accept=".json,application/json" aria-label="Tệp từ điển JSON" @change="readDictionaryFile" />
            <p class="sub-text">Tệp JSON là mảng các mẫu log, vị trí trong mảng là mã khái niệm (bắt đầu từ 0).</p>
            <p v-if="dictTemplates.length" class="sub-text">Đã đọc {{ dictTemplates.length }} mẫu log.</p>
          </div>
          <div class="modal-buttons">
            <BaseButton variant="secondary" type="button" @click="dictModalOpen = false">Đóng</BaseButton>
            <BaseButton variant="primary" type="submit" :loading="importing" :disabled="!dictTemplates.length || !dictVersion.trim()">Nhập từ điển</BaseButton>
          </div>
        </form>
      </div>
    </BaseModal>
  </div>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import { modelService } from '@/services/modelService'
import { alertPolicyService } from '@/services/alertPolicyService'
import { messageBox } from '@/services/messageBox'
import { toast } from '@/services/toast'
import { formatDateTimeVN } from '@/utils/date'
import BaseCard from '@/components/base/BaseCard.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseInput from '@/components/base/BaseInput.vue'
import BaseSelect from '@/components/base/BaseSelect.vue'
import BaseTable from '@/components/base/BaseTable.vue'
import BaseBadge from '@/components/base/BaseBadge.vue'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseModal from '@/components/base/BaseModal.vue'

const TYPE_LABELS = { art: 'ART', logreg: 'Hồi quy logistic' }
const METRICS = [
  { key: 'precision', label: 'Precision' },
  { key: 'recall', label: 'Recall' },
  { key: 'f1', label: 'F1' },
  { key: 'aucRoc', label: 'AUC-ROC' },
  { key: 'recommendedThreshold', label: 'Ngưỡng khuyến nghị' }
]

const modelColumns = [
  { key: 'name', label: 'Phiên bản', width: '200px' },
  { key: 'source', label: 'Mô hình', width: '200px' },
  { key: 'dictionaryVersion', label: 'Từ điển', width: '90px' },
  { key: 'metrics', label: 'Kết quả đánh giá', width: '190px' },
  { key: 'recommendedThreshold', label: 'Ngưỡng', width: '80px' },
  { key: 'status', label: 'Trạng thái', width: '140px', align: 'center' },
  { key: 'actions', label: 'Thao tác', width: '330px' }
]
const serverColumns = [
  { key: 'name', label: 'Thư mục' },
  { key: 'type', label: 'Loại', width: '150px' },
  { key: 'vocabSize', label: 'Số mã', width: '100px' },
  { key: 'hasConceptStats', label: 'Thống kê gợi ý log', width: '160px' },
  { key: 'status', label: 'Trạng thái', width: '150px', align: 'center' }
]
const historyColumns = [
  { key: 'activatedAt', label: 'Thời điểm', width: '180px' },
  { key: 'modelName', label: 'Chuyển sang' },
  { key: 'previousModelName', label: 'Từ bản' },
  { key: 'isRollback', label: 'Thao tác', width: '130px' },
  { key: 'activatedBy', label: 'Người thực hiện', width: '180px' }
]
const dictColumns = [
  { key: 'version', label: 'Phiên bản' },
  { key: 'conceptCount', label: 'Số mã', width: '120px' },
  { key: 'createdAt', label: 'Ngày nhập', width: '140px' }
]

const models = ref([])
const server = ref(null)
const activations = ref([])
const dictionaries = ref([])
const loading = ref(false)
const showArchived = ref(false)
const running = ref('') // thao tác đang chạy, dạng 'activate:<id>'; khóa các nút khác để không đổi mô hình chồng nhau
const busy = computed(() => !!running.value)

const activeModel = computed(() => models.value.find(m => m.isActive))
const visibleModels = computed(() => models.value.filter(m => showArchived.value || !m.isArchived))
const canRollback = computed(() => !!activeModel.value
  && activations.value.some(a => a.modelName === activeModel.value.name && a.previousModelName))

const serverAlert = computed(() => {
  const s = server.value
  if (!s.configured || !s.reachable) return { variant: 'danger', text: `AI server: ${s.message}.` }
  if (s.inSync === false) return { variant: 'danger', text: `${s.message}.` }
  if (s.message) return { variant: 'warning', text: `${s.message}.` }
  if (s.inSync) return { variant: 'success', text: 'AI server đang chạy đúng mô hình này.' }
  return { variant: 'info', text: `AI server đang chạy: ${s.loadedModel || 'chưa nạp mô hình'}.` }
})

const serverRows = computed(() => (server.value?.models || []).map(m => ({
  ...m,
  id: m.name,
  registered: models.value.some(v => v.modelKey === m.name && v.sha256 === m.sha256 && !v.isArchived)
})))
const registerOptions = computed(() => serverRows.value.filter(m => !m.error && !m.registered)
  .map(m => ({ value: m.name, label: `${m.name} (${typeLabel(m.type)}, ${m.vocabSize ?? '?'} mã)` })))
const dictionaryOptions = computed(() => dictionaries.value.map(d => ({ value: d.version, label: `${d.version} (${d.conceptCount} mã)` })))

const typeLabel = (type) => TYPE_LABELS[type] || type || 'Không rõ loại'
const metricText = (row) => METRICS.slice(0, 4).filter(m => row[m.key] != null).map(m => `${m.label} ${row[m.key]}`).join(', ')

const load = async () => {
  loading.value = true
  // Từng phần lỗi riêng: AI server chậm hoặc thiếu quyền xem lịch sử không làm trống cả trang
  const [list, status, history, dicts] = await Promise.allSettled([
    modelService.getModels({ pageSize: 100 }),
    modelService.getServerStatus(),
    modelService.getActivations(),
    modelService.getDictionaries()
  ])
  if (list.status === 'fulfilled') models.value = list.value?.items || []
  else toast.error('Không tải được danh sách mô hình: ' + list.reason.message)
  server.value = status.status === 'fulfilled'
    ? status.value
    : { configured: true, reachable: false, message: status.reason.message, models: [] }
  if (history.status === 'fulfilled') activations.value = (history.value || []).map((h, i) => ({ ...h, id: i + 1 }))
  if (dicts.status === 'fulfilled') dictionaries.value = dicts.value || []
  loading.value = false
}

/** Chạy một thao tác, báo lỗi và tải lại dữ liệu; trả về kết quả hoặc undefined khi lỗi */
const run = async (key, action, errorPrefix) => {
  running.value = key
  let result
  try {
    result = (await action()) ?? true
  } catch (err) {
    messageBox.error(`${errorPrefix}: ${err.message}`)
  }
  await load()
  running.value = ''
  return result
}

const afterSwitch = async (result) => {
  if (!result) return
  const { model, warning } = result
  if (warning) await messageBox.show({ type: 'warning', title: `Đã kích hoạt "${model.name}"`, message: warning })
  else toast.success(`Đã chuyển sang "${model.name}"`)
  await suggestThreshold(model)
}

/** Mỗi mô hình có thang điểm riêng nên ngưỡng cũ có thể không còn hợp lý */
const suggestThreshold = async (model) => {
  if (model.recommendedThreshold == null) return
  try {
    const policy = await alertPolicyService.getPolicy()
    if (policy.value === model.recommendedThreshold) return
    const ok = await messageBox.confirm(
      `Ngưỡng khuyến nghị của mô hình này là ${model.recommendedThreshold}, ngưỡng đang dùng là ${policy.value}. Đổi sang ngưỡng khuyến nghị?`,
      { title: 'Ngưỡng cảnh báo', confirmText: 'Đổi ngưỡng', confirmType: 'primary' })
    if (!ok) return
    await alertPolicyService.updatePolicy({ mode: 'Threshold', value: model.recommendedThreshold, topN: policy.topN })
    toast.success(`Đã đổi ngưỡng cảnh báo thành ${model.recommendedThreshold}`)
  } catch (err) {
    messageBox.error('Mô hình đã được kích hoạt nhưng chưa đổi được ngưỡng: ' + err.message)
  }
}

const activate = async (row) => {
  const changesDictionary = activeModel.value && activeModel.value.dictionaryVersion !== row.dictionaryVersion
  const message = row.isActive
    ? `Yêu cầu AI server nạp lại "${row.name}"?`
    : `Chuyển hệ thống sang mô hình "${row.name}"?` + (changesDictionary
      ? ` Từ điển sẽ đổi từ ${activeModel.value.dictionaryVersion} sang ${row.dictionaryVersion}, nguồn gửi log phải ánh xạ theo từ điển mới.`
      : '')
  if (!await messageBox.confirm(message, { title: 'Kích hoạt mô hình', confirmText: row.isActive ? 'Nạp lại' : 'Kích hoạt', confirmType: 'primary' })) return
  await afterSwitch(await run(`activate:${row.id}`, () => modelService.activateModel(row.id), 'Không kích hoạt được'))
}

const rollback = async () => {
  if (!await messageBox.confirm(`Dừng dùng "${activeModel.value.name}" và quay về phiên bản chạy ngay trước đó?`,
    { title: 'Quay về bản trước', confirmText: 'Quay về', confirmType: 'primary' })) return
  await afterSwitch(await run('rollback', () => modelService.rollback(), 'Không quay về được'))
}

const check = async (row) => {
  if (await run(`check:${row.id}`, () => modelService.checkModel(row.id), `"${row.name}" không dùng được`))
    toast.success(`"${row.name}" nạp thử thành công`)
}

const toggleArchive = (row) => run(`archive:${row.id}`, () => modelService.setArchived(row.id, !row.isArchived), 'Không cập nhật được')

const remove = async (row) => {
  if (!await messageBox.confirm(`Xóa phiên bản "${row.name}"? Tệp mô hình trên AI server không bị xóa.`, { title: 'Xóa phiên bản', confirmText: 'Xóa' })) return
  if (await run(`delete:${row.id}`, () => modelService.deleteModel(row.id), 'Không xóa được')) toast.success(`Đã xóa "${row.name}"`)
}

// ---- Đăng ký / sửa ----
const formOpen = ref(false)
const saving = ref(false)
const formError = ref('')
const errors = ref({})
const form = ref({})

const emptyForm = () => ({ id: null, name: '', modelKey: '', artPath: '', dictionaryVersion: '', description: '',
  precision: '', recall: '', f1: '', aucRoc: '', recommendedThreshold: '' })

const showForm = (values) => {
  form.value = { ...emptyForm(), ...values }
  errors.value = {}
  formError.value = ''
  formOpen.value = true
}

const openRegisterModal = (serverModel) => {
  const known = dictionaries.value.some(d => d.version === serverModel?.dictionaryVersion)
  showForm(serverModel
    ? { modelKey: serverModel.name, name: serverModel.name.slice(0, 50), dictionaryVersion: known ? serverModel.dictionaryVersion : '' }
    : {})
}

const openEditModal = (row) => showForm({
  id: row.id, name: row.name, description: row.description || '',
  ...Object.fromEntries(METRICS.map(m => [m.key, row[m.key] ?? '']))
})

const submitForm = async () => {
  const f = form.value
  const e = {}
  if (!f.name.trim()) e.name = 'Hãy nhập tên phiên bản'
  if (!f.id) {
    if (server.value?.supportsRegistry && !f.modelKey) e.modelKey = 'Hãy chọn mô hình'
    if (!server.value?.supportsRegistry && !f.artPath.trim()) e.artPath = 'Hãy nhập đường dẫn tệp trọng số'
    if (!f.dictionaryVersion) e.dictionaryVersion = 'Hãy chọn từ điển'
  }
  const numbers = {}
  for (const { key, label } of METRICS) {
    numbers[key] = f[key] === '' ? null : Number(f[key])
    if (numbers[key] !== null && !(numbers[key] >= 0 && numbers[key] <= 1)) e[key] = `${label} phải từ 0 đến 1`
  }
  errors.value = e
  formError.value = ''
  if (Object.keys(e).length) return

  saving.value = true
  try {
    const common = { name: f.name.trim(), description: f.description.trim() || null, ...numbers }
    if (f.id) await modelService.updateModel(f.id, common)
    else await modelService.createModel({
      ...common,
      dictionaryVersion: f.dictionaryVersion,
      ...(server.value?.supportsRegistry ? { modelKey: f.modelKey } : { artPath: f.artPath.trim() })
    })
    formOpen.value = false
    toast.success(f.id ? 'Đã lưu thay đổi' : 'Đã đăng ký phiên bản mới')
    await load()
  } catch (err) {
    // Lỗi kiểm tra dữ liệu của ASP.NET nằm trong data.errors theo từng trường
    const details = Object.values(err.data?.errors || {}).flat()
    formError.value = details.length ? details.join('. ') : err.message
  } finally {
    saving.value = false
  }
}

// ---- Từ điển ----
const dictModalOpen = ref(false)
const dictVersion = ref('')
const dictTemplates = ref([])
const dictError = ref('')
const importing = ref(false)

const readDictionaryFile = async (event) => {
  dictError.value = ''
  dictTemplates.value = []
  const file = event.target.files?.[0]
  if (!file) return
  try {
    const data = JSON.parse(await file.text())
    if (!Array.isArray(data) || data.some(t => typeof t !== 'string')) throw new Error('tệp phải là một mảng chuỗi')
    dictTemplates.value = data
  } catch (err) {
    dictError.value = 'Không đọc được tệp: ' + err.message
  }
}

const importDictionary = async () => {
  importing.value = true
  dictError.value = ''
  try {
    await modelService.createDictionary({ version: dictVersion.value.trim(), templates: dictTemplates.value })
    toast.success(`Đã nhập từ điển "${dictVersion.value.trim()}"`)
    dictVersion.value = ''
    dictTemplates.value = []
    await load()
  } catch (err) {
    dictError.value = err.status === 413
      ? 'Tệp vượt giới hạn của nginx, hãy tăng client_max_body_size (xem DEPLOY.md)'
      : err.message
  } finally {
    importing.value = false
  }
}

onMounted(load)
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

.header-actions {
  display: flex;
  flex-shrink: 0;
  gap: $spacing-2;
}

.row-actions {
  display: flex;
  flex-wrap: wrap;
  gap: $spacing-2;
}

.archived-toggle {
  display: flex;
  align-items: center;
  gap: $spacing-2;
  font-size: $font-sm;
  color: $color-text-secondary;
}

.name-cell {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 4px;
}

.sub-text {
  font-size: $font-xs;
  color: $color-text-secondary;
}

.error-text {
  font-size: $font-xs;
  color: $color-danger;
}

code {
  background-color: $color-bg-base;
  padding: 2px 6px;
  border-radius: $radius-sm;
  font-family: $font-mono;
  font-size: $font-xs;
}

.metric-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
  gap: $spacing-3;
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
