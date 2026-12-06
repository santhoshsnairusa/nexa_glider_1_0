import { resolve } from 'node:path'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  base: process.env.VITE_APP_BASE_PATH || '/',
  plugins: [
    react(),
    {
      name: 'public-products-view-routes',
      configureServer(server) {
        server.middlewares.use((req, _res, next) => {
          if (req.url && /^\/products\/(listview|cardview)\/?(\?.*)?$/i.test(req.url)) {
            const queryIdx = req.url.indexOf('?')
            const query = queryIdx >= 0 ? req.url.slice(queryIdx) : ''
            req.url = `/products/index.html${query}`
          }
          next()
        })
      },
    },
  ],
  experimental: {
    renderBuiltUrl(filename, { hostId, hostType }) {
      if (hostType === 'html' && hostId.replace(/\\/g, '/').endsWith('products/index.html')) {
        return `../${filename.replace(/^\/+/, '')}`
      }
      return { relative: false }
    },
  },
  build: {
    rollupOptions: {
      input: {
        main: resolve(import.meta.dirname, 'index.html'),
        products: resolve(import.meta.dirname, 'products/index.html'),
      },
    },
  },
  server: {
    proxy: {
      '/app-manager': {
        target: 'http://localhost:3003',
        changeOrigin: true,
        rewrite: (path) => `/admin/apps${path.replace(/^\/app-manager/, '')}`,
      },
      '/service-api': {
        target: 'http://localhost:5080',
        changeOrigin: true,
        rewrite: (path) => path.replace(/^\/service-api/, ''),
      },
    },
  },
  test: {
    environment: 'jsdom',
    setupFiles: './src/test/setup.ts',
  },
})
