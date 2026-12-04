// 《邊境領主》的介面：即時遊戲迴圈、地圖點擊、分頁面板。所有遊戲規則都在 game/ 裡。
import {
  build,
  demolish,
  dismiss,
  LORD_ACTIONS,
  lordGear,
  MAX_PARTY,
  recruit,
  send,
  setLordAction,
  upgrade,
  whyNotBuild,
  whyNotDemolish,
  whyNotDismiss,
  whyNotLordGear,
  whyNotRecruit,
  whyNotSend,
  whyNotUpgrade,
} from './game/actions';
import {
  BUILDING_INFO,
  BUILDING_LIST,
  BuildingId,
  buildCost,
  CLASS_INFO,
  dateLabel,
  DUNGEONS,
  gearPrice,
  MAX_BUILDING_LEVEL,
  xpToNext,
  YEAR_DAYS,
} from './game/data';
import { salary } from './game/day';
import { deserialize, SAVE_KEY, serialize } from './game/save';
import {
  Adventurer,
  atk,
  awayIds,
  capacity,
  def,
  Game,
  hiredCount,
  lord,
  LORD_ID,
  LordAction,
  lordAvailable,
  maxHp,
  newGame,
  power,
} from './game/state';
import { DAY_SECONDS, GATE, Live, makeLive, plotAt, step, STEP, TILE, TOWN } from './game/town';
import { drawTown, VIEW_H, VIEW_W, ViewState } from './render';

type Tab = 'guild' | 'quest' | 'reports' | 'lord' | 'log';
const TABS: [Tab, string][] = [
  ['guild', '公會'],
  ['quest', '出征'],
  ['reports', '戰報'],
  ['lord', '領主'],
  ['log', '日誌'],
];
const SPEEDS = [0, 1, 2, 4];

// ── 存檔（?seed=N 時不讀也不寫，方便測試） ──
const params = new URLSearchParams(location.search);
const testSeed = params.get('seed');
const persist = testSeed === null;

function load(): Game {
  if (!persist) return newGame(Number(testSeed) | 0);
  try {
    const text = localStorage.getItem(SAVE_KEY);
    const loaded = text ? deserialize(text) : null;
    if (loaded) return loaded;
  } catch {
    /* localStorage 不能用時照常遊玩 */
  }
  return newGame((Date.now() ^ (Math.random() * 1e9)) | 0);
}
function save(): void {
  if (!persist) return;
  try {
    localStorage.setItem(SAVE_KEY, serialize(g));
  } catch {
    /* 同上 */
  }
}

let g = load();
let live: Live = makeLive(g);
let tab: Tab = 'guild';
let speed = 1;
let questDungeon = Math.min(g.cleared, DUNGEONS.length - 1);
let party: number[] = [];
let openReport = -1;
/** 需要按兩次確認的按鈕（解雇、拆除、開新局） */
let confirming = '';
const view: ViewState = { selected: null, hoverCell: -1 };
/** 目前打開的對話框：重畫時用來更新內容 */
let modal: null | { kind: 'plot'; cell: number } | { kind: 'unit'; id: number } | { kind: 'over' } = null;

const $ = (id: string) => document.getElementById(id)!;
const esc = (s: string) => s.replace(/[&<>"']/g, (c) => `&#${c.charCodeAt(0)};`);
const pct = (a: number, b: number) => Math.max(0, Math.min(100, Math.round((a / b) * 100)));
const who = (m: Adventurer) => (m.id === LORD_ID ? '領主（你）' : esc(m.name));

// ── 共用片段 ──
function bars(m: Adventurer): string {
  const p = pct(m.hp, maxHp(m));
  return `<div class="bar ${p < 40 ? 'low' : ''}"><i style="width:${p}%"></i></div><div class="bar xp"><i style="width:${pct(m.xp, xpToNext(m.lv))}%"></i></div>`;
}
function status(m: Adventurer): string {
  const e = g.expeditions.find((x) => x.party.includes(m.id));
  if (e) return `出征中：${DUNGEONS[e.dungeon].name}（第 ${e.returns} 天回來）`;
  if (m.id === LORD_ID && !lordAvailable(g)) return `<span class="warn">昏迷休養中（到第 ${g.lordOutUntil} 天）</span>`;
  const u = live.units.find((x) => x.id === m.id);
  if (u?.downed) return '<span class="warn">在城外倒下，正在撤回</span>';
  if (m.hp < maxHp(m) * 0.5) return '<span class="warn">在鎮上養傷</span>';
  if (u?.goal.type === 'hunt') return '在城外打怪';
  if (u?.goal.type === 'inside') return `在${BUILDING_INFO[g.grid[u.goal.cell]?.id ?? 'guild'].name}裡`;
  return '在鎮上';
}
function advCard(m: Adventurer, extra = ''): string {
  const c = CLASS_INFO[m.cls];
  return `
    <div class="top"><span class="name">${c.icon} ${who(m)}</span><span class="sub">${c.name} ${m.lv} 級</span>
      <span class="right sub">戰力 ${power(m)}</span></div>
    <div class="sub">血量 ${Math.round(m.hp)}/${maxHp(m)}・攻 ${atk(m)}・防 ${def(m)}・武器 +${m.weapon}・防具 +${m.armor}${m.id === LORD_ID ? '' : `・錢 ${Math.floor(m.gold)}`}</div>
    ${bars(m)}${extra}`;
}

// ── 分頁 ──
function viewGuild(): string {
  const away = awayIds(g);
  const members = g.members
    .map((m) => {
      const key = `dismiss:${m.id}`;
      const btn =
        m.id === LORD_ID || away.has(m.id)
          ? ''
          : `<button class="danger" data-act="dismiss" data-id="${m.id}" ${whyNotDismiss(g, m.id) ? 'disabled' : ''}>${confirming === key ? '確定解雇？' : '解雇'}</button>`;
      const pay = m.id === LORD_ID ? '' : `<span class="sub">薪水 ${salary(m)}／天</span>`;
      return `<div class="card ${view.selected === m.id ? 'sel' : ''}">${advCard(m, `<div class="row"><span class="sub">${status(m)}</span>${pay}<span class="right"></span>${btn}</div>`)}</div>`;
    })
    .join('');
  return `<h2>成員 ${hiredCount(g)}/${capacity(g)}</h2><div class="cards">${members}</div>
    <h2>來訪的冒險者</h2><div class="cards">${visitorCards() || '<p class="note">目前沒有冒險者來訪。蓋酒館、提高聲望，或讓領主張貼招募。地圖上頭頂「？」的就是來訪者。</p>'}</div>`;
}

function visitorCards(only?: number): string {
  return g.visitors
    .filter((v) => only === undefined || v.id === only)
    .map((v) => {
      const why = whyNotRecruit(g, v.id);
      return `<div class="card">${advCard(v, `<div class="row"><span class="sub">${CLASS_INFO[v.cls].desc}</span></div>
        <div class="row"><span class="sub">待到第 ${v.until} 天</span><span class="right"></span>
        ${why ? `<span class="sub warn">${why}</span>` : ''}
        <button data-act="recruit" data-id="${v.id}" ${why ? 'disabled' : ''}>招募（${v.fee} 金幣）</button></div>`)}</div>`;
    })
    .join('');
}

function viewQuest(): string {
  const away = awayIds(g);
  const trips = g.expeditions
    .map((e) => {
      const total = e.returns - e.departed;
      const done = Math.min(1, (g.day - e.departed + g.time / DAY_SECONDS) / total);
      // 戰報隨時間逐行揭曉（最後的結算等回來才看得到）
      const body = e.result.lines.slice(0, -1);
      const shown = body.slice(0, Math.max(1, Math.floor(done * body.length)));
      return `<div class="card"><div class="top"><span class="name">⚔️ ${DUNGEONS[e.dungeon].name}</span><span class="right sub">第 ${e.returns} 天回來</span></div>
        <div class="sub">${e.party.map((id) => who(g.members.find((m) => m.id === id)!)).join('、')}</div>
        <div class="prog"><i style="width:${Math.round(done * 100)}%"></i></div>
        <div class="sub">${shown.slice(-3).map((l) => esc(l.replace(/^── /, ''))).join('<br>')}</div></div>`;
    })
    .join('');
  const dungeons = DUNGEONS.map((d, i) => {
    if (i > g.cleared) return `<div class="card dim"><div class="top"><span class="name">🔒 ？？？</span><span class="sub">攻破前一個地城後開放</span></div></div>`;
    const done = i < g.cleared;
    return `<button class="card ${i === questDungeon ? 'sel' : ''}" data-act="dungeon" data-i="${i}">
      <div class="top"><span class="name">${done ? '✅' : '⚔️'} ${d.name}</span><span class="sub">建議 ${d.rank} 級</span>
      <span class="right sub">${d.floors} 層・${d.days} 天</span></div>
      <div class="sub">${d.monsters.join('、')}・首領：${d.boss}${done ? '（已攻破，可再來刷經驗與戰利品）' : ''}</div></button>`;
  }).join('');

  party = party.filter((id) => g.members.some((m) => m.id === id) && !away.has(id));
  const pool = g.members
    .filter((m) => !away.has(m.id))
    .map((m) => {
      const on = party.includes(m.id);
      const ko = m.id === LORD_ID && !lordAvailable(g);
      return `<button class="card ${on ? 'sel' : ''}" data-act="member" data-id="${m.id}" ${ko ? 'disabled' : ''}>${advCard(m, `<div class="sub">${status(m)}</div>`)}</button>`;
    })
    .join('');
  const why = whyNotSend(g, questDungeon, party);
  const d = DUNGEONS[questDungeon];
  const sel = party.map((id) => g.members.find((m) => m.id === id)!);
  const avg = sel.length ? sel.reduce((s, m) => s + m.lv, 0) / sel.length : 0;
  const hurt = sel.filter((m) => m.hp < maxHp(m) * 0.6);
  const hints: string[] = [];
  if (sel.length && avg < d.rank) hints.push(`<span class="warn">平均 ${avg.toFixed(1)} 級，低於建議的 ${d.rank} 級，很可能有人回不來。</span>`);
  if (hurt.length) hints.push(`<span class="warn">${hurt.map(who).join('、')}還帶著傷。</span>`);
  if (sel.length && !sel.some((m) => m.cls === 'priest')) hints.push('沒有牧師：倒下的人比較容易死。');
  return `
    ${trips ? `<h2>出征中的隊伍</h2><div class="cards">${trips}</div>` : ''}
    <h2>地城</h2><div class="cards">${dungeons}</div>
    <h2>隊員（最多 ${MAX_PARTY} 人，已選 ${party.length}）</h2>
    <div class="cards">${pool || '<p class="note">所有人都出征了。</p>'}</div>
    <p class="note">${hints.join('<br>')}</p>
    <button class="primary" style="width:100%" data-act="send" ${why ? 'disabled' : ''}>${why ?? `出發前往${d.name}（${d.days} 天）`}</button>`;
}

function viewReports(): string {
  const list = g.reports
    .map((r, i) => {
      const body =
        openReport === i
          ? `<div class="report">${r.lines.map((l) => (l.startsWith('──') ? `<div class="floor">${esc(l.slice(3))}</div>` : `<div>${esc(l)}</div>`)).join('')}</div>`
          : '';
      return `<button class="card" data-act="report" data-i="${i}"><div class="top"><span class="name ${r.good ? 'good' : ''}">${esc(r.title)}</span><span class="right sub">${dateLabel(r.day)}</span></div>${body}</button>`;
    })
    .join('');
  const dead = g.dead.length
    ? `<h2>陣亡名單</h2><div class="cards">${g.dead.map((d) => `<div class="card dim">💀 ${esc(d.name)}（${CLASS_INFO[d.cls].name} ${d.lv} 級）— ${dateLabel(d.day)}，${esc(d.where)}</div>`).join('')}</div>`
    : '';
  return `<h2>戰報</h2><div class="cards">${list || '<p class="note">還沒有隊伍回來。</p>'}</div>${dead}`;
}

function viewLord(): string {
  const l = lord(g);
  const can = lordAvailable(g);
  const acts = (Object.keys(LORD_ACTIONS) as LordAction[])
    .map((a) => {
      const info = LORD_ACTIONS[a];
      return `<button class="card ${g.lordAction === a ? 'sel' : ''}" data-act="lordAction" data-a="${a}" ${can ? '' : 'disabled'}>
        <div class="name">${info.name}</div><div class="sub">${info.desc}</div></button>`;
    })
    .join('');
  const gear = (['weapon', 'armor'] as const)
    .map((k) => {
      const why = whyNotLordGear(g, k);
      return `<button data-act="lordGear" data-k="${k}" ${why ? 'disabled' : ''}>打造 +${l[k] + 1} ${k === 'weapon' ? '武器' : '防具'}（${gearPrice(l[k] + 1)} 金幣）${why ? `<br><small>${why}</small>` : ''}</button>`;
    })
    .join('');
  const key = 'newGame';
  return `
    <div class="card">${advCard(l, `<div class="row sub">${status(l)}・${CLASS_INFO.lord.desc}</div>`)}</div>
    <h2>領主要做什麼？</h2>
    <p class="note">${can ? '效果持續到你改變為止，地圖上戴王冠的就是你。「練劍」時你也會出城打怪。' : '領主現在無法行動。'}</p>
    <div class="cards">${acts}</div>
    <h2>領主的裝備</h2>
    <p class="note">由金庫出錢，需要武器店與防具店；商店等級越高能打造越好的。</p>
    <div class="chips">${gear}</div>
    <h2>其他</h2>
    <button class="danger" data-act="newGame">${confirming === key ? '確定放棄這一局、重新開始？' : '重新開始一局'}</button>`;
}

function viewLog(): string {
  return `<h2>日誌</h2><div class="log">${[...g.log].reverse().map((l) => `<div>${esc(l)}</div>`).join('')}</div>`;
}

// ── 對話框 ──
function plotHtml(cell: number): string {
  const b = g.grid[cell];
  if (!b) {
    const opts = BUILDING_LIST.filter((id) => id !== 'guild')
      .map((id) => {
        const info = BUILDING_INFO[id];
        const c = buildCost(id, 1);
        const why = whyNotBuild(g, cell, id);
        return `<div class="card opt"><span class="name">${info.icon} ${info.name}</span>
          <span class="desc">${info.desc(1)}</span>
          <span class="desc">${c.gold} 金幣${c.mats ? `・${c.mats} 素材` : ''}・${c.days} 天・維護 ${info.upkeep}／天${why ? `・<span class="warn">${why}</span>` : ''}</span>
          <button data-act="build" data-cell="${cell}" data-id="${id}" ${why ? 'disabled' : ''}>建造</button></div>`;
      })
      .join('');
    return `<h3>在這裡蓋什麼？</h3><div class="cards">${opts}</div>`;
  }
  const info = BUILDING_INFO[b.id];
  const why = whyNotUpgrade(g, cell);
  const next = b.lv < MAX_BUILDING_LEVEL ? buildCost(b.id, b.lv + 1) : null;
  const key = `demolish:${cell}`;
  return `<h3>${info.icon} ${info.name}（${b.lv} 級）</h3>
    <p>${b.building > 0 ? `🔨 施工中，還要 ${b.building} 天。` : ''}${info.desc(b.building > 0 && b.lv > 1 ? b.lv - 1 : b.lv)}</p>
    <p class="note">維護費 ${info.upkeep * b.lv}／天</p>
    ${next ? `<p>升到 ${b.lv + 1} 級：${info.desc(b.lv + 1)}<br><span class="note">${next.gold} 金幣${next.mats ? `・${next.mats} 素材` : ''}・${next.days} 天</span>${why ? `<br><span class="warn">${why}</span>` : ''}</p>` : '<p class="note">已經是最高等級。</p>'}
    <div class="actions">
      ${next ? `<button class="primary" data-act="upgrade" data-cell="${cell}" ${why ? 'disabled' : ''}>升級</button>` : ''}
      ${whyNotDemolish(g, cell) ? '' : `<button class="danger" data-act="demolish" data-cell="${cell}">${confirming === key ? '確定拆除？（不退費）' : '拆除'}</button>`}
    </div>`;
}

function unitHtml(id: number): string {
  const v = g.visitors.find((x) => x.id === id);
  if (v) return `<h3>想加入公會的冒險者</h3><div class="cards">${visitorCards(id)}</div>`;
  const m = g.members.find((x) => x.id === id);
  if (!m) return '<p class="note">這個人已經不在鎮上了。</p>';
  return `<h3>${CLASS_INFO[m.cls].icon} ${who(m)}</h3><div class="card">${advCard(m, `<div class="row sub">${status(m)}</div>`)}</div>
    <p class="note">${CLASS_INFO[m.cls].desc}</p>
    <div class="actions"><button data-act="toQuest" data-id="${m.id}">編入出征隊伍</button></div>`;
}

function overHtml(): string {
  if (!g.over) return '';
  const l = lord(g);
  return `<h3>${g.over.won ? '🎉 邊境迎來和平' : '⌛ 一年過去了'}</h3>
    <p>${g.over.won ? `你在第 ${g.over.day} 天打倒了深淵之主。` : `你攻破了 ${g.cleared}／${DUNGEONS.length} 個地城。深淵之門依舊敞開……`}</p>
    <div class="card sub">
      領主 ${l.lv} 級・聲望 ${g.fame}・金幣 ${g.gold}<br>
      出征 ${g.stats.expeditions} 次・擊倒魔物 ${g.stats.kills}・累計收入 ${g.stats.income}<br>
      公會成員 ${hiredCount(g)} 人・陣亡 ${g.dead.length} 人
    </div>
    <div class="actions"><button data-act="close">留下來看看</button><button class="primary" data-act="newGameNow">開始新的一局</button></div>`;
}

function renderModal(): void {
  if (!modal) {
    $('modal').hidden = true;
    return;
  }
  const html = modal.kind === 'plot' ? plotHtml(modal.cell) : modal.kind === 'unit' ? unitHtml(modal.id) : overHtml();
  setHtml($('sheet'), html + (modal.kind === 'over' ? '' : `<div class="actions"><button data-act="close">關閉</button></div>`));
  $('modal').hidden = false;
}
function closeModal(): void {
  modal = null;
  view.selected = null;
  renderModal();
}

// ── 畫面更新 ──
/** 只在內容變了才換 DOM，避免按鈕在點擊途中被換掉 */
const lastHtml = new WeakMap<HTMLElement, string>();
let pointerDown = false;
function setHtml(el: HTMLElement, html: string): void {
  if (lastHtml.get(el) === html) return;
  lastHtml.set(el, html);
  el.innerHTML = html;
}

function renderPanels(force = false): void {
  if (pointerDown && !force) return;
  const remain = Math.max(0, YEAR_DAYS - g.day + 1);
  const hour = Math.floor(6 + (g.time / DAY_SECONDS) * 18);
  setHtml(
    $('hud'),
    `<span>📅 <b>${dateLabel(Math.min(g.day, YEAR_DAYS))}</b> ${g.over ? '' : `${hour}:00（剩 ${remain} 天）`}</span>
    <span class="gold">💰 <b>${g.gold}</b></span><span>🪨 素材 <b>${g.mats}</b></span><span>⭐ 聲望 <b>${g.fame}</b></span>`,
  );
  setHtml(
    $('speed'),
    SPEEDS.map((s) => `<button class="${s === speed ? 'on' : ''}" data-act="speed" data-s="${s}" aria-label="${s === 0 ? '暫停' : `${s} 倍速`}">${s === 0 ? '⏸' : `${s}×`}</button>`).join(''),
  );
  setHtml(
    $('tabs'),
    TABS.map(
      ([t, name]) =>
        `<button class="${t === tab ? 'on' : ''}" data-act="tab" data-t="${t}">${name}${t === 'reports' && g.unread > 0 ? `<span class="badge">${g.unread}</span>` : ''}</button>`,
    ).join(''),
  );
  setHtml(
    $('ticker'),
    g.log
      .slice(-3)
      .reverse()
      .map((l) => `<div>${esc(l)}</div>`)
      .join(''),
  );
  setHtml($('view'), { guild: viewGuild, quest: viewQuest, reports: viewReports, lord: viewLord, log: viewLog }[tab]());
  renderModal();
}

// ── 遊戲迴圈 ──
const canvas = $('map') as HTMLCanvasElement;
const ctx = canvas.getContext('2d')!;
const SCALE = 3;
canvas.width = VIEW_W * SCALE;
canvas.height = VIEW_H * SCALE;

let last = performance.now();
let acc = 0;
let panelT = 0;
let saveT = 0;

function frame(now: number): void {
  const dt = Math.min(0.25, (now - last) / 1000);
  last = now;
  const running = speed > 0 && !modal && !g.over;
  $('paused').hidden = running || !!g.over || !!modal;
  if (running) {
    acc += dt * speed;
    let newDay = false;
    while (acc >= STEP) {
      acc -= STEP;
      if (step(g, live, STEP)) newDay = true;
      if (g.over) break;
    }
    if (newDay) {
      save();
      if (g.over) {
        modal = { kind: 'over' };
        renderPanels(true);
      }
    }
  }
  saveT += dt;
  if (saveT > 3) {
    saveT = 0;
    save();
  }
  panelT += dt;
  if (panelT > 0.4) {
    panelT = 0;
    renderPanels();
  }
  ($('clock').firstElementChild as HTMLElement).style.width = `${pct(g.time, DAY_SECONDS)}%`;
  ctx.setTransform(SCALE, 0, 0, SCALE, 0, 0);
  drawTown(ctx, g, live, view);
  requestAnimationFrame(frame);
}

// ── 地圖點擊 ──
function mapPoint(ev: MouseEvent): { x: number; y: number } {
  const r = canvas.getBoundingClientRect();
  return { x: ((ev.clientX - r.left) / r.width) * VIEW_W, y: ((ev.clientY - r.top) / r.height) * VIEW_H };
}

canvas.addEventListener('click', (ev) => {
  const p = mapPoint(ev);
  // 先找人（點在身體附近）
  let best: { id: number; d: number } | null = null;
  for (const u of live.units) {
    if (u.goal.type === 'inside' || u.goal.type === 'leave') continue;
    const d = Math.hypot(u.x - p.x, u.y - 8 - p.y);
    if (d < 11 && (!best || d < best.d)) best = { id: u.id, d };
  }
  if (best) {
    view.selected = best.id;
    modal = { kind: 'unit', id: best.id };
    renderPanels(true);
    return;
  }
  const tx = Math.floor(p.x / TILE);
  const ty = Math.floor(p.y / TILE);
  const cell = plotAt(tx, ty);
  if (cell >= 0) {
    modal = { kind: 'plot', cell };
    renderPanels(true);
    return;
  }
  if (Math.abs(tx - GATE.x) <= 1 && ty > TOWN.y1) {
    tab = 'quest';
    renderPanels(true);
  }
});
canvas.addEventListener('mousemove', (ev) => {
  const p = mapPoint(ev);
  view.hoverCell = plotAt(Math.floor(p.x / TILE), Math.floor(p.y / TILE));
});
canvas.addEventListener('mouseleave', () => (view.hoverCell = -1));
document.addEventListener('pointerdown', () => (pointerDown = true));
document.addEventListener('pointerup', () => setTimeout(() => (pointerDown = false), 0));

// ── 按鈕 ──
document.addEventListener('click', (ev) => {
  if (ev.target === $('modal')) {
    closeModal();
    return;
  }
  const el = (ev.target as HTMLElement).closest<HTMLElement>('[data-act]');
  if (!el || (el as HTMLButtonElement).disabled) return;
  const act = el.dataset.act!;
  const num = (k: string) => Number(el.dataset[k]);
  const wasConfirming = confirming;
  confirming = '';
  switch (act) {
    case 'tab':
      tab = el.dataset.t as Tab;
      if (tab === 'reports') {
        g.unread = 0;
        openReport = g.reports.length > 0 ? 0 : -1;
      }
      if (tab === 'quest') questDungeon = Math.min(questDungeon, g.cleared, DUNGEONS.length - 1);
      break;
    case 'speed':
      speed = num('s');
      break;
    case 'build':
      build(g, num('cell'), el.dataset.id as BuildingId);
      closeModal();
      break;
    case 'upgrade':
      upgrade(g, num('cell'));
      break;
    case 'demolish':
      if (wasConfirming === `demolish:${num('cell')}`) {
        demolish(g, num('cell'));
        closeModal();
      } else confirming = `demolish:${num('cell')}`;
      break;
    case 'close':
      closeModal();
      break;
    case 'recruit':
      recruit(g, num('id'));
      if (modal?.kind === 'unit') closeModal();
      break;
    case 'dismiss':
      if (wasConfirming === `dismiss:${num('id')}`) dismiss(g, num('id'));
      else confirming = `dismiss:${num('id')}`;
      break;
    case 'toQuest':
      if (!party.includes(num('id')) && party.length < MAX_PARTY) party.push(num('id'));
      tab = 'quest';
      closeModal();
      break;
    case 'dungeon':
      questDungeon = num('i');
      break;
    case 'member': {
      const id = num('id');
      if (party.includes(id)) party = party.filter((x) => x !== id);
      else if (party.length < MAX_PARTY) party.push(id);
      break;
    }
    case 'send':
      send(g, questDungeon, party);
      party = [];
      break;
    case 'report':
      openReport = openReport === num('i') ? -1 : num('i');
      break;
    case 'lordAction':
      setLordAction(g, el.dataset.a as LordAction);
      break;
    case 'lordGear':
      lordGear(g, el.dataset.k as 'weapon' | 'armor');
      break;
    case 'newGame':
      if (wasConfirming === 'newGame') startNew();
      else confirming = 'newGame';
      break;
    case 'newGameNow':
      startNew();
      break;
  }
  save();
  renderPanels(true);
});

document.addEventListener('keydown', (e) => {
  if (e.key === 'Escape') closeModal();
  if (e.key === ' ' && !(e.target instanceof HTMLButtonElement)) {
    e.preventDefault();
    speed = speed === 0 ? 1 : 0;
    renderPanels(true);
  }
});
document.addEventListener('visibilitychange', () => {
  if (document.hidden) save();
});

function startNew(): void {
  g = newGame((Date.now() ^ (Math.random() * 1e9)) | 0);
  live = makeLive(g);
  tab = 'guild';
  party = [];
  questDungeon = 0;
  openReport = -1;
  speed = 1;
  closeModal();
  save();
}

if (g.over) modal = { kind: 'over' };
renderPanels(true);
requestAnimationFrame(frame);
