import { httpClient } from './httpClient'

export const deviceService = {
  /**
   * Danh sách thiết bị (phân trang, tìm kiếm theo hostname/IP, lọc theo isMonitored)
   * @param {Object} params - { search, isMonitored, pageIndex, pageSize }
   * @returns {Promise<Paginated<DeviceDto>>}
   */
  getDevices: (params = {}) => {
    return httpClient.get('/api/devices', params)
  },

  /**
   * Thêm thiết bị mới
   * @param {Object} data - { externalId, ip, hostname, isMonitored }
   * @returns {Promise<DeviceDto>}
   */
  createDevice: (data) => {
    return httpClient.post('/api/devices', data)
  },

  /**
   * Bật/tắt trạng thái giám sát thiết bị
   * @param {string} id - Guid
   * @param {boolean} isMonitored
   */
  setMonitored: (id, isMonitored) => {
    return httpClient.patch(`/api/devices/${id}`, { isMonitored })
  },

  /**
   * Danh sách khóa API của thiết bị (không lộ khóa gốc)
   * @param {string} deviceId - Guid
   * @returns {Promise<DeviceApiKeyDto[]>}
   */
  getDeviceKeys: (deviceId) => {
    return httpClient.get(`/api/devices/${deviceId}/keys`)
  },

  /**
   * Tạo khóa API mới cho thiết bị. Lưu ý: trường key chỉ trả về 1 lần duy nhất!
   * @param {string} deviceId - Guid
   * @param {Object} data - { name, expiresInDays }
   * @returns {Promise<DeviceApiKeyCreatedDto>}
   */
  createDeviceKey: (deviceId, data = {}) => {
    return httpClient.post(`/api/devices/${deviceId}/keys`, data)
  },

  /**
   * Thu hồi khóa API của thiết bị
   * @param {string} deviceId - Guid
   * @param {string} keyId - Guid
   */
  revokeDeviceKey: (deviceId, keyId) => {
    return httpClient.delete(`/api/devices/${deviceId}/keys/${keyId}`)
  }
}
