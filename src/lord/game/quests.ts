// 委託告示板：討伐（在練怪區打倒 N 隻）、收集（交付素材）、製作（交付商品）、地城（攻破指定地城）。
// 告示板每天可能出現新委託；接受後要在期限內完成，失敗會扣聲望。
import { Bag, DUNGEONS, FIELD_LIST, FieldId, FIELDS, fieldRank, ItemId, MAT_LIST, MatId, MATS, RECIPES } from './data';
import { stockOf, takeStock } from './economy';
import { addLog, Game, give, have, levelOf, Quest, QuestKind, rand, randInt, take } from './state';

export const BOARD_MAX = 3;
export const ACTIVE_MAX = 3;
export const FAIL_FAME = 3;

export function questTitle(q: Quest): string {
  switch (q.kind) {
    case 'hunt':
      return `討伐：在${FIELDS[q.target as FieldId].name}打倒 ${q.count} 隻魔物`;
    case 'collect':
      return `收集：交付 ${MATS[q.target as MatId].icon}${MATS[q.target as MatId].name} ×${q.count}`;
    case 'craft':
      return `製作：交付 ${RECIPES[q.target as ItemId].icon}${RECIPES[q.target as ItemId].name} ×${q.count}`;
    case 'dungeon':
      return `討伐首領：攻破${DUNGEONS[Number(q.target)].name}`;
  }
}

export function questClient(q: Quest): string {
  const who: Record<QuestKind, string[]> = {
    hunt: ['村長', '牧場主人', '巡邏隊長'],
    collect: ['鐵匠學徒', '皮革商', '老藥師', '王都的學者'],
    craft: ['邊境哨所', '商隊領隊', '修道院'],
    dungeon: ['王都騎士團', '冒險者協會本部'],
  };
  const list = who[q.kind];
  return list[q.id % list.length];
}

/** 隨機產生一個委託；沒有合適的就回傳 null */
export function makeQuest(g: Game): Quest | null {
  const kinds: QuestKind[] = ['hunt', 'collect', 'collect'];
  if (levelOf(g, 'apothecary') > 0 || levelOf(g, 'weapon') > 0 || levelOf(g, 'armor') > 0) kinds.push('craft');
  if (g.cleared > 0) kinds.push('dungeon');
  const kind = kinds[Math.floor(rand(g) * kinds.length)];
  const deadline = g.day + randInt(g, 6, 10);
  const base = { id: g.nextUid++, kind, progress: 0, reward: {} as Bag, deadline, accepted: false };
  switch (kind) {
    case 'hunt': {
      const open = FIELD_LIST.filter((f) => g.fame >= FIELDS[f].fame);
      const f = open[Math.floor(rand(g) * open.length)];
      const count = randInt(g, 5, 10);
      const rank = fieldRank(f, g.day);
      return { ...base, target: f, count, gold: Math.round(count * (6 + 4 * rank)), fame: 2 };
    }
    case 'collect': {
      // 越後期越可能要稀有素材
      const pool: MatId[] = g.cleared >= 3 ? MAT_LIST : g.cleared >= 1 ? ['ore', 'hide', 'herb', 'bone'] : ['ore', 'hide', 'herb'];
      const m = pool[Math.floor(rand(g) * pool.length)];
      const count = m === 'crystal' ? randInt(g, 1, 3) : randInt(g, 3, 8);
      return { ...base, target: m, count, gold: Math.round(count * MATS[m].value * 1.8), fame: 2 };
    }
    case 'craft': {
      const items = (['potion', 'weapon1', 'armor1', 'weapon2', 'armor2'] as ItemId[]).filter((i) => levelOf(g, RECIPES[i].shop) >= RECIPES[i].lv);
      if (items.length === 0) return null;
      const item = items[Math.floor(rand(g) * items.length)];
      const count = item === 'potion' ? randInt(g, 3, 6) : randInt(g, 1, 2);
      const value = Object.entries(RECIPES[item].cost).reduce((s, [k, n]) => s + MATS[k as MatId].value * (n ?? 0), 0);
      return { ...base, target: item, count, gold: Math.round(count * value * 2.4 + 20), fame: 3 };
    }
    case 'dungeon': {
      const d = randInt(g, 0, Math.min(g.cleared, DUNGEONS.length - 1));
      const reward: Bag = d >= 2 ? { crystal: 1 + Math.floor(d / 2) } : { ore: 3 };
      return { ...base, target: String(d), count: 1, gold: 80 + 70 * DUNGEONS[d].rank, fame: 4 + d, reward, deadline: g.day + randInt(g, 8, 12) };
    }
  }
}

/** 每天早上：過期的委託處理掉，告示板補新的 */
export function dailyQuests(g: Game, log: string[]): void {
  for (const q of g.quests.filter((x) => x.deadline < g.day)) {
    if (q.accepted) {
      g.fame = Math.max(0, g.fame - FAIL_FAME);
      log.push(`📋 委託失敗：「${questTitle(q)}」過期了，聲望 −${FAIL_FAME}。`);
    }
  }
  g.quests = g.quests.filter((x) => x.deadline >= g.day);
  const board = g.quests.filter((q) => !q.accepted).length;
  if (board < BOARD_MAX && (board === 0 || rand(g) < 0.55)) {
    const q = makeQuest(g);
    if (q) {
      g.quests.push(q);
      log.push(`📋 告示板上有新委託：「${questTitle(q)}」。`);
    }
  }
}

export function whyNotAccept(g: Game, id: number): string | null {
  const q = g.quests.find((x) => x.id === id);
  if (!q || q.accepted) return '沒有這個委託';
  if (g.quests.filter((x) => x.accepted).length >= ACTIVE_MAX) return `最多同時接 ${ACTIVE_MAX} 個委託`;
  return null;
}
export function acceptQuest(g: Game, id: number): void {
  if (whyNotAccept(g, id)) return;
  g.quests.find((x) => x.id === id)!.accepted = true;
}
export function abandonQuest(g: Game, id: number): void {
  const q = g.quests.find((x) => x.id === id && x.accepted);
  if (!q) return;
  g.quests = g.quests.filter((x) => x !== q);
  g.fame = Math.max(0, g.fame - FAIL_FAME);
  addLog(g, `📋 放棄了委託「${questTitle(q)}」，聲望 −${FAIL_FAME}。`);
}

/** 收集與製作委託要手動交付（素材和商品也可能要留著用） */
export function whyNotDeliver(g: Game, id: number): string | null {
  const q = g.quests.find((x) => x.id === id && x.accepted);
  if (!q) return '沒有這個委託';
  if (q.kind === 'collect') return have(g, { [q.target]: q.count }) ? null : `${MATS[q.target as MatId].name}不夠`;
  if (q.kind === 'craft') return stockOf(g, q.target as ItemId) >= q.count ? null : `${RECIPES[q.target as ItemId].name}庫存不夠`;
  return '這個委託會自動完成';
}
export function deliverQuest(g: Game, id: number): void {
  if (whyNotDeliver(g, id)) return;
  const q = g.quests.find((x) => x.id === id)!;
  if (q.kind === 'collect') take(g, { [q.target]: q.count });
  else takeStock(g, q.target as ItemId, q.count);
  complete(g, q);
}

function complete(g: Game, q: Quest): void {
  g.quests = g.quests.filter((x) => x !== q);
  g.gold += q.gold;
  g.fame += q.fame;
  g.stats.income += q.gold;
  give(g.items, q.reward);
  const extra = Object.entries(q.reward).map(([k, n]) => `${MATS[k as MatId].icon}${n}`).join(' ');
  addLog(g, `📋 委託完成：「${questTitle(q)}」，金幣 +${q.gold}、聲望 +${q.fame}${extra ? `、${extra}` : ''}。`);
}

// ── 進度（由即時模擬呼叫） ──
export function onFieldKill(g: Game, f: FieldId): void {
  for (const q of g.quests.filter((x) => x.accepted && x.kind === 'hunt' && x.target === f)) {
    q.progress++;
    if (q.progress >= q.count) complete(g, q);
  }
}
export function onDungeonClear(g: Game, d: number): void {
  for (const q of g.quests.filter((x) => x.accepted && x.kind === 'dungeon' && x.target === String(d))) {
    q.progress = 1;
    complete(g, q);
  }
}
