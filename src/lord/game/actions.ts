// 玩家在白天可以做的事。每個操作都有對應的 why* 檢查：回傳 null 代表可以做，否則是不能做的原因（給介面顯示）。
import {
  BUILDING_INFO,
  BuildingId,
  buildCost,
  DUNGEONS,
  GEAR_MAX,
  gearPrice,
  MAX_BUILDING_LEVEL,
  POTION_PRICE,
  ROAD_COST,
  gearItem,
  RECIPES,
} from './data';
import { stockOf, takeStock } from './economy';
import { inTown, occupancy, Placed, placedCells, tileIndex, whyNotPlace } from './world';
import {
  addLog,
  busyIds,
  buildings,
  Expedition,
  capacity,
  Game,
  hiredCount,
  levelOf,
  lord,
  LORD_ID,
  LordAction,
} from './state';

export const MAX_PARTY = 4;

// ── 建造 ──
/** 能不能在 (x, y) 蓋（x, y 是建築形狀的左上角） */
export function whyNotBuild(g: Game, id: BuildingId, x: number, y: number): string | null {
  const why = whyNotAfford(g, id);
  if (why) return why;
  return whyNotPlace(g.buildings, id, x, y);
}

/** 不看位置，只看錢、聲望與數量（給建築清單用） */
export function whyNotAfford(g: Game, id: BuildingId): string | null {
  const b = BUILDING_INFO[id];
  if (g.over) return '這一局已經結束';
  if (buildings(g, id).length >= b.limit) return b.limit === 1 ? '只能蓋一棟' : `最多 ${b.limit} 棟`;
  if (g.fame < b.fame) return `需要聲望 ${b.fame}`;
  const c = buildCost(id, 1);
  if (g.gold < c.gold) return '金幣不足';
  if ((g.items.ore ?? 0) < c.mats) return '礦石不足';
  return null;
}

export function build(g: Game, id: BuildingId, x: number, y: number): Placed | null {
  if (whyNotBuild(g, id, x, y)) return null;
  const c = buildCost(id, 1);
  g.gold -= c.gold;
  g.items.ore = (g.items.ore ?? 0) - c.mats;
  const p: Placed = { uid: g.nextUid++, id, x, y, lv: 1, building: c.days };
  g.buildings.push(p);
  // 蓋在路上的話，那幾格的路就拆掉
  const under = new Set(placedCells(id, x, y).cells.map((t) => tileIndex(t.x, t.y)));
  g.roads = g.roads.filter((r) => !under.has(r));
  addLog(g, `開始建造${BUILDING_INFO[id].name}（${c.days} 天後完工）。`);
  return p;
}

const byUid = (g: Game, uid: number) => g.buildings.find((b) => b.uid === uid);

export function whyNotUpgrade(g: Game, uid: number): string | null {
  const b = byUid(g, uid);
  if (g.over) return '這一局已經結束';
  if (!b) return '沒有這棟建築';
  if (b.building > 0) return '施工中';
  if (b.lv >= MAX_BUILDING_LEVEL) return '已經是最高等級';
  const c = buildCost(b.id, b.lv + 1);
  if (g.gold < c.gold) return '金幣不足';
  if ((g.items.ore ?? 0) < c.mats) return '礦石不足';
  return null;
}

export function upgrade(g: Game, uid: number): void {
  if (whyNotUpgrade(g, uid)) return;
  const b = byUid(g, uid)!;
  const c = buildCost(b.id, b.lv + 1);
  g.gold -= c.gold;
  g.items.ore = (g.items.ore ?? 0) - c.mats;
  b.lv++;
  b.building = c.days;
  addLog(g, `開始把${BUILDING_INFO[b.id].name}升到 ${b.lv} 級（${c.days} 天，期間照常營業）。`);
}

export function whyNotDemolish(g: Game, uid: number): string | null {
  const b = byUid(g, uid);
  if (!b) return '沒有這棟建築';
  if (b.id === 'guild') return '公會不能拆';
  return null;
}

/** 拆除不退費 */
export function demolish(g: Game, uid: number): void {
  if (whyNotDemolish(g, uid)) return;
  addLog(g, `拆除了${BUILDING_INFO[byUid(g, uid)!.id].name}。`);
  g.buildings = g.buildings.filter((b) => b.uid !== uid);
}

// ── 道路 ──
export function whyNotRoad(g: Game, x: number, y: number): string | null {
  if (!inTown(x, y)) return '只能鋪在城鎮裡';
  if (occupancy(g.buildings)[tileIndex(x, y)] !== 0) return '這裡有建築';
  if (!g.roads.includes(tileIndex(x, y)) && g.gold < ROAD_COST) return '金幣不足';
  return null;
}

/** 鋪路或拆路（拆路不退費）。回傳這格現在是不是路 */
export function toggleRoad(g: Game, x: number, y: number): boolean {
  const i = tileIndex(x, y);
  if (whyNotRoad(g, x, y)) return g.roads.includes(i);
  if (g.roads.includes(i)) {
    g.roads = g.roads.filter((r) => r !== i);
    return false;
  }
  g.gold -= ROAD_COST;
  g.roads.push(i);
  return true;
}

// ── 公會 ──
export function whyNotRecruit(g: Game, visitorId: number): string | null {
  const v = g.visitors.find((x) => x.id === visitorId);
  if (g.over) return '這一局已經結束';
  if (!v) return '這位冒險者已經離開';
  if (hiredCount(g) >= capacity(g)) return '公會已滿（升級公會可增加上限）';
  if (g.gold < v.fee) return '金幣不足';
  return null;
}

export function recruit(g: Game, visitorId: number): void {
  if (whyNotRecruit(g, visitorId)) return;
  const i = g.visitors.findIndex((x) => x.id === visitorId);
  const v = g.visitors[i];
  g.visitors.splice(i, 1);
  g.gold -= v.fee;
  const { until: _u, fee: _f, ...a } = v;
  g.members.push({ ...a, joined: g.day });
  addLog(g, `${v.name}加入了公會。`);
}

export function whyNotDismiss(g: Game, id: number): string | null {
  if (id === LORD_ID) return '領主不能解雇自己';
  if (busyIds(g).has(id)) return '已經編進出征隊伍';
  if (!g.members.some((m) => m.id === id)) return '不是公會成員';
  return null;
}

export function dismiss(g: Game, id: number): void {
  if (whyNotDismiss(g, id)) return;
  const m = g.members.find((x) => x.id === id)!;
  g.members = g.members.filter((x) => x.id !== id);
  addLog(g, `${m.name}離開了公會。`);
}

// ── 出征 ──
export function whyNotSend(g: Game, dungeon: number, ids: number[]): string | null {
  if (g.over) return '這一局已經結束';
  if (dungeon < 0 || dungeon >= DUNGEONS.length) return '沒有這個地城';
  if (dungeon > g.cleared) return '先攻破前一個地城';
  if (ids.length === 0) return '至少選一位隊員';
  if (ids.length > MAX_PARTY) return `一隊最多 ${MAX_PARTY} 人`;
  if (new Set(ids).size !== ids.length) return '隊員重複';
  const busy = busyIds(g);
  for (const id of ids) {
    const m = g.members.find((x) => x.id === id);
    if (!m) return '有人不是公會成員';
    if (busy.has(id)) return `${m.id === LORD_ID ? '領主' : m.name}已經編進別的隊伍`;
    if (id === LORD_ID && g.lordOutUntil >= g.day) return '領主昏迷中，需要休養';
  }
  return null;
}

/** 編好隊伍：隊員先到公會門口集合，到齊後才一起出發（即時進行，見 sim.ts） */
export function send(g: Game, dungeon: number, ids: number[]): Expedition | null {
  if (whyNotSend(g, dungeon, ids)) return null;
  const e: Expedition = {
    id: g.nextUid++,
    dungeon,
    party: [...ids],
    phase: 'gather',
    t: 0,
    floor: 0,
    left: [],
    potions: {},
    gold: 0,
    items: {},
    kills: 0,
    dead: [],
    ko: [],
    floorsCleared: 0,
    lines: [],
    result: null,
    departedDay: g.day,
  };
  g.expeditions.push(e);
  addLog(g, `前往${DUNGEONS[dungeon].name}的隊伍在公會門口集合。`);
  return e;
}

/** 集合完畢、出發的瞬間：從藥鋪的庫存買藥水（每人最多藥鋪等級瓶）。
 * 領主的藥水直接拿，其他人自掏腰包（錢流回領主）；庫存不夠就少帶 */
export function provision(g: Game, e: Expedition): void {
  const max = levelOf(g, 'apothecary');
  let earned = 0;
  for (const id of e.party) {
    e.potions[id] = 0;
    const m = g.members.find((x) => x.id === id);
    if (!m) continue;
    for (let i = 0; i < max && stockOf(g, 'potion') > 0; i++) {
      if (m.id !== LORD_ID) {
        if (m.gold < POTION_PRICE) break;
        m.gold -= POTION_PRICE;
        earned += POTION_PRICE;
      }
      takeStock(g, 'potion');
      e.potions[id]++;
    }
  }
  g.gold += earned;
  g.stats.income += earned;
  g.ledger.shop += earned;
  g.stats.expeditions++;
  e.departedDay = g.day;
}

/** 取消還在集合中的隊伍 */
export function cancelGather(g: Game, id: number): void {
  g.expeditions = g.expeditions.filter((e) => !(e.id === id && e.phase === 'gather'));
}

// ── 領主 ──
export const LORD_ACTIONS: Record<LordAction, { name: string; desc: string }> = {
  rest: { name: '休息', desc: '領主額外回復 30% 血量' },
  patrol: { name: '巡視市集', desc: '今天商店與酒館的收入 +50%' },
  oversee: { name: '督工', desc: '所有施工中的建築多推進 1 天' },
  recruit: { name: '張貼招募', desc: '今天一定會有冒險者來訪（花 20 金幣）' },
  train: { name: '練劍', desc: '領主得到經驗' },
};
export const RECRUIT_POSTER = 20;

export function setLordAction(g: Game, a: LordAction): void {
  g.lordAction = a;
}

/** 領主的裝備由金庫出錢打造，需要對應的商店 */
export function whyNotLordGear(g: Game, kind: 'weapon' | 'armor'): string | null {
  const l = lord(g);
  const shop = levelOf(g, kind);
  if (shop === 0) return kind === 'weapon' ? '需要武器店' : '需要防具店';
  if (l[kind] >= GEAR_MAX) return '已經是最好的裝備';
  if (l[kind] >= shop * 2) return '升級商店才能打造更好的';
  if (stockOf(g, gearItem(kind, l[kind] + 1)) === 0) return `${RECIPES[gearItem(kind, l[kind] + 1)].name}缺貨`;
  if (g.gold < gearPrice(l[kind] + 1)) return '金幣不足';
  return null;
}

export function lordGear(g: Game, kind: 'weapon' | 'armor'): void {
  if (whyNotLordGear(g, kind)) return;
  const l = lord(g);
  g.gold -= gearPrice(l[kind] + 1);
  takeStock(g, gearItem(kind, l[kind] + 1));
  l[kind]++;
  addLog(g, `領主換上了 +${l[kind]} 的${kind === 'weapon' ? '武器' : '防具'}。`);
}
