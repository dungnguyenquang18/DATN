import { httpClient } from './httpClient'

export const modelService = {
  /**
   * Danh sách phiên bản mô hình (phân trang)
   * @param {Object} params - { search, pageIndex, pageSize }
   * @returns {Promise<Paginated<ModelVersionDto>>}
   */
  getModels: (params = {}) => httpClient.get('/api/models', params),

  /**
   * Tình trạng AI server: mô hình đang chạy, các mô hình có sẵn, có khớp bản kích hoạt không
   * @returns {Promise<{configured, reachable, supportsRegistry, loadedModel, loadedFile, inSync, message, models}>}
   */
  getServerStatus: () => httpClient.get('/api/models/server'),

  /** Lịch sử kích hoạt: [{ modelName, previousModelName, isRollback, activatedAt, activatedBy }] */
  getActivations: () => httpClient.get('/api/models/activations'),

  /**
   * Đăng ký phiên bản mô hình mới (chưa kích hoạt)
   * @param {Object} data - { name, modelKey, dictionaryVersion, description, recommendedThreshold }; dùng artPath thay modelKey khi AI server chưa quản lý nhiều mô hình
   */
  createModel: (data) => httpClient.post('/api/models', data),

  /**
   * Đẩy tệp mô hình lên AI server, sau đó đăng ký bằng createModel với modelKey là tên trả về
   * @param {string} name - tên thư mục trên AI server
   * @param {File[]} files - trọng số (.safetensors, .npz) và các tệp .json đi kèm
   */
  uploadModel: (name, files) => {
    const body = new FormData()
    body.append('name', name)
    files.forEach(f => body.append('files', f, f.name))
    return httpClient.post('/api/models/upload', body)
  },

  /** Sửa tên, mô tả, chỉ số, ngưỡng khuyến nghị */
  updateModel: (id, data) => httpClient.put(`/api/models/${id}`, data),

  /** Xóa bản chưa từng sử dụng */
  deleteModel: (id) => httpClient.delete(`/api/models/${id}`),

  setArchived: (id, isArchived) => httpClient.post(`/api/models/${id}/archive`, { isArchived }),

  /** AI server nạp thử, không đổi bản đang phục vụ */
  checkModel: (id) => httpClient.post(`/api/models/${id}/check`),

  /**
   * Nạp trên AI server rồi kích hoạt (các bản khác tự động tắt)
   * @returns {Promise<{model: ModelVersionDto, warning: string|null}>}
   */
  activateModel: (id) => httpClient.post(`/api/models/${id}/activate`),

  /** Quay về phiên bản chạy ngay trước đó */
  rollback: () => httpClient.post('/api/models/rollback'),

  /** Các phiên bản từ điển: [{ version, conceptCount, createdAt }] */
  getDictionaries: () => httpClient.get('/api/dictionaries'),

  /** Nhập từ điển mới: { version, templates: string[] }, vị trí trong mảng là mã khái niệm */
  createDictionary: (data) => httpClient.post('/api/dictionaries', data)
}
