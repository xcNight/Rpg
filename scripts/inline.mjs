// 把 vite 建置結果（dist/）合併成單一 HTML 檔，方便直接傳到手機或發布成單頁連結。
// 《最後一夜》輸出 dist/single.html，《邊境領主》輸出 dist/lord-single.html。
import { readFileSync, writeFileSync } from 'node:fs';

const pages = [
  { html: 'dist/index.html', base: 'dist/', out: 'dist/single.html' },
  { html: 'dist/lord/index.html', base: 'dist/lord/', out: 'dist/lord-single.html' },
];

for (const p of pages) {
  const html = readFileSync(p.html, 'utf8');
  const m = html.match(/<script type="module"[^>]*src="([^"]+\.js)"[^>]*><\/script>/);
  if (!m) throw new Error(`${p.html} 找不到建置後的 script 標籤`);
  if (/<link rel="modulepreload"/.test(html)) throw new Error(`${p.html} 還有其他程式片段，無法合併成單一檔案`);
  const js = readFileSync(new URL(m[1], new URL(p.base, `file://${process.cwd()}/`)), 'utf8').replace(/<\/script/gi, '<\\/script');
  // 用函式當替換值：程式碼裡的 $&、$' 等字元不能被當成特殊替換符號
  const out = html.replace(m[0], '').replace('</body>', () => `<script type="module">${js}</script>\n</body>`);
  writeFileSync(p.out, out);
  console.log(`已輸出 ${p.out}（${(out.length / 1024).toFixed(1)} KB）`);
}
