/**
 * HTTP Client with automatic cookie credentials and 401 refresh token handling
 */

const API_BASE_URL = import.meta.env.VITE_API_BASE_URL || ''

let isRefreshing = false
let refreshSubscribers = []

function subscribeTokenRefresh(cb) {
  refreshSubscribers.push(cb)
}

function onRefreshed() {
  refreshSubscribers.forEach(cb => cb())
  refreshSubscribers = []
}

function onRefreshFailed() {
  refreshSubscribers = []
}

async function request(endpoint, options = {}) {
  const url = endpoint.startsWith('http') ? endpoint : `${API_BASE_URL}${endpoint}`

  const defaultHeaders = {
    'Accept': 'application/json',
  }

  if (options.body && !(options.body instanceof FormData)) {
    defaultHeaders['Content-Type'] = 'application/json'
  }

  const config = {
    ...options,
    credentials: 'include', // Bắt buộc để trình duyệt tự gửi và nhận HttpOnly cookies
    headers: {
      ...defaultHeaders,
      ...options.headers
    }
  }

  if (config.body && typeof config.body === 'object' && !(config.body instanceof FormData)) {
    config.body = JSON.stringify(config.body)
  }

  let response
  try {
    response = await fetch(url, config)
  } catch (networkError) {
    throw new Error('Không thể kết nối đến máy chủ backend. Vui lòng kiểm tra kết nối mạng.')
  }

  // Xử lý 401 Unauthorized (ngoại trừ chính api sign-in, refresh-token hoặc users/me khi xác thực nền)
  if (response.status === 401 && !endpoint.includes('/sign-in') && !endpoint.includes('/refresh-token') && !endpoint.includes('/users/me')) {
    if (!isRefreshing) {
      isRefreshing = true
      try {
        const refreshRes = await fetch(`${API_BASE_URL}/api/users/refresh-token`, {
          method: 'POST',
          credentials: 'include',
          headers: { 'Accept': 'application/json' }
        })

        if (refreshRes.ok) {
          isRefreshing = false
          onRefreshed()
          // Thử lại request ban đầu
          return request(endpoint, options)
        } else {
          isRefreshing = false
          onRefreshFailed()
          window.dispatchEvent(new CustomEvent('auth:expired'))
          throw new Error('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.')
        }
      } catch (err) {
        isRefreshing = false
        onRefreshFailed()
        window.dispatchEvent(new CustomEvent('auth:expired'))
        throw err
      }
    } else {
      // Đang có một request khác gọi refresh-token, chờ kết quả
      return new Promise((resolve, reject) => {
        subscribeTokenRefresh(async () => {
          try {
            const retryRes = await request(endpoint, options)
            resolve(retryRes)
          } catch (retryErr) {
            reject(retryErr)
          }
        })
      })
    }
  }

  // Xử lý 204 No Content
  if (response.status === 204) {
    return null
  }

  // Parse JSON response nếu có
  const contentType = response.headers.get('content-type')
  let data = null
  if (contentType && contentType.includes('application/json')) {
    data = await response.json()
  } else {
    data = await response.text()
  }

  if (!response.ok) {
    let errorMsg = 'Yêu cầu không thành công'
    if (data && typeof data === 'object') {
      errorMsg = data.userMsg || data.message || data.devMsg || data.error || data.title || (typeof data === 'string' ? data : JSON.stringify(data))
    } else if (typeof data === 'string' && data.trim()) {
      errorMsg = data
    }
    const error = new Error(errorMsg)
    error.status = response.status
    error.data = data
    throw error
  }

  return data
}

export const httpClient = {
  get: (endpoint, queryParams) => {
    let url = endpoint
    if (queryParams && Object.keys(queryParams).length > 0) {
      const sp = new URLSearchParams()
      for (const [key, value] of Object.entries(queryParams)) {
        if (value !== null && value !== undefined && value !== '') {
          sp.append(key, value)
        }
      }
      const qs = sp.toString()
      if (qs) {
        url += (url.includes('?') ? '&' : '?') + qs
      }
    }
    return request(url, { method: 'GET' })
  },
  post: (endpoint, body) => request(endpoint, { method: 'POST', body }),
  put: (endpoint, body) => request(endpoint, { method: 'PUT', body }),
  patch: (endpoint, body) => request(endpoint, { method: 'PATCH', body }),
  delete: (endpoint, body) => request(endpoint, { method: 'DELETE', body })
}
