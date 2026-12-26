import { defineConfig } from 'vite'
import preact from '@preact/preset-vite'
import { resolve } from 'node:path'

const here = import.meta.dirname
// One code base, three apps: `--mode customer|captain|admin` picks the folder.
export default defineConfig(({ mode }) => {
  const app = ['customer', 'captain', 'admin'].includes(mode) ? mode : 'customer'
  return {
    root: resolve(here, app), base: './', publicDir: resolve(here, 'public'), plugins: [preact()],
    resolve: { alias: { '@shared': resolve(here, 'shared') } },
    server: { port: { customer: 5181, captain: 5182, admin: 5183 }[app], proxy: { '/api': 'http://localhost:5080', '/uploads': 'http://localhost:5080', '/live': { target: 'http://localhost:5080', ws: true } } },
    build: { outDir: resolve(here, '../backend/src/Zowada.Api/wwwroot', app), emptyOutDir: true, target: 'chrome87', cssTarget: 'chrome87', chunkSizeWarningLimit: 900 },
  }
})
