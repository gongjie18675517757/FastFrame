import { fileURLToPath, URL } from 'node:url'
import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

/**
 * 后端服务地址（开发代理目标）
 */
const backendTarget = 'http://localhost:62431/'

/**
 * 需要代理到后端的路径
 */
const proxyPaths = ['/api', '/hub', '/swagger', '/hangfire']

const proxy = proxyPaths.reduce((obj, path) => {
  obj[path] = {
    target: backendTarget,
    ws: true,
    changeOrigin: true
  }
  return obj
}, {})

export default defineConfig({
  plugins: [vue()],
  base: '/',
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url))
    }
  },
  server: {
    host: '0.0.0.0',
    port: 8081,
    proxy
  },
  build: {
    outDir: 'dist',
    assetsDir: 'static',
    chunkSizeWarningLimit: 1000,
    rollupOptions: {
      output: {
        manualChunks(id) {
          if (!id.includes('node_modules')) return
          if (id.includes('@logicflow')) return 'logicflow'
          if (id.includes('vuetify')) return 'vuetify'
          if (id.includes('/vue/') || id.includes('vue-router') || id.includes('vuex') || id.includes('@vue/')) return 'vue'
          return 'vendor'
        }
      }
    }
  },
  css: {
    preprocessorOptions: {
      stylus: {
        compress: false
      }
    }
  },
  define: {
    __VUE_OPTIONS_API__: true,
    __VUE_PROD_DEVTOOLS__: false,
    __VUE_PROD_HYDRATION_MISMATCH_DETAILS__: false
  }
})
