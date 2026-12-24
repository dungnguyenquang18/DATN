import { httpClient } from './httpClient'

export const alertPolicyService = {
  /**
   * Lấy cấu hình chính sách cảnh báo hiện hành
   * @returns {Promise<AlertPolicyDto>} { mode: "Threshold", value: number, causeTopN: number, lastModifiedAt, lastModifiedBy }
   */
  getPolicy: () => {
    return httpClient.get('/api/alert-policy')
  },

  /**
   * Cập nhật chính sách cảnh báo
   * @param {Object} data - { mode: "Threshold", value: number, causeTopN: number }
   * @returns {Promise<AlertPolicyDto>}
   */
  updatePolicy: (data) => {
    return httpClient.put('/api/alert-policy', data)
  }
}
