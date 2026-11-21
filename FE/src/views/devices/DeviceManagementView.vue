<template>
  <div class="devices-view">
    <div class="view-header">
      <div class="header-titles">
        <h2 class="view-title">Quản Lý Danh Sách Thiết Bị Mạng Lõi</h2>
        <p class="view-desc">
          Bật/tắt trạng thái giám sát chu kỳ 5 phút và quản lý khóa API gửi log (X-Api-Key) cho từng thiết bị
        </p>
      </div>

      <div class="header-actions">
        <BaseButton variant="primary" size="md" @click="openAddModal">
          <template #icon>
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <line x1="12" y1="5" x2="12" y2="19"></line>
              <line x1="5" y1="12" x2="19" y2="12"></line>
            </svg>
          </template>
          Thêm thiết bị mới
        </BaseButton>
      </div>
    </div>

    <!-- Devices Table Card -->
    <BaseCard title="Danh Sách Thiết Bị Đang Giám Sát" subtitle="Các Router Core, Switch Aggregation và Gateway trong hệ thống">
      <template #actions>
        <div class="card-filters">
          <BaseInput
            v-model="searchQuery"
            placeholder="Tìm theo hostname hoặc IP..."
            style="width: 280px;"
            @update:model-value="onSearch"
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

      <BaseTable
        :columns="deviceColumns"
        :data="devices"
        :loading="loading"
        :server-side="true"
        :total="totalItems"
        v-model:current-page="pageIndex"
        v-model:page-size="pageSize"
        @page-change="onPageChange"
        @size-change="onPageSizeChange"
        empty-text="Không tìm thấy thiết bị nào"
      >
        <template #externalId="{ row }">
          <span class="font-mono text-muted">#{{ row.externalId }}</span>
        </template>

        <template #hostname="{ row }">
          <span class="device-name font-bold">{{ row.hostname }}</span>
        </template>

        <template #ip="{ row }">
          <span class="font-mono font-medium">{{ row.ip }}</span>
        </template>

        <template #isMonitored="{ row }">
          <div class="toggle-wrap">
            <button
              :class="['toggle-switch', { 'is-active': row.isMonitored }]"
              @click="toggleMonitoring(row)"
              :disabled="row._toggling"
            >
              <span class="toggle-slider"></span>
            </button>
            <span :class="['toggle-label', row.isMonitored ? 'text-success' : 'text-muted']">
              {{ row.isMonitored ? 'Đang giám sát' : 'Tạm dừng' }}
            </span>
          </div>
        </template>

        <template #actions="{ row }">
          <div class="table-actions">
            <BaseButton variant="secondary" size="sm" @click="openKeysModal(row)">
              Khóa API
            </BaseButton>
            <BaseButton variant="outline" size="sm" @click="goToHistory(row.id)">
              Lịch sử
            </BaseButton>
          </div>
        </template>
      </BaseTable>
    </BaseCard>

    <!-- Modal Thêm Thiết Bị Mới -->
    <BaseModal
      v-model="addModalOpen"
      title="Đăng Ký Thiết Bị Mạng Mới"
      subtitle="Nhập thông tin định danh để đưa thiết bị vào danh sách giám sát"
    >
      <form @submit.prevent="saveNewDevice" class="modal-form" novalidate>
        <!-- Thông báo lỗi chung nếu không thuộc về ô input cụ thể -->
        <BaseAlert v-if="addError" variant="danger" :closable="true" @close="addError = ''">
          {{ addError }}
        </BaseAlert>

        <BaseInput
          v-model.number="newDevice.externalId"
          type="number"
          label="Mã thiết bị nguồn (External ID)"
          placeholder="Ví dụ: 101"
          required
          :error="externalIdError"
          @update:model-value="externalIdError = ''"
        />

        <BaseInput
          v-model="newDevice.hostname"
          label="Tên thiết bị (Hostname)"
          placeholder="Ví dụ: core-sw-01 hoặc CR-HNI-01"
          required
          :error="hostnameError"
          @update:model-value="hostnameError = ''"
        />

        <BaseInput
          v-model="newDevice.ip"
          label="Địa chỉ IP quản trị"
          placeholder="Ví dụ: 10.0.0.11"
          required
          :error="ipError"
          @update:model-value="ipError = ''"
        />

        <div class="checkbox-field">
          <label>
            <input type="checkbox" v-model="newDevice.isMonitored" />
            <span>Kích hoạt giám sát ngay sau khi tạo</span>
          </label>
        </div>

        <div class="modal-buttons">
          <BaseButton variant="secondary" type="button" @click="addModalOpen = false">Hủy</BaseButton>
          <BaseButton variant="primary" type="submit" :loading="saving">Lưu thiết bị</BaseButton>
        </div>
      </form>
    </BaseModal>

    <!-- Modal Quản Lý Khóa API Thiết Bị -->
    <BaseModal
      v-model="keysModalOpen"
      :title="`Khóa API: ${currentDeviceForKeys?.hostname}`"
      :subtitle="`Dùng cho thiết bị gửi log qua POST /api/ingest/logs (Header: X-Api-Key)`"
      width="700px"
    >
      <div class="keys-modal-body">
        <!-- New Generated Key Alert -->
        <BaseAlert
          v-if="newlyCreatedRawKey"
          variant="warning"
          title="LƯU Ý QUAN TRỌNG: Khóa chỉ hiển thị một lần duy nhất!"
        >
          <div class="raw-key-box">
            <code>{{ newlyCreatedRawKey }}</code>
            <BaseButton size="sm" variant="secondary" @click="copyKey(newlyCreatedRawKey)">
              Sao chép
            </BaseButton>
          </div>
        </BaseAlert>

        <!-- Create Key Form -->
        <div class="create-key-box">
          <h4>Tạo khóa API mới</h4>
          <div class="create-key-row">
            <BaseInput v-model="newKeyName" placeholder="Tên gợi nhớ (ví dụ: Logstash Agent 1)" style="flex: 1;" />
            <BaseInput v-model.number="newKeyDays" type="number" placeholder="Hạn dùng (ngày)" style="width: 140px;" />
            <BaseButton variant="primary" size="md" :loading="generatingKey" @click="generateKey">
              Tạo khóa
            </BaseButton>
          </div>
        </div>

        <!-- Existing Keys Table -->
        <h4>Danh sách khóa hiện có</h4>
        <BaseTable
          :columns="keyColumns"
          :data="deviceKeys"
          :loading="loadingKeys"
          :pagination="false"
          empty-text="Chưa có khóa API nào cho thiết bị này"
        >
          <template #prefix="{ row }">
            <span class="font-mono"><code>{{ row.prefix }}...</code></span>
          </template>

          <template #createdAt="{ row }">
            <span class="font-mono">{{ formatDateTimeVN(row.createdAt, 'date') }}</span>
          </template>

          <template #isActive="{ row }">
            <BaseBadge :variant="row.isActive ? 'success' : 'neutral'">
              {{ row.isActive ? 'Đang hiệu lực' : 'Đã thu hồi' }}
            </BaseBadge>
          </template>

          <template #actions="{ row }">
            <BaseButton
              v-if="row.isActive"
              variant="ghost"
              size="sm"
              class="text-danger"
              @click="revokeKey(row.id)"
            >
              Thu hồi
            </BaseButton>
            <span v-else class="text-muted text-xs">-</span>
          </template>
        </BaseTable>
      </div>

      <template #footer>
        <BaseButton variant="secondary" @click="keysModalOpen = false">Đóng</BaseButton>
      </template>
    </BaseModal>
  </div>
</template>

<script setup>
import { ref, watch, onMounted } from 'vue'
import { useRouter } from 'vue-router'
import { deviceService } from '@/services/deviceService'
import { formatDateTimeVN } from '@/utils/date'
import BaseCard from '@/components/base/BaseCard.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseInput from '@/components/base/BaseInput.vue'
import BaseTable from '@/components/base/BaseTable.vue'
import BaseBadge from '@/components/base/BaseBadge.vue'
import BaseModal from '@/components/base/BaseModal.vue'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BasePagination from '@/components/base/BasePagination.vue'
import BaseMessageBox from '@/components/base/BaseMessageBox.vue'
import { messageBox } from '@/services/messageBox'
import { toast } from '@/services/toast'

const router = useRouter()
const devices = ref([])
const allExistingDevices = ref([])
const loading = ref(false)
const searchQuery = ref('')
const pageIndex = ref(1)
const pageSize = ref(20)
const totalItems = ref(0)

const addModalOpen = ref(false)
const saving = ref(false)
const addError = ref('')
const externalIdError = ref('')
const hostnameError = ref('')
const ipError = ref('')
const newDevice = ref({
  externalId: 1,
  hostname: '',
  ip: '',
  isMonitored: true
})

// Khóa API state
const keysModalOpen = ref(false)
const currentDeviceForKeys = ref(null)
const deviceKeys = ref([])
const loadingKeys = ref(false)
const generatingKey = ref(false)
const newKeyName = ref('')
const newKeyDays = ref(null)
const newlyCreatedRawKey = ref('')

const deviceColumns = [
  { key: 'externalId', label: 'ID', width: '80px' },
  { key: 'hostname', label: 'Tên thiết bị (Hostname)', width: '250px' },
  { key: 'ip', label: 'Địa chỉ IP', width: '180px' },
  { key: 'isMonitored', label: 'Giám sát suy luận', width: '180px' },
  { key: 'actions', label: 'Thao tác', width: '200px', align: 'center' }
]

const keyColumns = [
  { key: 'name', label: 'Tên khóa' },
  { key: 'prefix', label: 'Tiền tố', width: '130px' },
  { key: 'createdAt', label: 'Ngày tạo', width: '130px' },
  { key: 'isActive', label: 'Trạng thái', width: '130px' },
  { key: 'actions', label: 'Thao tác', width: '100px', align: 'center' }
]

const fetchDevices = async () => {
  loading.value = true
  try {
    const res = await deviceService.getDevices({
      search: searchQuery.value.trim() || undefined,
      pageIndex: pageIndex.value,
      pageSize: pageSize.value
    })
    devices.value = res?.items || []
    totalItems.value = res?.totalItems || 0
  } catch (err) {
    console.error('Lỗi nạp danh sách thiết bị:', err)
  } finally {
    loading.value = false
  }
}

let searchTimer = null
const onSearch = () => {
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    pageIndex.value = 1
    fetchDevices()
  }, 350)
}

const onPageChange = (newPage) => {
  pageIndex.value = newPage
  fetchDevices()
}

const onPageSizeChange = (newSize) => {
  pageSize.value = newSize
  pageIndex.value = 1
  fetchDevices()
}

const toggleMonitoring = async (row) => {
  row._toggling = true
  try {
    const nextState = !row.isMonitored
    await deviceService.setMonitored(row.id, nextState)
    row.isMonitored = nextState
    toast.success(`Đã ${nextState ? 'kích hoạt' : 'tắt'} giám sát thiết bị ${row.hostname}`)
  } catch (err) {
    messageBox.error('Không thể thay đổi trạng thái giám sát: ' + (err.message || 'Lỗi server'))
  } finally {
    row._toggling = false
  }
}

const loadAllDevicesForValidation = async () => {
  try {
    const res = await deviceService.getDevices({
      pageIndex: 1,
      pageSize: 1000
    })
    allExistingDevices.value = res?.items || []
  } catch (err) {
    console.error('Lỗi nạp toàn bộ danh sách thiết bị để kiểm tra trùng lặp:', err)
  }
}

watch(() => newDevice.value.externalId, () => {
  externalIdError.value = ''
})
watch(() => newDevice.value.hostname, () => {
  hostnameError.value = ''
})
watch(() => newDevice.value.ip, () => {
  ipError.value = ''
})

const openAddModal = () => {
  loadAllDevicesForValidation()
  const list = allExistingDevices.value.length ? allExistingDevices.value : devices.value
  newDevice.value = {
    externalId: (list.length ? Math.max(...list.map(d => Number(d.externalId) || 0)) + 1 : 1),
    hostname: '',
    ip: '',
    isMonitored: true
  }
  addError.value = ''
  externalIdError.value = ''
  hostnameError.value = ''
  ipError.value = ''
  addModalOpen.value = true
}

const saveNewDevice = async () => {
  addError.value = ''
  externalIdError.value = ''
  hostnameError.value = ''
  ipError.value = ''

  let hasClientError = false
  const existingList = allExistingDevices.value.length ? allExistingDevices.value : devices.value

  // 1. Validate External ID (Trường 1 từ trên xuống)
  if (newDevice.value.externalId === null || newDevice.value.externalId === undefined || newDevice.value.externalId === '') {
    externalIdError.value = 'Vui lòng nhập mã thiết bị nguồn (External ID)'
    hasClientError = true
  } else {
    const extId = Number(newDevice.value.externalId)
    if (isNaN(extId) || extId <= 0 || !Number.isInteger(extId)) {
      externalIdError.value = 'Mã thiết bị phải là số nguyên dương lớn hơn 0'
      hasClientError = true
    } else if (existingList.some(d => Number(d.externalId) === extId)) {
      externalIdError.value = 'Mã thiết bị nguồn (External ID) đã tồn tại trong hệ thống'
      hasClientError = true
    }
  }

  // 2. Validate Hostname (Trường 2 từ trên xuống)
  const hostVal = newDevice.value.hostname ? newDevice.value.hostname.trim() : ''
  if (!hostVal) {
    hostnameError.value = 'Vui lòng nhập tên thiết bị (Hostname)'
    hasClientError = true
  } else if (existingList.some(d => d.hostname && d.hostname.trim().toLowerCase() === hostVal.toLowerCase())) {
    hostnameError.value = 'Tên thiết bị (Hostname) đã tồn tại trong hệ thống'
    hasClientError = true
  }

  // 3. Validate IP (Trường 3 từ trên xuống)
  const ipVal = newDevice.value.ip ? newDevice.value.ip.trim() : ''
  if (!ipVal) {
    ipError.value = 'Vui lòng nhập địa chỉ IP quản trị'
    hasClientError = true
  } else {
    const ipv4Regex = /^(25[0-5]|2[0-4]\d|1\d\d|[1-9]?\d)(\.(25[0-5]|2[0-4]\d|1\d\d|[1-9]?\d)){3}$/
    if (!ipv4Regex.test(ipVal)) {
      ipError.value = 'Địa chỉ IP không đúng định dạng IPv4 hợp lệ (ví dụ: 192.168.1.1)'
      hasClientError = true
    } else if (existingList.some(d => d.ip && d.ip.trim() === ipVal)) {
      ipError.value = 'Địa chỉ IP đã tồn tại trong hệ thống'
      hasClientError = true
    }
  }

  // Dừng lại và báo đồng thời tất cả các trường có lỗi (từ trên xuống dưới)
  if (hasClientError) return

  saving.value = true
  try {
    await deviceService.createDevice({
      externalId: Number(newDevice.value.externalId),
      hostname: hostVal,
      ip: ipVal,
      isMonitored: Boolean(newDevice.value.isMonitored)
    })
    addModalOpen.value = false
    await Promise.all([fetchDevices(), loadAllDevicesForValidation()])
    toast.success('Đăng ký thiết bị mạng mới thành công!')
  } catch (err) {
    const data = err.data || {}
    const msg = err.message || 'Lỗi khi lưu thiết bị mới'
    const lower = msg.toLowerCase()

    // Bắt cấu trúc lỗi từ Dictionary (nếu Backend trả về nhiều lỗi một lúc)
    if (data.errors && typeof data.errors === 'object') {
      let matched = false
      if (data.errors.ExternalId || data.errors.externalId) {
        externalIdError.value = [].concat(data.errors.ExternalId || data.errors.externalId).join(', ')
        matched = true
      }
      if (data.errors.Hostname || data.errors.hostname) {
        hostnameError.value = [].concat(data.errors.Hostname || data.errors.hostname).join(', ')
        matched = true
      }
      if (data.errors.Ip || data.errors.ip) {
        ipError.value = [].concat(data.errors.Ip || data.errors.ip).join(', ')
        matched = true
      }
      if (matched) return
    }

    // Nếu Backend trả về message chuỗi duy nhất, ưu tiên map theo thứ tự từ trên xuống
    if (lower.includes('external') || lower.includes('mã thiết bị') || lower.includes('mã nguồn')) {
      externalIdError.value = msg
    } else if (lower.includes('hostname') || lower.includes('tên thiết bị')) {
      hostnameError.value = msg
    } else if (lower.includes('ip') || lower.includes('địa chỉ ip')) {
      ipError.value = msg
    } else {
      addError.value = msg
    }
  } finally {
    saving.value = false
  }
}

const openKeysModal = async (device) => {
  currentDeviceForKeys.value = device
  newlyCreatedRawKey.value = ''
  newKeyName.value = ''
  newKeyDays.value = null
  keysModalOpen.value = true
  await fetchKeys(device.id)
}

const fetchKeys = async (deviceId) => {
  loadingKeys.value = true
  try {
    deviceKeys.value = await deviceService.getDeviceKeys(deviceId)
  } catch (err) {
    messageBox.error('Lỗi lấy danh sách khóa API: ' + (err.message || 'Lỗi'))
  } finally {
    loadingKeys.value = false
  }
}

const generateKey = async () => {
  if (!currentDeviceForKeys.value) return
  generatingKey.value = true
  try {
    const res = await deviceService.createDeviceKey(currentDeviceForKeys.value.id, {
      name: newKeyName.value.trim() || undefined,
      expiresInDays: newKeyDays.value ? Number(newKeyDays.value) : undefined
    })
    newlyCreatedRawKey.value = res.key
    newKeyName.value = ''
    newKeyDays.value = null
    await fetchKeys(currentDeviceForKeys.value.id)
    toast.success('Tạo khóa API mới thành công!')
  } catch (err) {
    messageBox.error('Không thể tạo khóa API: ' + (err.message || 'Lỗi'))
  } finally {
    generatingKey.value = false
  }
}

const revokeKey = async (keyId) => {
  const confirmed = await messageBox.confirm('Bạn có chắc chắn muốn thu hồi khóa này không?', {
    confirmText: 'Thu hồi',
    confirmType: 'danger'
  })
  if (!confirmed) return

  try {
    await deviceService.revokeDeviceKey(currentDeviceForKeys.value.id, keyId)
    await fetchKeys(currentDeviceForKeys.value.id)
    toast.success('Đã thu hồi khóa API thành công!')
  } catch (err) {
    messageBox.error('Không thể thu hồi khóa: ' + (err.message || 'Lỗi'))
  }
}

const copyKey = async (key) => {
  try {
    await navigator.clipboard.writeText(key)
    toast.success('Đã sao chép khóa API vào clipboard!')
  } catch (e) {
    prompt('Sao chép khóa:', key)
  }
}

const goToHistory = (deviceId) => {
  router.push({ name: 'DeviceHistory', query: { deviceId } })
}

onMounted(() => {
  fetchDevices()
  loadAllDevicesForValidation()
})
</script>

<style lang="scss" scoped>
.devices-view {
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

.toggle-wrap {
  display: flex;
  align-items: center;
  gap: $spacing-3;
}

.toggle-switch {
  width: 40px;
  height: 22px;
  background-color: $color-border;
  border-radius: $radius-full;
  border: none;
  position: relative;
  cursor: pointer;
  transition: background-color 0.2s;
  padding: 0;

  &.is-active {
    background-color: $color-success;

    .toggle-slider {
      transform: translateX(18px);
    }
  }

  &:disabled {
    opacity: 0.6;
    cursor: not-allowed;
  }
}

.toggle-slider {
  position: absolute;
  top: 2px;
  left: 2px;
  width: 18px;
  height: 18px;
  background-color: white;
  border-radius: 50%;
  transition: transform 0.2s;
}

.toggle-label {
  font-size: $font-xs;
  font-weight: $font-weight-medium;
}

.table-actions {
  display: flex;
  align-items: center;
  gap: $spacing-2;
  justify-content: center;
}

.pagination-wrap {
  padding-top: $spacing-4;
  display: flex;
  justify-content: flex-end;
}

.modal-form {
  display: flex;
  flex-direction: column;
  gap: $spacing-4;
}

.checkbox-field {
  label {
    display: flex;
    align-items: center;
    gap: $spacing-2;
    cursor: pointer;
    font-size: $font-sm;
  }
}

.modal-buttons {
  display: flex;
  justify-content: flex-end;
  gap: $spacing-3;
  margin-top: $spacing-3;
}

.keys-modal-body {
  display: flex;
  flex-direction: column;
  gap: $spacing-5;

  h4 {
    font-size: $font-sm;
    font-weight: $font-weight-bold;
    color: $color-text-main;
    margin: 0;
  }
}

.raw-key-box {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: $spacing-3;
  background: #fef3c7;
  padding: $spacing-2 $spacing-3;
  border-radius: $radius-sm;
  margin-top: $spacing-2;

  code {
    font-family: $font-mono;
    font-weight: bold;
    word-break: break-all;
    color: #92400e;
  }
}

.create-key-box {
  background-color: $color-bg-base;
  padding: $spacing-4;
  border-radius: $radius-md;
  display: flex;
  flex-direction: column;
  gap: $spacing-3;
}

.create-key-row {
  display: flex;
  gap: $spacing-3;
  align-items: center;
}
</style>
