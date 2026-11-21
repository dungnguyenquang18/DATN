import * as signalR from '@microsoft/signalr'

const API_BASE_URL = import.meta.env.VITE_API_BASE_URL || ''
const HUB_URL = `${API_BASE_URL}/hubs/monitor`

class SignalRService {
  constructor() {
    this.connection = null
    this.runCompletedHandlers = new Set()
    this.runFailedHandlers = new Set()
    this.isConnected = false
    this.reconnectAttempts = 0
  }

  init() {
    if (this.connection) return

    this.connection = new signalR.HubConnectionBuilder()
      .withUrl(HUB_URL, {
        withCredentials: true // Gửi cookie xác thực cho Hub
      })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(signalR.LogLevel.Warning)
      .build()

    this.connection.on('RunCompleted', (payload) => {
      this.runCompletedHandlers.forEach(handler => {
        try {
          handler(payload)
        } catch (e) {
          console.error('[SignalR] Error in RunCompleted handler:', e)
        }
      })
    })

    this.connection.on('RunFailed', (payload) => {
      this.runFailedHandlers.forEach(handler => {
        try {
          handler(payload)
        } catch (e) {
          console.error('[SignalR] Error in RunFailed handler:', e)
        }
      })
    })

    this.connection.onreconnected(() => {
      this.isConnected = true
      // Gọi lại các handlers để bù dữ liệu đã bỏ lỡ trong lúc ngắt mạng
      this.runCompletedHandlers.forEach(handler => {
        try { handler({ isReconnect: true }) } catch (e) {}
      })
    })

    this.connection.onclose(() => {
      this.isConnected = false
    })
  }

  async start() {
    this.init()
    if (this.connection && this.connection.state === signalR.HubConnectionState.Disconnected) {
      try {
        await this.connection.start()
        this.isConnected = true
      } catch (err) {
        this.isConnected = false
        // Sẽ thử kết nối lại tự động khi người dùng thao tác hoặc sau một khoảng thời gian
      }
    }
  }

  async stop() {
    if (this.connection && this.connection.state !== signalR.HubConnectionState.Disconnected) {
      try {
        await this.connection.stop()
      } catch (err) {
        console.warn('[SignalR] Stop error:', err)
      } finally {
        this.isConnected = false
      }
    }
  }

  onRunCompleted(handler) {
    this.runCompletedHandlers.add(handler)
    return () => this.runCompletedHandlers.delete(handler)
  }

  onRunFailed(handler) {
    this.runFailedHandlers.add(handler)
    return () => this.runFailedHandlers.delete(handler)
  }
}

export const signalrService = new SignalRService()
