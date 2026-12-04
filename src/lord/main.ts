// 《邊境領主》的介面：全螢幕地圖（可拖曳、縮放）、底部導覽與面板、戰鬥小視窗。所有遊戲規則都在 game/ 裡。
import {
  build,
  cancelGather,
  demolish,
  dismiss,
  LORD_ACTIONS,
  lordGear,
  MAX_PARTY,
  recruit,
  send,
  setLordAction,
  toggleRoad,
  upgrade,
  whyNotAfford,
  whyNotBuild,
  whyNotDemolish,
  whyNotDismiss,
  whyNotLordGear,
  whyNotRecruit,
  whyNotRoad,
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
  FIELD_LIST,
  FieldId,
  FIELDS,
  fieldRank,
  gearPrice,
  MAX_BUILDING_LEVEL,
  ROAD_COST,
  craftYield,
  ITEM_LIST,
  ItemId,
  MAT_LIST,
  MatId,
  MATS,
  RECIPES,
  SHOP_LIST,
  ShopId,
  stockCap,
  xpToNext,
  YEAR_DAYS,
} from './game/data';
import { salary } from './game/day';
import { bagText, craftTime, nextCraft, stockOf, toggleCraft } from './game/economy';
import { chooseEvent, EVENTS, whyNotChoose } from './game/events';
import { abandonQuest, acceptQuest, ACTIVE_MAX, deliverQuest, FAIL_FAME, questClient, questTitle, whyNotAccept, whyNotDeliver } from './game/quests';
import { deserialize, SAVE_KEY, serialize } from './game/save';
import { DAY_SECONDS, dungeonScene, fieldScene, Live, makeLive, SceneKey, step, STEP, travelSeconds } from './game/sim';
import {
  Adventurer,
  atk,
  busyIds,
  capacity,
  def,
  Expedition,
  Game,
  hiredCount,
  lord,
  LORD_ID,
  LordAction,
  lordAvailable,
  maxHp,
  levelOf,
  newGame,
  power,
  Quest,
} from './game/state';
import { EXITS, fieldEntrance, inTown, occupancy, shapeOf, TILE, Tile, tileIndex, TOWN_W, whyNotPlace } from './game/world';
import { Camera, drawScene, drawTravel, Ghost, SIGN_AT, sceneSize } from './render';

type Panel = 'build' | 'quest' | 'board' | 'guild' | 'store' | 'lord';
const NAV: [Panel, string, string][] = [
  ['build', '🔨', '建設'],
  ['quest', '⚔️', '地城'],
  ['board', '📋', '委託'],
  ['guild', '🛡️', '冒險者'],
  ['store', '📦', '倉庫'],
  ['lord', '👑', '領主'],
];
const PANEL_TITLE: Record<Panel, string> = { build: '建設', quest: '地城與出征', board: '委託告示板', guild: '冒險者公會', store: '倉庫與生產', lord: '領主' };
const SPEEDS = [0, 1, 2, 4];
const PIP_KEY = 'adventurer-lord.pip';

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
function pref(key: string, fallback: string): string {
  try {
    return localStorage.getItem(key) ?? fallback;
  } catch {
    return fallback;
  }
}
function setPref(key: string, v: string): void {
  try {
    localStorage.setItem(key, v);
  } catch {
    /* 忽略 */
  }
}

let g = load();
let live: Live = makeLive(g);
let speed = 1;
let scene: SceneKey = 'town';
const cams = new Map<SceneKey, Camera>();
let panel: Panel | null = null;
let modal: null | { kind: 'building'; uid: number } | { kind: 'unit'; id: number } | { kind: 'over' } | { kind: 'event' } = null;
/** 事件選完後顯示的結果 */
let eventResult: { title: string; text: string } | null = null;
let placing: null | { id: BuildingId; x: number; y: number } = null;
let roadMode = false;
let questDungeon = Math.min(g.cleared, DUNGEONS.length - 1);
let party: number[] = [];
let openReport = -1;
let confirming = '';
let selected: number | null = null;
let hoverUid = 0;
let hoverTile: Tile | null = null;
let pipOn = pref(PIP_KEY, '1') === '1';
let pipMin = false;
let pipExp: number | null = null;
const seenDepart = new Set<number>(g.expeditions.filter((e) => e.phase !== 'gather').map((e) => e.id));

const $ = (id: string) => document.getElementById(id)!;
const esc = (s: string) => s.replace(/[&<>"']/g, (c) => `&#${c.charCodeAt(0)};`);
const pct = (a: number, b: number) => Math.max(0, Math.min(100, Math.round((a / b) * 100)));
const who = (m: Adventurer) => (m.id === LORD_ID ? '領主（你）' : esc(m.name));

// ── 鏡頭 ──
const canvas = $('map') as HTMLCanvasElement;
const ctx = canvas.getContext('2d')!;
const pipCanvas = $('pipCanvas') as HTMLCanvasElement;
const pipCtx = pipCanvas.getContext('2d')!;
let W = 0;
let H = 0;
let DPR = 1;

function resize(): void {
  DPR = Math.min(2, window.devicePixelRatio || 1);
  W = canvas.clientWidth;
  H = canvas.clientHeight;
  canvas.width = Math.round(W * DPR);
  canvas.height = Math.round(H * DPR);
  for (const [k, c] of cams) clampCam(k, c);
}
window.addEventListener('resize', resize);

function fitZoom(s: SceneKey): number {
  const z = sceneSize(s);
  return Math.min(W / z.w, H / z.h);
}
function camOf(s: SceneKey): Camera {
  let c = cams.get(s);
  if (!c) {
    const z = sceneSize(s);
    const fit = fitZoom(s);
    // 地城：直式螢幕上放大一點，鏡頭跟著戰鬥移動
    let zoom = s.startsWith('dungeon') ? Math.max(fit, Math.min((H * 0.7) / z.h, (W / z.w) * 1.8)) : Math.max(fit, Math.min(3.2, W / (15 * TILE)));
    if (!Number.isFinite(zoom) || zoom <= 0) zoom = 2;
    c = { x: z.w / 2, y: z.h / 2, zoom };
    if (s === 'town') {
      const gd = g.buildings.find((b) => b.id === 'guild')!;
      c.x = (gd.x + 1.5) * TILE;
      c.y = (gd.y + 2) * TILE;
    }
    cams.set(s, c);
    clampCam(s, c);
  }
  return c;
}
function clampCam(s: SceneKey, c: Camera): void {
  const z = sceneSize(s);
  const fit = fitZoom(s);
  c.zoom = Math.max(fit * 0.95, Math.min(4, c.zoom));
  const hw = W / 2 / c.zoom;
  const hh = H / 2 / c.zoom;
  c.x = hw * 2 >= z.w ? z.w / 2 : Math.max(hw, Math.min(z.w - hw, c.x));
  c.y = hh * 2 >= z.h ? z.h / 2 : Math.max(hh, Math.min(z.h - hh, c.y));
}
function toWorld(sx: number, sy: number): { x: number; y: number } {
  const c = camOf(scene);
  return { x: c.x + (sx - W / 2) / c.zoom, y: c.y + (sy - H / 2) / c.zoom };
}
function setScene(s: SceneKey): void {
  scene = s;
  hoverUid = 0;
  hoverTile = null;
  if (s !== 'town') {
    placing = null;
    roadMode = false;
  }
  renderUi(true);
}

// ── 共用片段 ──
function bars(m: Adventurer): string {
  const p = pct(m.hp, maxHp(m));
  return `<div class="hp ${p < 40 ? 'low' : ''}"><i style="width:${p}%"></i></div><div class="hp xp"><i style="width:${pct(m.xp, xpToNext(m.lv))}%"></i></div>`;
}
function phaseText(e: Expedition): string {
  const left = Math.max(0, Math.ceil(travelSeconds(e) - e.t));
  switch (e.phase) {
    case 'gather':
      return '在公會門口集合中';
    case 'depart':
      return '從南門出發中';
    case 'out':
      return `行軍中（還要 ${left} 秒）`;
    case 'fight':
      return `第 ${e.floor}／${DUNGEONS[e.dungeon].floors} 層戰鬥中`;
    case 'back':
      return `回程中（還要 ${left} 秒）`;
  }
}
function status(m: Adventurer): string {
  const e = g.expeditions.find((x) => x.party.includes(m.id));
  if (e) return `${DUNGEONS[e.dungeon].name}：${phaseText(e)}`;
  if (m.id === LORD_ID && !lordAvailable(g)) return `<span class="warn">昏迷休養中（到第 ${g.lordOutUntil} 天）</span>`;
  const u = live.units.find((x) => x.id === m.id);
  if (u?.downed) return '<span class="warn">在城外倒下，正在撤回</span>';
  if (u?.scene.startsWith('field')) {
    const f = FIELDS[u.scene.slice(6) as FieldId];
    return u.goal.type === 'toTown' ? `從${f.name}回來中` : `在${f.name}打怪`;
  }
  if (u?.goal.type === 'toField') return `前往${FIELDS[u.goal.field].name}`;
  if (m.hp < maxHp(m) * 0.5) return '<span class="warn">在鎮上養傷</span>';
  if (u?.goal.type === 'inside') {
    const uid = u.goal.uid;
    const b = g.buildings.find((x) => x.uid === uid);
    if (b) return `在${BUILDING_INFO[b.id].name}裡`;
  }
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

// ── 面板 ──
function viewBuild(): string {
  const opts = BUILDING_LIST.filter((id) => id !== 'guild')
    .map((id) => {
      const info = BUILDING_INFO[id];
      const c = buildCost(id, 1);
      const why = whyNotAfford(g, id);
      const s = shapeOf(id);
      return `<div class="card opt"><span class="name">${info.icon} ${info.name} <span class="sub">${s.w}×${s.h}${s.cells.length < s.w * s.h ? '（異形）' : ''}</span></span>
        <span class="desc">${info.desc(1)}</span>
        <span class="desc">${c.gold} 金幣${c.mats ? `・🪨${c.mats} 礦石` : ''}・${c.days} 天・維護 ${info.upkeep}／天${why ? `・<span class="warn">${why}</span>` : ''}</span>
        <button data-act="place" data-id="${id}" ${why ? 'disabled' : ''}>放置</button></div>`;
    })
    .join('');
  return `<p class="note">選一棟建築後，在地圖上點位置（綠色可以蓋、紅色不行），再按「確定」。門口那一格（白色箭頭）要能走得到。點地圖上的建築可以升級或拆除。</p>
    <div class="cards"><div class="card opt"><span class="name">🛣️ 鋪路</span><span class="desc">冒險者走在石板路上比草地快。點或拖曳格子鋪路，再點一次拆掉（每格 ${ROAD_COST} 金幣，拆路不退費）。</span>
      <button data-act="roadMode">${roadMode ? '鋪路中' : '開始鋪路'}</button></div>${opts}</div>`;
}

function viewGuild(): string {
  const busy = busyIds(g);
  const members = g.members
    .map((m) => {
      const key = `dismiss:${m.id}`;
      const btn =
        m.id === LORD_ID || busy.has(m.id)
          ? ''
          : `<button class="danger" data-act="dismiss" data-id="${m.id}" ${whyNotDismiss(g, m.id) ? 'disabled' : ''}>${confirming === key ? '確定解雇？' : '解雇'}</button>`;
      const pay = m.id === LORD_ID ? '' : `<span class="sub">薪水 ${salary(m)}／天</span>`;
      return `<div class="card">${advCard(m, `<div class="row"><span class="sub">${status(m)}</span>${pay}<span class="right"></span><button data-act="findUnit" data-id="${m.id}">📍</button>${btn}</div>`)}</div>`;
    })
    .join('');
  return `<h3 class="sec">成員 ${hiredCount(g)}/${capacity(g)}</h3><div class="cards">${members}</div>
    <h3 class="sec">來訪的冒險者</h3><div class="cards">${visitorCards() || '<p class="note">目前沒有冒險者來訪。蓋酒館、提高聲望，或讓領主張貼招募。地圖上名字前有「？」的就是來訪者。</p>'}</div>`;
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
  const busy = busyIds(g);
  const trips = g.expeditions
    .map((e) => {
      const fighting = e.phase === 'fight';
      const progress = e.phase === 'out' || e.phase === 'back' ? Math.min(1, e.t / travelSeconds(e)) : fighting ? (e.floor - 1) / DUNGEONS[e.dungeon].floors : 0;
      return `<div class="card"><div class="top"><span class="name">⚔️ ${DUNGEONS[e.dungeon].name}</span><span class="right sub">${phaseText(e)}</span></div>
        <div class="sub">${e.party.map((id) => g.members.find((m) => m.id === id)).filter((m): m is Adventurer => !!m).map(who).join('、')}</div>
        <div class="hp xp"><i style="width:${Math.round(progress * 100)}%"></i></div>
        <div class="sub">${e.lines.slice(-2).map((l) => esc(l.replace(/^── /, ''))).join('<br>')}</div>
        <div class="row">${fighting ? `<button data-act="watch" data-id="${e.id}">👁 在主畫面觀看</button>` : ''}
          ${e.phase !== 'gather' ? `<button data-act="pipShow" data-id="${e.id}">🖼 小視窗</button>` : `<button class="danger" data-act="cancelGather" data-id="${e.id}">取消</button>`}</div></div>`;
    })
    .join('');
  const dungeons = DUNGEONS.map((d, i) => {
    if (i > g.cleared) return `<div class="card dim"><div class="top"><span class="name">🔒 ？？？</span><span class="sub">攻破前一個地城後開放</span></div></div>`;
    const done = i < g.cleared;
    return `<button class="card ${i === questDungeon ? 'sel' : ''}" data-act="dungeon" data-i="${i}">
      <div class="top"><span class="name">${done ? '✅' : '⚔️'} ${d.name}</span><span class="sub">建議 ${d.rank} 級</span>
      <span class="right sub">${d.floors} 層・單程 ${d.travel} 秒</span></div>
      <div class="sub">${d.monsters.join('、')}・首領：${d.boss}${done ? '（已攻破，可再來練功）' : ''}</div></button>`;
  }).join('');
  party = party.filter((id) => g.members.some((m) => m.id === id) && !busy.has(id));
  const pool = g.members
    .filter((m) => !busy.has(m.id))
    .map((m) => {
      const on = party.includes(m.id);
      const ko = m.id === LORD_ID && g.lordOutUntil >= g.day;
      return `<button class="card ${on ? 'sel' : ''}" data-act="member" data-id="${m.id}" ${ko ? 'disabled' : ''}>${advCard(m, `<div class="sub">${status(m)}</div>`)}</button>`;
    })
    .join('');
  const why = whyNotSend(g, questDungeon, party);
  const d = DUNGEONS[questDungeon];
  const sel = party.map((id) => g.members.find((m) => m.id === id)!);
  const avg = sel.length ? sel.reduce((s, m) => s + m.lv, 0) / sel.length : 0;
  const hints: string[] = [];
  if (sel.length && avg < d.rank) hints.push(`<span class="warn">平均 ${avg.toFixed(1)} 級，低於建議的 ${d.rank} 級，很可能有人回不來。</span>`);
  const hurt = sel.filter((m) => m.hp < maxHp(m) * 0.6);
  if (hurt.length) hints.push(`<span class="warn">${hurt.map(who).join('、')}還帶著傷。</span>`);
  if (sel.length && !sel.some((m) => m.cls === 'priest')) hints.push('沒有牧師：倒下的人比較容易死。');
  const reports = g.reports
    .map((r, i) => {
      const body =
        openReport === i
          ? `<div class="report">${r.lines.map((l) => (l.startsWith('──') ? `<div class="floor">${esc(l.slice(3))}</div>` : `<div>${esc(l)}</div>`)).join('')}</div>`
          : '';
      return `<button class="card" data-act="report" data-i="${i}"><div class="top"><span class="name ${r.good ? 'good' : ''}">${esc(r.title)}</span><span class="right sub">${dateLabel(r.day)}</span></div>${body}</button>`;
    })
    .join('');
  const dead = g.dead.length
    ? `<h3 class="sec">陣亡名單</h3><div class="cards">${g.dead.map((x) => `<div class="card dim">💀 ${esc(x.name)}（${CLASS_INFO[x.cls].name} ${x.lv} 級）— ${dateLabel(x.day)}，${esc(x.where)}</div>`).join('')}</div>`
    : '';
  return `
    ${trips ? `<h3 class="sec">出征中的隊伍</h3><div class="cards">${trips}</div>` : ''}
    <div class="row" style="display:flex;gap:8px;align-items:center;margin-top:10px"><span class="note" style="margin:0;flex:1">出征時自動跳出戰鬥小視窗</span>
      <button data-act="pipToggle">${pipOn ? '開' : '關'}</button></div>
    <h3 class="sec">地城</h3><div class="cards">${dungeons}</div>
    <h3 class="sec">編隊（最多 ${MAX_PARTY} 人，已選 ${party.length}）</h3>
    <p class="note">按下出發後，隊員會先走回公會門口集合，到齊後一起從南門出發。</p>
    <div class="cards">${pool || '<p class="note">所有人都編進隊伍了。</p>'}</div>
    <p class="note">${hints.join('<br>')}</p>
    <button class="primary" style="width:100%" data-act="send" ${why ? 'disabled' : ''}>${why ?? `集合出發：${d.name}`}</button>
    <h3 class="sec">戰報</h3><div class="cards">${reports || '<p class="note">還沒有隊伍回來。</p>'}</div>${dead}`;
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
    <h3 class="sec">領主要做什麼？</h3>
    <p class="note">${can ? '效果持續到你改變為止，地圖上頭戴王冠的就是你。「練劍」時你也會出城打怪。' : '領主現在無法行動。'}</p>
    <div class="cards">${acts}</div>
    <h3 class="sec">領主的裝備</h3>
    <p class="note">由金庫出錢，需要武器店與防具店；商店等級越高能打造越好的。</p>
    <div class="chips">${gear}</div>
    <h3 class="sec">說明</h3>
    <details class="howto"><summary>怎麼玩？</summary><ul>
      <li><b>目標</b>：一年（120 天）內攻破最深處的「深淵之門」，打倒深淵之主。</li>
      <li><b>地圖</b>：拖曳可以移動，雙指或滾輪可以縮放。上方的標籤可以切換到練怪區或正在打的地城。</li>
      <li><b>建設</b>：建築有不同的大小與形狀，可以擺在城鎮裡任何空地。冒險者在石板路上走得比較快。</li>
      <li><b>冒險者</b>會自己逛酒館、旅店、商店與訓練場，也會沿著小路到城外的練怪區打怪。在城外倒下不會死。</li>
      <li><b>出征</b>：編好隊伍後，隊員先在公會集合，再一起出發。戰鬥小視窗會即時顯示行軍與地城戰鬥。地城裡的陣亡是永久的；領主不會死，但會昏迷休養。</li>
      <li>右上角可以暫停或 2×／4× 倍速，電腦可按空白鍵暫停。進度自動存在這台裝置的瀏覽器裡。</li>
    </ul></details>
    <h3 class="sec">最近發生的事</h3>
    ${viewLog()}
    <h3 class="sec">其他</h3>
    <button class="danger" data-act="newGame">${confirming === 'newGame' ? '確定放棄這一局、重新開始？' : '重新開始一局'}</button>`;
}

function boardNew(): number {
  return g.quests.filter((q) => !q.accepted).length;
}

function questProgress(q: Quest): string {
  if (q.kind === 'hunt') return `${q.progress}／${q.count}`;
  if (q.kind === 'collect') return `倉庫有 ${g.items[q.target as MatId] ?? 0}／${q.count}`;
  if (q.kind === 'craft') return `庫存 ${stockOf(g, q.target as ItemId)}／${q.count}`;
  return '攻破即完成';
}

function questCard(q: Quest): string {
  const reward = `💰${q.gold}・⭐${q.fame}${bagText(q.reward) ? `・${bagText(q.reward)}` : ''}`;
  const left = q.deadline - g.day + 1;
  const deliver = q.kind === 'collect' || q.kind === 'craft';
  const whyD = deliver ? whyNotDeliver(g, q.id) : null;
  const whyA = whyNotAccept(g, q.id);
  const key = `abandon:${q.id}`;
  return `<div class="card"><div class="top"><span class="name">${esc(questTitle(q))}</span></div>
    <div class="sub">委託人：${questClient(q)}・報酬 ${reward}・<span class="${left <= 2 ? 'warn' : ''}">剩 ${left} 天</span></div>
    ${q.accepted ? `<div class="sub">進度：${questProgress(q)}</div>` : ''}
    <div class="row"><span class="right"></span>
      ${q.accepted
        ? `${deliver ? `<button class="primary" data-act="deliver" data-id="${q.id}" ${whyD ? 'disabled' : ''}>交付</button>` : ''}
           <button class="danger" data-act="abandon" data-id="${q.id}">${confirming === key ? `確定放棄？（聲望 −${FAIL_FAME}）` : '放棄'}</button>`
        : `${whyA ? `<span class="sub warn">${whyA}</span>` : ''}<button data-act="accept" data-id="${q.id}" ${whyA ? 'disabled' : ''}>接受</button>`}
    </div></div>`;
}

function viewBoard(): string {
  const mine = g.quests.filter((q) => q.accepted);
  const board = g.quests.filter((q) => !q.accepted);
  return `<p class="note">接受委託後要在期限內完成；收集與製作委託要從倉庫交付，討伐與地城委託完成時自動領獎。接了沒做完會扣聲望 ${FAIL_FAME}。</p>
    <h3 class="sec">進行中（${mine.length}／${ACTIVE_MAX}）</h3><div class="cards">${mine.map(questCard).join('') || '<p class="note">還沒接任何委託。</p>'}</div>
    <h3 class="sec">告示板</h3><div class="cards">${board.map(questCard).join('') || '<p class="note">告示板上暫時沒有新委託，過幾天再來看看。</p>'}</div>`;
}

function viewStore(): string {
  const mats = MAT_LIST.map((m) => `<div class="card"><span class="name">${MATS[m].icon} ${MATS[m].name}</span> <b style="float:right">${g.items[m] ?? 0}</b></div>`).join('');
  const shops = SHOP_LIST.map((sh) => {
    const lv = levelOf(g, sh);
    const info = BUILDING_INFO[sh];
    if (lv === 0) return `<div class="card dim"><div class="name">${info.icon} ${info.name}</div><div class="sub">還沒蓋（或還在施工）。</div></div>`;
    const c = g.craft[sh];
    const off = g.craftOff.includes(sh);
    const items = ITEM_LIST.filter((i) => RECIPES[i].shop === sh)
      .map((i) => {
        const r = RECIPES[i];
        const locked = r.lv > lv;
        return `<div class="sub">${r.icon} ${r.name}：${locked ? `需要 ${r.lv} 級商店` : `庫存 <b>${stockOf(g, i)}</b>／${stockCap(i, lv)}`}・材料 ${bagText(r.cost)}${i === 'potion' && lv > 1 ? `（一次做 ${craftYield(i, lv)} 瓶）` : ''}</div>`;
      })
      .join('');
    const status = off
      ? '<span class="warn">暫停生產</span>'
      : c
        ? `⚒ 正在做${RECIPES[c.item].name}（${Math.round((c.t / craftTime(c.item, lv)) * 100)}%）`
        : nextCraft(g, sh)
          ? '準備開工'
          : '<span class="warn">缺少素材或庫存已滿</span>';
    return `<div class="card"><div class="top"><span class="name">${info.icon} ${info.name}（${lv} 級）</span><span class="right sub">${status}</span></div>
      ${items}
      <div class="row"><span class="right"></span><button data-act="toggleCraft" data-s="${sh}">${off ? '恢復生產' : '暫停生產'}</button></div></div>`;
  }).join('');
  return `<p class="note">冒險者打倒魔物會帶回素材。商店會自動用素材生產商品，冒險者只能買有庫存的東西；出征的藥水也從藥鋪庫存拿。礦石同時是蓋建築的材料，不夠時可以暫停武器店的生產。</p>
    <h3 class="sec">素材</h3><div class="cards" style="grid-template-columns:repeat(auto-fill,minmax(120px,1fr))">${mats}</div>
    <h3 class="sec">商店與庫存</h3><div class="cards">${shops}</div>`;
}

function eventHtml(): string {
  if (eventResult) {
    return `<h3>${eventResult.title}</h3><p>${esc(eventResult.text)}</p><div class="actions"><button class="primary" data-act="eventDone">繼續</button></div>`;
  }
  if (!g.event) return '';
  const def = EVENTS[g.event.id];
  const choices = def.choices
    .map((c, i) => {
      const why = whyNotChoose(g, i);
      return `<button class="card" data-act="choose" data-i="${i}" ${why ? 'disabled' : ''}><div class="name">${c.label}</div>${why ? `<div class="sub warn">${why}</div>` : ''}</button>`;
    })
    .join('');
  return `<h3>${def.title}</h3><p>${esc(def.text(g, g.event))}</p>
    <p class="note">💰 ${g.gold}・${bagText(g.items) || '倉庫是空的'}</p><div class="cards">${choices}</div>`;
}

function viewLog(): string {
  return `<div class="log">${[...g.log].reverse().map((l) => `<div>${esc(l)}</div>`).join('')}</div>`;
}

// ── 對話框 ──
function buildingHtml(uid: number): string {
  const b = g.buildings.find((x) => x.uid === uid);
  if (!b) return '<p class="note">這棟建築已經不在了。</p>';
  const info = BUILDING_INFO[b.id];
  const why = whyNotUpgrade(g, uid);
  const next = b.lv < MAX_BUILDING_LEVEL ? buildCost(b.id, b.lv + 1) : null;
  const key = `demolish:${uid}`;
  return `<h3>${info.icon} ${info.name}（${b.lv} 級）</h3>
    <p>${b.building > 0 ? `🔨 施工中，還要 ${b.building} 天。` : ''}${info.desc(b.building > 0 && b.lv > 1 ? b.lv - 1 : b.lv)}</p>
    <p class="note">維護費 ${info.upkeep * b.lv}／天</p>
    ${b.id === 'weapon' || b.id === 'armor' || b.id === 'apothecary' ? `<p class="note">${ITEM_LIST.filter((i) => RECIPES[i].shop === b.id).map((i) => `${RECIPES[i].icon}${RECIPES[i].name} 庫存 ${stockOf(g, i)}`).join('・')}<br>生產與庫存詳見「📦 倉庫」。</p>` : ''}
    ${next ? `<p>升到 ${b.lv + 1} 級：${info.desc(b.lv + 1)}<br><span class="note">${next.gold} 金幣${next.mats ? `・🪨${next.mats} 礦石` : ''}・${next.days} 天</span>${why ? `<br><span class="warn">${why}</span>` : ''}</p>` : '<p class="note">已經是最高等級。</p>'}
    <div class="actions">
      ${next ? `<button class="primary" data-act="upgrade" data-uid="${uid}" ${why ? 'disabled' : ''}>升級</button>` : ''}
      ${whyNotDemolish(g, uid) ? '' : `<button class="danger" data-act="demolish" data-uid="${uid}">${confirming === key ? '確定拆除？（不退費）' : '拆除'}</button>`}
    </div>`;
}

function unitHtml(id: number): string {
  const v = g.visitors.find((x) => x.id === id);
  if (v) return `<h3>想加入公會的冒險者</h3><div class="cards">${visitorCards(id)}</div>`;
  const m = g.members.find((x) => x.id === id);
  if (!m) return '<p class="note">這個人已經不在了。</p>';
  const busy = busyIds(g).has(m.id);
  return `<h3>${CLASS_INFO[m.cls].icon} ${who(m)}</h3><div class="card">${advCard(m, `<div class="row sub">${status(m)}</div>`)}</div>
    <p class="note">${CLASS_INFO[m.cls].desc}</p>
    ${busy ? '' : `<div class="actions"><button data-act="toQuest" data-id="${m.id}">編入出征隊伍</button></div>`}`;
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

// ── 介面更新 ──
const lastHtml = new WeakMap<HTMLElement, string>();
let pointerInUi = false;
function setHtml(el: HTMLElement, html: string): void {
  if (lastHtml.get(el) === html) return;
  lastHtml.set(el, html);
  el.innerHTML = html;
}

function activeExps(): Expedition[] {
  return g.expeditions.filter((e) => e.phase !== 'gather');
}

function renderUi(force = false): void {
  if (pointerInUi && !force) return;
  const remain = Math.max(0, YEAR_DAYS - g.day + 1);
  const hour = Math.floor(6 + (g.time / DAY_SECONDS) * 18);
  setHtml(
    $('hud'),
    `<div class="row"><span>📅 <b>${dateLabel(Math.min(g.day, YEAR_DAYS))}</b> ${g.over ? '' : `${hour}:00`}</span>${g.over ? '' : `<span class="rem">剩 ${remain} 天</span>`}</div>
    <div class="row"><span class="gold">💰 <b>${g.gold}</b></span><span title="礦石">🪨 <b>${g.items.ore ?? 0}</b></span><span>⭐ <b>${g.fame}</b></span></div><div class="clock"><i id="clockBar"></i></div>`,
  );
  setHtml(
    $('speed'),
    SPEEDS.map((s) => `<button class="${s === speed ? 'on' : ''}" data-act="speed" data-s="${s}" aria-label="${s === 0 ? '暫停' : `${s} 倍速`}">${s === 0 ? '⏸' : `${s}×`}</button>`).join(''),
  );
  // 場景標籤
  const count = (s: SceneKey) => live.units.filter((u) => u.scene === s).length;
  const chips = [`<button class="ui ${scene === 'town' ? 'on' : ''}" data-act="scene" data-s="town">🏰 城鎮</button>`];
  for (const f of FIELD_LIST) {
    const locked = g.fame < FIELDS[f].fame;
    const s = fieldScene(f);
    chips.push(
      `<button class="ui ${scene === s ? 'on' : ''}" data-act="scene" data-s="${s}" ${locked ? 'disabled' : ''}>${FIELDS[f].icon} ${FIELDS[f].name}${locked ? ` 🔒聲望${FIELDS[f].fame}` : ` ${fieldRank(f, g.day)} 級・${count(s)} 人`}</button>`,
    );
  }
  for (const e of g.expeditions.filter((x) => x.phase === 'fight')) {
    const s = dungeonScene(e);
    chips.push(`<button class="ui ${scene === s ? 'on' : ''}" data-act="scene" data-s="${s}">⚔️ ${DUNGEONS[e.dungeon].name} 第 ${e.floor} 層</button>`);
  }
  setHtml($('scenes'), chips.join(''));
  setHtml(
    $('ticker'),
    g.log
      .slice(-3)
      .reverse()
      .map((l) => `<div>${esc(l)}</div>`)
      .join(''),
  );
  setHtml(
    $('nav'),
    NAV.map(
      ([p, icon, name]) =>
        `<button class="${panel === p ? 'on' : ''}" data-act="nav" data-p="${p}"><span class="i">${icon}</span>${name}${p === 'quest' && g.unread > 0 ? `<span class="badge">${g.unread}</span>` : ''}${p === 'board' && boardNew() > 0 ? `<span class="badge">${boardNew()}</span>` : ''}</button>`,
    ).join(''),
  );
  // 擺放／鋪路的提示列
  const banner = $('banner');
  if (placing) {
    const info = BUILDING_INFO[placing.id];
    const why = whyNotBuild(g, placing.id, placing.x, placing.y);
    const s = shapeOf(placing.id);
    setHtml(
      banner,
      `<span>放置 ${info.icon} ${info.name}（${s.w}×${s.h}）：${why ? `<span class="why">${why}</span>` : '<span class="okk">可以蓋在這裡</span>'}</span>
      <button data-act="confirmPlace" ${why ? 'disabled' : ''}>✔ 確定</button><button data-act="cancelPlace">取消</button>`,
    );
    banner.hidden = false;
  } else if (roadMode) {
    setHtml(banner, `<span>🛣️ 點或拖曳格子鋪路／拆路（每格 ${ROAD_COST} 金幣）。雙指可移動地圖。</span><button data-act="roadDone">完成</button>`);
    banner.hidden = false;
  } else banner.hidden = true;
  canvas.classList.toggle('placing', !!placing || roadMode);
  // 面板
  if (panel) {
    $('panel').hidden = false;
    setHtml($('panelTitle'), PANEL_TITLE[panel]);
    setHtml($('view'), { build: viewBuild, quest: viewQuest, board: viewBoard, guild: viewGuild, store: viewStore, lord: viewLord }[panel]());
  } else $('panel').hidden = true;
  // 對話框
  if (modal) {
    const html = modal.kind === 'building' ? buildingHtml(modal.uid) : modal.kind === 'unit' ? unitHtml(modal.id) : modal.kind === 'event' ? eventHtml() : overHtml();
    setHtml($('sheet'), html + (modal.kind === 'over' || modal.kind === 'event' ? '' : `<div class="actions"><button data-act="close">關閉</button></div>`));
    $('modal').hidden = false;
  } else $('modal').hidden = true;
  renderPipFrame();
}

// ── 戰鬥小視窗 ──
function pipTarget(): Expedition | undefined {
  const list = activeExps();
  if (list.length === 0) return undefined;
  return list.find((e) => e.id === pipExp) ?? list[0];
}
function renderPipFrame(): void {
  const e = pipTarget();
  const show = pipOn && !!e && scene !== dungeonScene(e!);
  $('pip').hidden = !show;
  $('stage').classList.toggle('has-pip', show);
  $('pip').classList.toggle('min', pipMin);
  if (!show || !e) return;
  const n = activeExps().length;
  setHtml($('pipTitle'), `⚔️ ${DUNGEONS[e.dungeon].name}・${phaseText(e)}${n > 1 ? `（${activeExps().indexOf(e) + 1}/${n}）` : ''}`);
  setHtml($('pipMin'), pipMin ? '＋' : '–');
}
function drawPip(): void {
  const e = pipTarget();
  if ($('pip').hidden || pipMin || !e) return;
  const w = pipCanvas.clientWidth;
  const h = pipCanvas.clientHeight;
  if (w === 0) return;
  if (pipCanvas.width !== Math.round(w * DPR)) {
    pipCanvas.width = Math.round(w * DPR);
    pipCanvas.height = Math.round(h * DPR);
  }
  if (e.phase === 'fight') {
    const s = dungeonScene(e);
    const z = sceneSize(s);
    const zoom = Math.min(w / z.w, h / z.h);
    drawScene(pipCtx, g, live, { scene: s, cam: { x: z.w / 2, y: z.h / 2, zoom }, w, h, dpr: DPR, selected: null, hoverUid: 0, ghost: null, roadMode: false, hoverTile: null, mini: true });
  } else drawTravel(pipCtx, g, live, e.id, w, h, DPR);
}

// ── 遊戲迴圈 ──
let last = performance.now();
let acc = 0;
let uiT = 0;
let saveT = 0;

function frame(now: number): void {
  const dt = Math.min(0.25, (now - last) / 1000);
  last = now;
  const running = speed > 0 && !modal && !g.over;
  $('paused').hidden = speed !== 0 || !!g.over;
  if (running) {
    acc += dt * speed;
    let newDay = false;
    while (acc >= STEP) {
      acc -= STEP;
      if (step(g, live, STEP)) newDay = true;
      if (g.over) break;
    }
    // 新出發的隊伍：自動跳出小視窗
    for (const e of activeExps()) {
      if (seenDepart.has(e.id)) continue;
      seenDepart.add(e.id);
      if (pipOn) {
        pipExp = e.id;
        pipMin = false;
      }
    }
    // 正在看的地城打完了，回到城鎮
    if (scene.startsWith('dungeon') && !g.expeditions.some((e) => dungeonScene(e) === scene && e.phase === 'fight')) setScene('town');
    if (newDay || g.over) save();
    if (g.event && !modal) {
      modal = { kind: 'event' };
      renderUi(true);
    }
    if (g.over && !modal) {
      modal = { kind: 'over' };
      renderUi(true);
    }
  }
  saveT += dt;
  if (saveT > 3) {
    saveT = 0;
    save();
  }
  uiT += dt;
  if (uiT > 0.35) {
    uiT = 0;
    renderUi();
  }
  const bar = document.getElementById('clockBar');
  if (bar) bar.style.width = `${pct(g.time, DAY_SECONDS)}%`;
  const cam = camOf(scene);
  if (scene.startsWith('dungeon') && now - lastDrag > 3000) {
    const us = live.units.filter((u) => u.scene === scene);
    const ms = live.monsters.filter((m) => m.scene === scene);
    const all = [...us, ...ms];
    if (all.length > 0) {
      const tx = all.reduce((a, o) => a + o.x, 0) / all.length;
      const ty = all.reduce((a, o) => a + o.y, 0) / all.length;
      cam.x += (tx - cam.x) * Math.min(1, dt * 3);
      cam.y += (ty - cam.y) * Math.min(1, dt * 3);
      clampCam(scene, cam);
    }
  }
  let ghost: Ghost | null = null;
  if (placing) ghost = { id: placing.id, x: placing.x, y: placing.y, ok: whyNotBuild(g, placing.id, placing.x, placing.y) === null };
  drawScene(ctx, g, live, { scene, cam, w: W, h: H, dpr: DPR, selected, hoverUid, ghost, roadMode, hoverTile, mini: false });
  drawPip();
  requestAnimationFrame(frame);
}

// ── 地圖的觸控與滑鼠 ──
const pointers = new Map<number, { x: number; y: number }>();
let drag: null | { sx: number; sy: number; cx: number; cy: number; moved: boolean; button: number } = null;
let pinch: null | { d: number; zoom: number; mx: number; my: number; cx: number; cy: number } = null;
let paint: null | { add: boolean; last: number } = null;
let lastDrag = 0;

function localPoint(ev: PointerEvent | WheelEvent | MouseEvent): { x: number; y: number } {
  const r = canvas.getBoundingClientRect();
  return { x: ev.clientX - r.left, y: ev.clientY - r.top };
}
function tileAt(sx: number, sy: number): Tile {
  const w = toWorld(sx, sy);
  return { x: Math.floor(w.x / TILE), y: Math.floor(w.y / TILE) };
}
function paintAt(sx: number, sy: number): void {
  const t = tileAt(sx, sy);
  const i = tileIndex(t.x, t.y);
  if (!paint || paint.last === i || whyNotRoad(g, t.x, t.y)) return;
  paint.last = i;
  if (g.roads.includes(i) !== paint.add) toggleRoad(g, t.x, t.y);
}

canvas.addEventListener('pointerdown', (ev) => {
  canvas.setPointerCapture(ev.pointerId);
  const p = localPoint(ev);
  pointers.set(ev.pointerId, p);
  const cam = camOf(scene);
  if (pointers.size === 2) {
    const [a, b] = [...pointers.values()];
    pinch = { d: Math.hypot(a.x - b.x, a.y - b.y), zoom: cam.zoom, mx: (a.x + b.x) / 2, my: (a.y + b.y) / 2, cx: cam.x, cy: cam.y };
    drag = null;
    paint = null;
    return;
  }
  drag = { sx: p.x, sy: p.y, cx: cam.x, cy: cam.y, moved: false, button: ev.button };
  // 鋪路模式：左鍵（或單指）直接開始畫
  if (roadMode && scene === 'town' && ev.button === 0) {
    const t = tileAt(p.x, p.y);
    if (!whyNotRoad(g, t.x, t.y)) {
      paint = { add: !g.roads.includes(tileIndex(t.x, t.y)), last: -1 };
      paintAt(p.x, p.y);
    }
  }
});

canvas.addEventListener('pointermove', (ev) => {
  const p = localPoint(ev);
  const cam = camOf(scene);
  if (pointers.has(ev.pointerId)) pointers.set(ev.pointerId, p);
  if (pinch && pointers.size >= 2) {
    const [a, b] = [...pointers.values()];
    const d = Math.hypot(a.x - b.x, a.y - b.y);
    const mx = (a.x + b.x) / 2;
    const my = (a.y + b.y) / 2;
    cam.zoom = pinch.zoom * (d / Math.max(1, pinch.d));
    clampCam(scene, cam);
    cam.x = pinch.cx - (mx - pinch.mx) / cam.zoom;
    cam.y = pinch.cy - (my - pinch.my) / cam.zoom;
    clampCam(scene, cam);
    return;
  }
  if (paint) {
    paintAt(p.x, p.y);
    return;
  }
  if (drag) {
    const dx = p.x - drag.sx;
    const dy = p.y - drag.sy;
    if (!drag.moved && Math.hypot(dx, dy) > 6) drag.moved = true;
    if (drag.moved) {
      lastDrag = performance.now();
      cam.x = drag.cx - dx / cam.zoom;
      cam.y = drag.cy - dy / cam.zoom;
      clampCam(scene, cam);
    }
    return;
  }
  // 滑鼠移過去：高亮建築、跟著游標擺放
  if (ev.pointerType === 'mouse') hover(p.x, p.y);
});

function hover(sx: number, sy: number): void {
  if (scene !== 'town') {
    hoverUid = 0;
    return;
  }
  const t = tileAt(sx, sy);
  hoverTile = t;
  if (placing) {
    const s = shapeOf(placing.id);
    placing.x = t.x - Math.floor(s.w / 2);
    placing.y = t.y - Math.floor(s.h / 2);
    return;
  }
  hoverUid = t.x >= 0 && t.y >= 0 && t.x < TOWN_W ? occupancy(g.buildings)[tileIndex(t.x, t.y)] ?? 0 : 0;
}

function endPointer(ev: PointerEvent): void {
  const p = localPoint(ev);
  pointers.delete(ev.pointerId);
  if (pinch) {
    if (pointers.size < 2) pinch = null;
    drag = null;
    return;
  }
  const wasPaint = paint;
  paint = null;
  if (drag && !drag.moved && !wasPaint && ev.type === 'pointerup') tap(p.x, p.y, ev.pointerType);
  drag = null;
}
canvas.addEventListener('pointerup', endPointer);
canvas.addEventListener('pointercancel', endPointer);
canvas.addEventListener('pointerleave', (ev) => {
  if (ev.pointerType === 'mouse') {
    hoverUid = 0;
    hoverTile = null;
  }
});
canvas.addEventListener(
  'wheel',
  (ev) => {
    ev.preventDefault();
    const p = localPoint(ev);
    const cam = camOf(scene);
    const before = toWorld(p.x, p.y);
    cam.zoom *= Math.exp(-ev.deltaY * 0.0015);
    clampCam(scene, cam);
    const after = toWorld(p.x, p.y);
    cam.x += before.x - after.x;
    cam.y += before.y - after.y;
    clampCam(scene, cam);
  },
  { passive: false },
);
canvas.addEventListener('contextmenu', (ev) => ev.preventDefault());

function unitAt(w: { x: number; y: number }): number | null {
  let best: { id: number; d: number } | null = null;
  for (const u of live.units) {
    if (u.scene !== scene || u.goal.type === 'inside') continue;
    const d = Math.hypot(u.x - w.x, u.y - 9 - w.y);
    if (d < 12 && (!best || d < best.d)) best = { id: u.id, d };
  }
  return best?.id ?? null;
}

function tap(sx: number, sy: number, pointerType: string): void {
  const w = toWorld(sx, sy);
  const t = { x: Math.floor(w.x / TILE), y: Math.floor(w.y / TILE) };
  if (scene === 'town' && placing) {
    const s = shapeOf(placing.id);
    const nx = t.x - Math.floor(s.w / 2);
    const ny = t.y - Math.floor(s.h / 2);
    // 滑鼠：點一下就蓋；觸控：第一下選位置，第二下（同位置）確定
    const same = nx === placing.x && ny === placing.y;
    placing.x = nx;
    placing.y = ny;
    if ((pointerType === 'mouse' || same) && whyNotBuild(g, placing.id, nx, ny) === null) confirmPlace();
    renderUi(true);
    return;
  }
  if (scene === 'town' && roadMode) return;
  const uid = unitAt(w);
  if (uid !== null) {
    selected = uid;
    modal = { kind: 'unit', id: uid };
    renderUi(true);
    return;
  }
  if (scene === 'town') {
    const inBounds = t.x >= 0 && t.y >= 0 && t.x < TOWN_W && t.y < 22;
    const b = inBounds ? occupancy(g.buildings)[tileIndex(t.x, t.y)] : 0;
    if (b) {
      modal = { kind: 'building', uid: b };
      renderUi(true);
      return;
    }
    // 出口的小路或路牌：切換到練怪區／打開出征
    for (const f of FIELD_LIST) {
      const e = EXITS[FIELDS[f].exit];
      const sign = SIGN_AT[FIELDS[f].exit];
      const near = e.path.some((p) => Math.abs(p.x - t.x) + Math.abs(p.y - t.y) <= 1) || (Math.abs(sign.x - t.x) <= 1 && Math.abs(sign.y - t.y) <= 1);
      if (near && !inTown(t.x, t.y)) {
        if (g.fame >= FIELDS[f].fame) setScene(fieldScene(f));
        return;
      }
    }
    if (EXITS.gate.path.some((p) => Math.abs(p.x - t.x) <= 1 && p.y === t.y) && !inTown(t.x, t.y)) {
      panel = 'quest';
      renderUi(true);
      return;
    }
    if (inTown(t.x, t.y)) {
      panel = 'build';
      renderUi(true);
    }
    return;
  }
  if (scene.startsWith('field')) {
    const ent = fieldEntrance(scene.slice(6) as FieldId);
    if (Math.abs(ent.x - t.x) + Math.abs(ent.y - t.y) <= 2) setScene('town');
  }
}

/** 離畫面中央最近、可以蓋的位置（找不到就放在中央） */
function nearestSpot(id: BuildingId): Tile {
  const cam = camOf('town');
  const s = shapeOf(id);
  const cx = Math.floor(cam.x / TILE) - Math.floor(s.w / 2);
  const cy = Math.floor(cam.y / TILE) - Math.floor(s.h / 2);
  let best: { t: Tile; d: number } | null = null;
  for (let y = 0; y < 22; y++)
    for (let x = 0; x < TOWN_W; x++) {
      if (whyNotPlace(g.buildings, id, x, y) !== null) continue;
      const d = Math.abs(x - cx) + Math.abs(y - cy);
      if (!best || d < best.d) best = { t: { x, y }, d };
    }
  return best?.t ?? { x: cx, y: cy };
}

function confirmPlace(): void {
  if (!placing) return;
  const b = build(g, placing.id, placing.x, placing.y);
  if (b) {
    placing = null;
    save();
  }
}

// ── 按鈕 ──
document.addEventListener('pointerdown', (ev) => {
  pointerInUi = ev.target !== canvas;
});
document.addEventListener('pointerup', () => setTimeout(() => (pointerInUi = false), 0));

document.addEventListener('click', (ev) => {
  if (ev.target === $('modal')) {
    if (modal?.kind === 'event') return;
    modal = null;
    selected = null;
    renderUi(true);
    return;
  }
  if (ev.target === pipCanvas) {
    const e = pipTarget();
    if (e && e.phase === 'fight') setScene(dungeonScene(e));
    return;
  }
  const el = (ev.target as HTMLElement).closest<HTMLElement>('[data-act]');
  if (!el || (el as HTMLButtonElement).disabled) return;
  const act = el.dataset.act!;
  const num = (k: string) => Number(el.dataset[k]);
  const wasConfirming = confirming;
  confirming = '';
  switch (act) {
    case 'nav': {
      const p = el.dataset.p as Panel;
      panel = panel === p ? null : p;
      if (panel === 'quest') {
        g.unread = 0;
        openReport = g.reports.length > 0 ? 0 : -1;
        questDungeon = Math.min(questDungeon, g.cleared, DUNGEONS.length - 1);
      }
      break;
    }
    case 'closePanel':
      panel = null;
      break;
    case 'speed':
      speed = num('s');
      break;
    case 'scene':
      setScene(el.dataset.s as SceneKey);
      break;
    case 'place':
      placing = { id: el.dataset.id as BuildingId, x: 0, y: 0 };
      {
        const spot = nearestSpot(placing.id);
        placing.x = spot.x;
        placing.y = spot.y;
      }
      roadMode = false;
      panel = null;
      setScene('town');
      break;
    case 'confirmPlace':
      confirmPlace();
      break;
    case 'cancelPlace':
      placing = null;
      break;
    case 'roadMode':
      roadMode = true;
      placing = null;
      panel = null;
      setScene('town');
      break;
    case 'roadDone':
      roadMode = false;
      break;
    case 'close':
      modal = null;
      selected = null;
      break;
    case 'upgrade':
      upgrade(g, num('uid'));
      break;
    case 'demolish':
      if (wasConfirming === `demolish:${num('uid')}`) {
        demolish(g, num('uid'));
        modal = null;
      } else confirming = `demolish:${num('uid')}`;
      break;
    case 'recruit':
      recruit(g, num('id'));
      if (modal?.kind === 'unit') modal = null;
      break;
    case 'dismiss':
      if (wasConfirming === `dismiss:${num('id')}`) dismiss(g, num('id'));
      else confirming = `dismiss:${num('id')}`;
      break;
    case 'findUnit': {
      const u = live.units.find((x) => x.id === num('id'));
      if (u) {
        setScene(u.scene);
        const cam = camOf(u.scene);
        cam.x = u.x;
        cam.y = u.y;
        clampCam(u.scene, cam);
        selected = u.id;
        if (W < 900) panel = null;
      }
      break;
    }
    case 'toQuest':
      if (!party.includes(num('id')) && party.length < MAX_PARTY) party.push(num('id'));
      panel = 'quest';
      modal = null;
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
    case 'cancelGather':
      cancelGather(g, num('id'));
      break;
    case 'watch':
      setScene(dungeonScene(num('id')));
      if (W < 900) panel = null;
      break;
    case 'pipShow':
      pipOn = true;
      setPref(PIP_KEY, '1');
      pipExp = num('id');
      pipMin = false;
      break;
    case 'pipToggle':
      pipOn = !pipOn;
      setPref(PIP_KEY, pipOn ? '1' : '0');
      break;
    case 'pipClose':
      pipOn = false;
      setPref(PIP_KEY, '0');
      break;
    case 'pipMin':
      pipMin = !pipMin;
      break;
    case 'pipPrev':
    case 'pipNext': {
      const list = activeExps();
      const cur = pipTarget();
      if (cur && list.length > 1) {
        const i = list.indexOf(cur);
        pipExp = list[(i + (act === 'pipNext' ? 1 : list.length - 1)) % list.length].id;
      }
      break;
    }
    case 'report':
      openReport = openReport === num('i') ? -1 : num('i');
      break;
    case 'accept':
      acceptQuest(g, num('id'));
      break;
    case 'deliver':
      deliverQuest(g, num('id'));
      break;
    case 'abandon':
      if (wasConfirming === `abandon:${num('id')}`) abandonQuest(g, num('id'));
      else confirming = `abandon:${num('id')}`;
      break;
    case 'toggleCraft':
      toggleCraft(g, el.dataset.s as ShopId);
      break;
    case 'choose': {
      const title = g.event ? EVENTS[g.event.id].title : '';
      const text = chooseEvent(g, num('i'));
      if (text) eventResult = { title, text };
      break;
    }
    case 'eventDone':
      eventResult = null;
      modal = null;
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
  renderUi(true);
});

document.addEventListener('keydown', (e) => {
  if (e.key === 'Escape') {
    if (placing || roadMode) {
      placing = null;
      roadMode = false;
    } else if (modal && modal.kind !== 'event') modal = null;
    else panel = null;
    renderUi(true);
  }
  if (e.key === ' ' && !(e.target instanceof HTMLButtonElement)) {
    e.preventDefault();
    speed = speed === 0 ? 1 : 0;
    renderUi(true);
  }
});
document.addEventListener('visibilitychange', () => {
  if (document.hidden) save();
});

function startNew(): void {
  g = newGame((Date.now() ^ (Math.random() * 1e9)) | 0);
  live = makeLive(g);
  cams.clear();
  scene = 'town';
  panel = null;
  modal = null;
  placing = null;
  roadMode = false;
  party = [];
  questDungeon = 0;
  openReport = -1;
  speed = 1;
  save();
}

resize();
if (g.over) modal = { kind: 'over' };
else if (g.event) modal = { kind: 'event' };
renderUi(true);
requestAnimationFrame(frame);
