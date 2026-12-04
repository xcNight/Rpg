// 玩家在白天可以做的事。每個操作都有對應的 why* 檢查：回傳 null 代表可以做，否則是不能做的原因（給介面顯示）。
import { simulateExpedition } from './combat';
import {
  BUILDING_INFO,
  BuildingId,
  buildCost,
  DUNGEONS,
  GEAR_MAX,
  gearPrice,
  MAX_BUILDING_LEVEL,
  POTION_PRICE,
} from './data';
import {
  addLog,
  awayIds,
  buildings,
  capacity,
  Game,
  hiredCount,
  levelOf,
  lord,
  LORD_ID,
  LordAction,
  lordAvailable,
  rand,
} from './state';

export const MAX_PARTY = 4;

// ── 建造 ──
export function whyNotBuild(g: Game, cell: number, id: BuildingId): string | null {
  const b = BUILDING_INFO[id];
  if (g.over) return '這一局已經結束';
  if (g.grid[cell] !== null) return '這塊地已經有建築';
  if (buildings(g, id).length >= b.limit) return b.limit === 1 ? '只能蓋一棟' : `最多 ${b.limit} 棟`;
  if (g.fame < b.fame) return `需要聲望 ${b.fame}`;
  const c = buildCost(id, 1);
  if (g.gold < c.gold) return '金幣不足';
  if (g.mats < c.mats) return '素材不足';
  return null;
}

export function build(g: Game, cell: number, id: BuildingId): void {
  if (whyNotBuild(g, cell, id)) return;
  const c = buildCost(id, 1);
  g.gold -= c.gold;
  g.mats -= c.mats;
  g.grid[cell] = { id, lv: 1, building: c.days };
  addLog(g, `開始建造${BUILDING_INFO[id].name}（${c.days} 天後完工）。`);
}

export function whyNotUpgrade(g: Game, cell: number): string | null {
  const b = g.grid[cell];
  if (g.over) return '這一局已經結束';
  if (!b) return '這裡是空地';
  if (b.building > 0) return '施工中';
  if (b.lv >= MAX_BUILDING_LEVEL) return '已經是最高等級';
  const c = buildCost(b.id, b.lv + 1);
  if (g.gold < c.gold) return '金幣不足';
  if (g.mats < c.mats) return '素材不足';
  return null;
}

export function upgrade(g: Game, cell: number): void {
  if (whyNotUpgrade(g, cell)) return;
  const b = g.grid[cell]!;
  const c = buildCost(b.id, b.lv + 1);
  g.gold -= c.gold;
  g.mats -= c.mats;
  b.lv++;
  b.building = c.days;
  addLog(g, `開始把${BUILDING_INFO[b.id].name}升到 ${b.lv} 級（${c.days} 天，期間照常營業）。`);
}

export function whyNotDemolish(g: Game, cell: number): string | null {
  const b = g.grid[cell];
  if (!b) return '這裡是空地';
  if (b.id === 'guild') return '公會不能拆';
  return null;
}

/** 拆除不退費 */
export function demolish(g: Game, cell: number): void {
  if (whyNotDemolish(g, cell)) return;
  addLog(g, `拆除了${BUILDING_INFO[g.grid[cell]!.id].name}。`);
  g.grid[cell] = null;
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
  if (awayIds(g).has(id)) return '正在出征';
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
  const away = awayIds(g);
  for (const id of ids) {
    const m = g.members.find((x) => x.id === id);
    if (!m) return '有人不是公會成員';
    if (away.has(id)) return `${m.name}正在出征`;
    if (id === LORD_ID && !lordAvailable(g)) return '領主昏迷中，需要休養';
  }
  return null;
}

export function send(g: Game, dungeon: number, ids: number[]): void {
  if (whyNotSend(g, dungeon, ids)) return;
  const party = ids.map((id) => g.members.find((m) => m.id === id)!);
  // 有藥鋪時每人自動買藥水；領主的藥水由金庫出，其他人自掏腰包（錢流回領主）
  const shop = levelOf(g, 'apothecary');
  let potionsEach = 0;
  if (shop > 0) {
    potionsEach = shop;
    let earned = 0;
    for (const m of party) {
      const cost = POTION_PRICE * shop;
      if (m.id === LORD_ID) continue;
      const pay = Math.min(m.gold, cost);
      m.gold -= pay;
      earned += pay;
    }
    g.gold += earned;
    g.stats.income += earned;
  }
  const d = DUNGEONS[dungeon];
  const result = simulateExpedition({ dungeon, party, potionsEach, templeLv: levelOf(g, 'temple'), rnd: () => rand(g) });
  g.expeditions.push({ dungeon, party: [...ids], departed: g.day, returns: g.day + d.days, result });
  g.stats.expeditions++;
  addLog(g, `隊伍出發前往${d.name}，預計 ${d.days} 天後回來。`);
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
  if (g.gold < gearPrice(l[kind] + 1)) return '金幣不足';
  return null;
}

export function lordGear(g: Game, kind: 'weapon' | 'armor'): void {
  if (whyNotLordGear(g, kind)) return;
  const l = lord(g);
  g.gold -= gearPrice(l[kind] + 1);
  l[kind]++;
  addLog(g, `領主換上了 +${l[kind]} 的${kind === 'weapon' ? '武器' : '防具'}。`);
}
