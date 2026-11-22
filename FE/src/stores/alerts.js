import { defineStore } from 'pinia'
import { ref, computed } from 'vue'
import { monitoringService } from '@/services/monitoringService'
import { alertPolicyService } from '@/services/alertPolicyService'
import { signalrService } from '@/services/signalrService'

export const useAlertsStore = defineStore('alerts', () => {
  const runs = ref([])
  const latestRun = ref(null)
  const selectedRunId = ref(null)
  const currentRun = ref(null)
  const alerts = ref([])
  const loading = ref(false)
  const search = ref('')
  const onlyAlerts = ref(true)
  const policy = ref(null)

  const activeRun = computed(() => {
    if (currentRun.value) return currentRun.value
    if (selectedRunId.value) {
      return runs.value.find(r => r.id === selectedRunId.value) || latestRun.value
    }
    return latestRun.value
  })

  const highRiskAlertsCount = computed(() => {
    return alerts.value.filter(a => a.isAlert).length
  })

  const policyThreshold = computed(() => {
    if (policy.value?.mode === 'Threshold') {
      return policy.value.value
    }
    if (policy.value?.mode === 'TopN') {
      return null
    }
    return 0.5
  })

  const fetchPolicy = async () => {
    try {
      policy.value = await alertPolicyService.getPolicy()
    } catch (e) {
      // Bỏ qua nếu lỗi
    }
  }

  const fetchRuns = async (forceSelectLatest = false) => {
    try {
      const [runsData, latestData] = await Promise.all([
        monitoringService.getRuns({ pageIndex: 1, pageSize: 50 }),
        monitoringService.getLatestRun()
      ])

      runs.value = runsData?.items || []
      latestRun.value = latestData

      if ((forceSelectLatest || !selectedRunId.value) && latestData?.id) {
        selectedRunId.value = latestData.id
      }
    } catch (err) {
      console.error('Lỗi lấy danh sách chu kỳ:', err)
    }
  }

  const fetchAlerts = async (runId = undefined) => {
    loading.value = true
    try {
      const targetRunId = (runId !== undefined && runId !== null) ? runId : selectedRunId.value

      const res = await monitoringService.getAlerts({
        runId: targetRunId || undefined,
        onlyAlerts: onlyAlerts.value,
        search: search.value || undefined
      })

      currentRun.value = res?.run || null
      alerts.value = res?.items || []
    } catch (err) {
      console.error('Lỗi lấy danh sách cảnh báo:', err)
      alerts.value = []
    } finally {
      loading.value = false
    }
  }

  const selectRun = async (runId) => {
    selectedRunId.value = runId
    await fetchAlerts(runId)
  }

  // Khởi tạo lắng nghe SignalR sự kiện chu kỳ mới
  let unsubscribeSignalR = null
  const initSignalRListener = () => {
    if (unsubscribeSignalR) return
    unsubscribeSignalR = signalrService.onRunCompleted(async (payload) => {
      // Ghi nhớ xem người dùng có đang xem chu kỳ mới nhất TRƯỚC KHI fetch không
      const wasViewingLatest = !selectedRunId.value || selectedRunId.value === latestRun.value?.id
      await fetchRuns()
      // Nếu người dùng đang xem chu kỳ mới nhất hoặc chu kỳ vừa hoàn thành
      if (wasViewingLatest || selectedRunId.value === payload.runId) {
        selectedRunId.value = payload.runId || latestRun.value?.id
        await fetchAlerts(selectedRunId.value)
      } else {
        // Người dùng đang tra cứu chu kỳ lịch sử khác: giữ nguyên chu kỳ đã chọn
        await fetchAlerts(selectedRunId.value)
      }
    })
  }

  return {
    runs,
    latestRun,
    selectedRunId,
    currentRun,
    activeRun,
    alerts,
    loading,
    search,
    onlyAlerts,
    policy,
    policyThreshold,
    highRiskAlertsCount,
    fetchPolicy,
    fetchRuns,
    fetchAlerts,
    selectRun,
    initSignalRListener
  }
})
