import { defineStore } from 'pinia'
import { ref } from 'vue'
import { alertPolicyService } from '@/services/alertPolicyService'

export const useConfigStore = defineStore('config', () => {
  const policy = ref({
    mode: 'Threshold',
    value: 0.65,
    causeTopN: 5,
    lastModifiedAt: null,
    lastModifiedBy: null
  })
  const loading = ref(false)
  const error = ref('')

  const fetchPolicy = async () => {
    loading.value = true
    error.value = ''
    try {
      const data = await alertPolicyService.getPolicy()
      policy.value = data
      return data
    } catch (err) {
      error.value = err.message || 'Không thể lấy thông tin chính sách'
      throw err
    } finally {
      loading.value = false
    }
  }

  const savePolicy = async (newPolicy) => {
    loading.value = true
    error.value = ''
    try {
      const updated = await alertPolicyService.updatePolicy({
        mode: newPolicy.mode,
        value: Number(newPolicy.value),
        causeTopN: Number(newPolicy.causeTopN)
      })
      policy.value = updated
      return updated
    } catch (err) {
      error.value = err.message || 'Cập nhật chính sách thất bại'
      throw err
    } finally {
      loading.value = false
    }
  }

  return {
    policy,
    loading,
    error,
    fetchPolicy,
    savePolicy
  }
})
