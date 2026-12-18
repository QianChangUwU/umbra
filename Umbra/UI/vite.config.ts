import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// Built pages are served by Soil WebView from <plugin dir>/UIRoot through a virtual host,
// so asset paths must be relative.
export default defineConfig({
  base: './',
  plugins: [react()],
  build: {
    outDir: '../UIRoot',
    emptyOutDir: true,
    target: 'chrome120',
    sourcemap: false,
  },
  server: { port: 5173, strictPort: true, fs: { allow: ['..'] } },
});
