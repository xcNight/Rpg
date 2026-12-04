import { defineConfig } from 'vite';

// 使用相對路徑，方便部署到任何靜態主機的子目錄。
// 兩款遊戲：根目錄是《最後一夜》，lord/ 是《邊境領主》。
export default defineConfig({
  base: './',
  build: {
    // 不產生共用的預載程式片段，讓每一頁都只有一支腳本，才能合併成單一檔案
    modulePreload: { polyfill: false },
    // 自製美術圖直接內嵌進程式，單一 HTML 檔才帶得走（見 docs/lord-art.md）
    assetsInlineLimit: 8 * 1024 * 1024,
    rollupOptions: {
      input: { main: 'index.html', lord: 'lord/index.html' },
    },
  },
});
