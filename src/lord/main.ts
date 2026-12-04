// 《邊境領主》的介面：讀狀態、畫 DOM、把點擊轉成 actions。所有遊戲規則都在 game/ 裡。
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
import { endDay } from './game/day';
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

type Tab = 'town' | 'guild' | 'quest' | 'reports' | 'lord';
const TABS: [Tab, string][] = [
  ['town', '領地'],
  ['guild', '公會'],
  ['quest', '出征'],
  ['reports', '戰報'],
  ['lord', '領主'],
];

// ── 存檔（?seed=N 時不讀也不寫，方便測試） ──
const params = new URLSearchParams(location.search);
const testSeed = params.get('seed');
const persist = testSeed === null;

function load(): Game {
  if (!persist) return newGame(Number(testSeed) | 0);
  try {
    const text = localStorage.getItem(SAVE_KEY);
    const g = text ? deserialize(text) : null;
    if (g) return g;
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
let tab: Tab = 'town';
let questDungeon = Math.min(g.cleared, DUNGEONS.length - 1);
let party: number[] = [];
let openReport = -1;
/** 需要按兩次確認的按鈕（解雇、拆除、開新局） */
let confirming = '';

const $ = (id: string) => document.getElementById(id)!;
const esc = (s: string) => s.replace(/[&<>"']/g, (c) => `&#${c.charCodeAt(0)};`);
const pct = (a: number, b: number) => Math.max(0, Math.min(100, Math.round((a / b) * 100)));
const who = (m: Adventurer) => (m.id === LORD_ID ? '領主（你）' : esc(m.name));

// ── 共用片段 ──
function hpBar(m: Adventurer): string {
  const p = pct(m.hp, maxHp(m));
  return `<div class="bar ${p < 40 ? 'low' : ''}"><i style="width:${p}%"></i></div>`;
}
function xpBar(m: Adventurer): string {
  return `<div class="bar xp"><i style="width:${pct(m.xp, xpToNext(m.lv))}%"></i></div>`;
}
function status(m: Adventurer): string {
  const e = g.expeditions.find((x) => x.party.includes(m.id));
  if (e) return `出征中：${DUNGEONS[e.dungeon].name}（第 ${e.returns} 天回來）`;
  if (m.id === LORD_ID && !lordAvailable(g)) return `<span class="warn">昏迷休養中（到第 ${g.lordOutUntil} 天）</span>`;
  if (m.hp < maxHp(m) * 0.5) return '<span class="warn">在鎮上養傷</span>';
  return '在鎮上';
}
function advCard(m: Adventurer, extra = ''): string {
  const c = CLASS_INFO[m.cls];
  return `
    <div class="top"><span class="name">${c.icon} ${who(m)}</span><span class="sub">${c.name} ${m.lv} 級</span>
      <span class="right sub">戰力 ${power(m)}</span></div>
    <div class="sub">血量 ${Math.round(m.hp)}/${maxHp(m)}・攻 ${atk(m)}・防 ${def(m)}・武器 +${m.weapon}・防具 +${m.armor}${m.id === LORD_ID ? '' : `・錢 ${Math.floor(m.gold)}`}</div>
    ${hpBar(m)}${xpBar(m)}
    ${extra}`;
}

// ── 各分頁 ──
function viewTown(): string {
  const tiles = g.grid
    .map((b, i) => {
      if (!b) return `<button class="tile empty" data-act="plot" data-cell="${i}" aria-label="空地">＋</button>`;
      const info = BUILDING_INFO[b.id];
      return `<button class="tile ${b.building > 0 ? 'wip' : ''}" data-act="plot" data-cell="${i}">
        <span class="ic">${info.icon}</span><span class="nm">${info.name}</span>
        <span class="lv">${b.building > 0 ? `🔨${b.building} 天` : `${b.lv} 級`}</span></button>`;
    })
    .join('');
  return `<p class="note">點空地蓋建築，點建築看說明或升級。</p><div class="grid">${tiles}</div>`;
}

function viewGuild(): string {
  const away = awayIds(g);
  const members = g.members
    .map((m) => {
      const key = `dismiss:${m.id}`;
      const btn =
        m.id === LORD_ID || away.has(m.id)
          ? ''
          : `<button class="danger" data-act="dismiss" data-id="${m.id}" ${whyNotDismiss(g, m.id) ? 'disabled' : ''}>${confirming === key ? '確定解雇？' : '解雇'}</button>`;
      const pay = m.id === LORD_ID ? '' : `<span class="sub">薪水 ${m.lv + 1}／天・${g.day - m.joined} 天資歷</span>`;
      return `<div class="card">${advCard(m, `<div class="row"><span class="sub">${status(m)}</span>${pay}<span class="right"></span>${btn}</div>`)}</div>`;
    })
    .join('');
  const visitors =
    g.visitors.length === 0
      ? '<p class="note">目前沒有冒險者來訪。蓋酒館、提高聲望，或讓領主張貼招募。</p>'
      : g.visitors
          .map((v) => {
            const why = whyNotRecruit(g, v.id);
            return `<div class="card">${advCard(v, `<div class="row"><span class="sub">${CLASS_INFO[v.cls].desc}</span></div>
              <div class="row"><span class="sub">待到第 ${v.until} 天</span><span class="right"></span>
              ${why ? `<span class="sub warn">${why}</span>` : ''}
              <button data-act="recruit" data-id="${v.id}" ${why ? 'disabled' : ''}>招募（${v.fee} 金幣）</button></div>`)}</div>`;
          })
          .join('');
  return `<h2>成員 ${hiredCount(g)}/${capacity(g)}</h2><div class="cards two">${members}</div>
    <h2>來訪的冒險者</h2><div class="cards two">${visitors}</div>`;
}

function viewQuest(): string {
  const away = awayIds(g);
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
      return `<button class="card ${on ? 'sel' : ''}" data-act="member" data-id="${m.id}" ${ko ? 'disabled' : ''}>${advCard(m)}</button>`;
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
  const trips = g.expeditions
    .map((e) => `<div class="card"><b>${DUNGEONS[e.dungeon].name}</b>：${e.party.map((id) => who(g.members.find((m) => m.id === id)!)).join('、')}<div class="sub">第 ${e.returns} 天回來</div></div>`)
    .join('');
  return `
    ${trips ? `<h2>出征中的隊伍</h2><div class="cards">${trips}</div>` : ''}
    <h2>地城</h2><div class="cards">${dungeons}</div>
    <h2>隊員（最多 ${MAX_PARTY} 人，已選 ${party.length}）</h2>
    <div class="cards two">${pool || '<p class="note">所有人都出征了。</p>'}</div>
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
  return `
    <div class="card">${advCard(l, `<div class="row sub">${status(l)}・${CLASS_INFO.lord.desc}</div>`)}</div>
    <h2>今天領主要做什麼？</h2>
    <p class="note">${can ? '每天結束時生效。出征中或昏迷時不能行動。' : '領主今天無法行動。'}</p>
    <div class="cards two">${acts}</div>
    <h2>領主的裝備</h2>
    <p class="note">由金庫出錢，需要武器店與防具店；商店等級越高能打造越好的。</p>
    <div class="chips">${gear}</div>`;
}

// ── 對話框 ──
function openPlot(cell: number): void {
  const b = g.grid[cell];
  let html: string;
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
    html = `<h3>蓋什麼？</h3><div class="cards">${opts}</div>`;
  } else {
    const info = BUILDING_INFO[b.id];
    const why = whyNotUpgrade(g, cell);
    const next = b.lv < MAX_BUILDING_LEVEL ? buildCost(b.id, b.lv + 1) : null;
    const key = `demolish:${cell}`;
    html = `<h3>${info.icon} ${info.name}（${b.lv} 級）</h3>
      <p>${b.building > 0 ? `🔨 施工中，還要 ${b.building} 天。` : ''}${info.desc(b.building > 0 && b.lv > 1 ? b.lv - 1 : b.lv)}</p>
      <p class="sub note">維護費 ${info.upkeep * b.lv}／天</p>
      ${next ? `<p>升到 ${b.lv + 1} 級：${info.desc(b.lv + 1)}<br><span class="note">${next.gold} 金幣${next.mats ? `・${next.mats} 素材` : ''}・${next.days} 天</span>${why ? `<br><span class="warn">${why}</span>` : ''}</p>` : '<p class="note">已經是最高等級。</p>'}
      <div class="actions">
        ${next ? `<button class="primary" data-act="upgrade" data-cell="${cell}" ${why ? 'disabled' : ''}>升級</button>` : ''}
        ${whyNotDemolish(g, cell) ? '' : `<button class="danger" data-act="demolish" data-cell="${cell}">${confirming === key ? '確定拆除？（不退費）' : '拆除'}</button>`}
      </div>`;
  }
  showModal(html + `<div class="actions"><button data-act="close">關閉</button></div>`);
}

function showModal(html: string): void {
  $('sheet').innerHTML = html;
  $('modal').hidden = false;
}
function closeModal(): void {
  $('modal').hidden = true;
  modalPlot = -1;
}
let modalPlot = -1;

function showOver(): void {
  if (!g.over) return;
  const l = lord(g);
  const html = `<h3>${g.over.won ? '🎉 邊境迎來和平' : '⌛ 一年過去了'}</h3>
    <p>${g.over.won ? `你在第 ${g.over.day} 天打倒了深淵之主。` : `你攻破了 ${g.cleared}／${DUNGEONS.length} 個地城。深淵之門依舊敞開……`}</p>
    <div class="card sub">
      領主 ${l.lv} 級・聲望 ${g.fame}・金幣 ${g.gold}<br>
      出征 ${g.stats.expeditions} 次・擊倒魔物 ${g.stats.kills}・累計收入 ${g.stats.income}<br>
      公會成員 ${hiredCount(g)} 人・陣亡 ${g.dead.length} 人
    </div>
    <div class="actions"><button data-act="close">留下來看看</button><button class="primary" data-act="newGameNow">開始新的一局</button></div>`;
  showModal(html);
}

// ── 畫面 ──
function render(): void {
  const remain = Math.max(0, YEAR_DAYS - g.day + 1);
  $('hud').innerHTML = `<span>📅 <b>${dateLabel(Math.min(g.day, YEAR_DAYS))}</b>${g.over ? '' : `（剩 ${remain} 天）`}</span>
    <span class="gold">💰 <b>${g.gold}</b></span><span>🪨 素材 <b>${g.mats}</b></span><span>⭐ 聲望 <b>${g.fame}</b></span>`;
  $('tabs').innerHTML = TABS.map(
    ([t, name]) =>
      `<button class="${t === tab ? 'on' : ''}" data-act="tab" data-t="${t}">${name}${t === 'reports' && g.unread > 0 ? `<span class="badge">${g.unread}</span>` : ''}</button>`,
  ).join('');
  $('log').innerHTML = g.log.length ? g.log.map((l) => `<div>${esc(l)}</div>`).join('') : '<div class="note">今天很平靜。</div>';
  $('view').innerHTML = { town: viewTown, guild: viewGuild, quest: viewQuest, reports: viewReports, lord: viewLord }[tab]();

  const waiting = g.expeditions.length > 0 ? Math.min(...g.expeditions.map((e) => e.returns)) - g.day : 0;
  const key = 'newGame';
  $('footer').innerHTML = g.over
    ? `<button data-act="showOver">看結算</button><button class="primary" data-act="newGameNow">開始新的一局</button>`
    : `<button class="danger" data-act="newGame" style="flex:0 0 auto">${confirming === key ? '確定重來？' : '重來'}</button>
       ${waiting > 1 ? `<button data-act="wait">等隊伍回來（${waiting} 天）</button>` : ''}
       <button class="primary" data-act="endDay">結束今天</button>`;
  if (modalPlot >= 0) openPlot(modalPlot);
}

function nextDay(n: number): void {
  for (let i = 0; i < n && !g.over; i++) {
    const before = g.reports.length;
    endDay(g);
    // 隊伍回來就停下來，讓玩家處理
    if (g.reports.length !== before && i < n - 1) break;
  }
  save();
  if (g.over) showOver();
}

// ── 輸入 ──
document.addEventListener('click', (ev) => {
  const el = (ev.target as HTMLElement).closest<HTMLElement>('[data-act]');
  if (ev.target === $('modal')) {
    closeModal();
    return;
  }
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
        save();
      }
      if (tab === 'quest') questDungeon = Math.min(questDungeon, g.cleared, DUNGEONS.length - 1);
      window.scrollTo(0, 0);
      break;
    case 'plot':
      modalPlot = num('cell');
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
      break;
    case 'dismiss':
      if (wasConfirming === `dismiss:${num('id')}`) dismiss(g, num('id'));
      else confirming = `dismiss:${num('id')}`;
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
    case 'endDay':
      nextDay(1);
      break;
    case 'wait':
      nextDay(Math.min(...g.expeditions.map((e) => e.returns)) - g.day);
      break;
    case 'newGame':
      if (wasConfirming === 'newGame') startNew();
      else confirming = 'newGame';
      break;
    case 'newGameNow':
      startNew();
      break;
    case 'showOver':
      showOver();
      return render();
  }
  save();
  render();
});

function startNew(): void {
  g = newGame((Date.now() ^ (Math.random() * 1e9)) | 0);
  tab = 'town';
  party = [];
  questDungeon = 0;
  openReport = -1;
  closeModal();
  save();
}

document.addEventListener('keydown', (e) => {
  if (e.key === 'Escape') closeModal();
});

render();
if (g.over) showOver();
