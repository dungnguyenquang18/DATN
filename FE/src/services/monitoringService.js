import { httpClient } from './httpClient'

export const monitoringService = {
  /**
   * Lấy chu kỳ suy luận hoàn thành gần nhất
   * @returns {Promise<RunDto|null>}
   */
  getLatestRun: () => {
    return httpClient.get('/api/runs/latest')
  },

  /**
   * Lấy danh sách chu kỳ suy luận (mới nhất trước)
   * @param {Object} params - { from, to, status, pageIndex, pageSize }
   * @returns {Promise<Paginated<RunDto>>}
   */
  getRuns: (params = {}) => {
    return httpClient.get('/api/runs', params)
  },

  /**
   * Lấy danh sách cảnh báo của chu kỳ
   * @param {Object} params - { runId, onlyAlerts, search }
   * @returns {Promise<{ run: RunDto|null, items: AlertItemDto[] }>}
   */
  getAlerts: (params = {}) => {
    return httpClient.get('/api/alerts', params)
  },

  /**
   * Chi tiết dự báo kèm danh sách nguyên nhân (mẫu log xếp theo Ct)
   * @param {string} predictionId - Guid
   * @returns {Promise<PredictionDetailDto>}
   */
  getPrediction: (predictionId) => {
    return httpClient.get(`/api/predictions/${predictionId}`)
  },

  /**
   * Tóm tắt thiết bị: thông tin, dự báo gần nhất, số cảnh báo 24h qua, chất lượng dữ liệu
   * @param {string} deviceId - Guid
   * @returns {Promise<DeviceSummaryDto>}
   */
  getDeviceSummary: (deviceId) => {
    return httpClient.get(`/api/devices/${deviceId}`)
  },

  /**
   * Log gần đây của một thiết bị từ MongoDB (mới nhất trước)
   * @param {string} deviceId - Guid
   * @param {Object} params - { from, to, limit }
   * @returns {Promise<DeviceLogDto[]>}
   */
  getDeviceLogs: (deviceId, params = {}) => {
    return httpClient.get(`/api/devices/${deviceId}/logs`, params)
  },

  /**
   * Lịch sử dự báo của một thiết bị theo khoảng thời gian
   * @param {string} deviceId - Guid
   * @param {Object} params - { from, to, pageIndex, pageSize }
   * @returns {Promise<Paginated<DevicePredictionDto>>}
   */
  getDevicePredictions: (deviceId, params = {}) => {
    return httpClient.get(`/api/devices/${deviceId}/predictions`, params)
  },

  /**
   * Chất lượng dữ liệu theo chu kỳ trong khoảng thời gian
   * @param {Object} params - { from, to }
   * @returns {Promise<RunQualityDto[]>}
   */
  getDataQuality: (params = {}) => {
    return httpClient.get('/api/data-quality', params)
  },

  /**
   * Chất lượng dữ liệu theo từng thiết bị trong một chu kỳ
   * @param {string} runId - Guid
   * @returns {Promise<DeviceQualityDto[]>}
   */
  getDeviceQuality: (runId) => {
    return httpClient.get(`/api/data-quality/${runId}/devices`)
  },

  /**
   * Theo dõi dữ liệu đang chảy vào MongoDB (1/5/15 phút)
   */
  getMonitorIngest: () => {
    return httpClient.get('/api/monitor/ingest')
  },

  /**
   * Tổng quan chu kỳ và thiết bị
   */
  getMonitorOverview: () => {
    return httpClient.get('/api/monitor/overview')
  },

  /**
   * Chạy thủ công một chu kỳ suy luận
   * @param {string|null} windowEnd - UTC ISO string (bỏ trống = mới nhất)
   */
  runManualInference: (windowEnd = null) => {
    const query = windowEnd ? { windowEnd } : {}
    return httpClient.post('/api/inference/run', null, query)
  }
}
