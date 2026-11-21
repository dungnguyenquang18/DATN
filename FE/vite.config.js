import { defineConfig, loadEnv } from 'vite'
import vue from '@vitejs/plugin-vue'
import path from 'path'

// https://vitejs.dev/config/
export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '')
  const backendUrl = env.VITE_BACKEND_URL || 'http://127.0.0.1:5125'

  return {
    plugins: [vue()],
    resolve: {
      alias: {
        '@': path.resolve(__dirname, './src'),
      },
    },
    css: {
      preprocessorOptions: {
        scss: {
          additionalData: `@use "@/assets/styles/_variables.scss" as *; @use "@/assets/styles/_mixins.scss" as *;`
        }
      }
    },
    server: {
      host: '0.0.0.0',
      port: 3000,
      proxy: {
        '/api': {
          target: backendUrl,
          changeOrigin: true,
          secure: false,
          cookieDomainRewrite: 'localhost',
          configure: (proxy) => {
            proxy.on('proxyRes', (proxyRes) => {
              const sc = proxyRes.headers['set-cookie']
              if (sc) {
                // Bỏ cờ Secure khi chạy local HTTP để cookie lưu được trên trình duyệt
                proxyRes.headers['set-cookie'] = sc.map(c => c.replace(/;\s*Secure/gi, ''))
              }
            })
          }
        },
        '/hubs': {
          target: backendUrl,
          changeOrigin: true,
          ws: true,
          secure: false,
          cookieDomainRewrite: 'localhost'
        }
      }
    }
  }
})
