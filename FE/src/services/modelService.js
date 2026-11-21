import { httpClient } from './httpClient'

export const modelService = {
  /**
   * Danh sách phiên bản mô hình (phân trang)
   * @param {Object} params - { search, pageIndex, pageSize }
   * @returns {Promise<Paginated<ModelVersionDto>>}
   */
  getModels: (params = {}) => {
    return httpClient.get('/api/models', params)
  },

  /**
   * Đăng ký phiên bản mô hình mới (chưa kích hoạt)
   * @param {Object} data - { name, artPath, lgbmPath, combineWeight, dictionaryVersion }
   * @returns {Promise<ModelVersionDto>}
   */
  createModel: (data) => {
    return httpClient.post('/api/models', data)
  },

  /**
   * Kích hoạt một phiên bản mô hình (các bản khác tự động tắt)
   * @param {string} id - Guid
   */
  activateModel: (id) => {
    return httpClient.post(`/api/models/${id}/activate`)
  }
}
