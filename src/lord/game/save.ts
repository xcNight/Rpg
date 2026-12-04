// 存檔：序列化與讀回時的驗證。只處理字串，不碰 localStorage（由 main.ts 負責），方便測試。
import { BUILDING_LIST, CLASS_INFO, DUNGEONS, GEAR_MAX, GRID_H, GRID_W, MAX_BUILDING_LEVEL, MAX_LEVEL } from './data';
import { Adventurer, Game, LORD_ID } from './state';

export const SAVE_KEY = 'adventurer-lord.v1';

export function serialize(g: Game): string {
  return JSON.stringify(g);
}

const isNum = (x: unknown): x is number => typeof x === 'number' && Number.isFinite(x);
const isInt = (x: unknown): x is number => isNum(x) && Number.isInteger(x);
const isObj = (x: unknown): x is Record<string, unknown> => typeof x === 'object' && x !== null && !Array.isArray(x);
const isStrArr = (x: unknown): x is string[] => Array.isArray(x) && x.every((s) => typeof s === 'string');

function validAdv(a: unknown): a is Adventurer {
  if (!isObj(a)) return false;
  return (
    isInt(a.id) &&
    typeof a.name === 'string' &&
    a.name.length <= 20 &&
    typeof a.cls === 'string' &&
    a.cls in CLASS_INFO &&
    isInt(a.lv) &&
    a.lv >= 1 &&
    a.lv <= MAX_LEVEL &&
    isInt(a.xp) &&
    a.xp >= 0 &&
    isNum(a.hp) &&
    a.hp >= 0 &&
    isNum(a.gold) &&
    a.gold >= 0 &&
    isInt(a.weapon) &&
    a.weapon >= 0 &&
    a.weapon <= GEAR_MAX &&
    isInt(a.armor) &&
    a.armor >= 0 &&
    a.armor <= GEAR_MAX &&
    isInt(a.joined)
  );
}

/** 讀回存檔；任何不對勁都回傳 null，讓呼叫端開新局 */
export function deserialize(text: string): Game | null {
  let g: unknown;
  try {
    g = JSON.parse(text);
  } catch {
    return null;
  }
  if (!isObj(g) || g.v !== 1) return null;
  // 即時版之前的存檔沒有這兩個欄位
  if (g.time === undefined) g.time = 0;
  if (g.ledger === undefined) g.ledger = { shop: 0, hunt: 0 };
  if (!isNum(g.time) || g.time < 0 || !isObj(g.ledger) || !isNum(g.ledger.shop) || !isNum(g.ledger.hunt)) return null;
  for (const k of ['seed', 'rng', 'day', 'nextId', 'cleared', 'lordOutUntil', 'unread']) if (!isInt(g[k])) return null;
  for (const k of ['gold', 'mats', 'fame']) if (!isNum(g[k]) || (g[k] as number) < 0) return null;
  if ((g.day as number) < 1 || (g.cleared as number) < 0 || (g.cleared as number) > DUNGEONS.length) return null;

  if (!Array.isArray(g.grid) || g.grid.length !== GRID_W * GRID_H) return null;
  for (const b of g.grid) {
    if (b === null) continue;
    if (!isObj(b) || !BUILDING_LIST.includes(b.id as never) || !isInt(b.lv) || b.lv < 1 || b.lv > MAX_BUILDING_LEVEL || !isInt(b.building) || b.building < 0)
      return null;
  }
  if (!g.grid.some((b) => isObj(b) && b.id === 'guild')) return null;

  if (!Array.isArray(g.members) || !g.members.every(validAdv)) return null;
  const ids = new Set(g.members.map((m) => m.id));
  if (ids.size !== g.members.length || !ids.has(LORD_ID)) return null;
  if (!Array.isArray(g.visitors) || !g.visitors.every((v: unknown) => isObj(v) && validAdv(v) && isInt(v.until) && isInt(v.fee))) return null;

  if (!Array.isArray(g.expeditions)) return null;
  for (const e of g.expeditions) {
    if (!isObj(e) || !isInt(e.dungeon) || e.dungeon < 0 || e.dungeon >= DUNGEONS.length) return null;
    if (!Array.isArray(e.party) || !e.party.every((id) => ids.has(id as number))) return null;
    if (!isInt(e.departed) || !isInt(e.returns) || !isObj(e.result) || !Array.isArray(e.result.members) || !isStrArr(e.result.lines)) return null;
  }
  if (!['rest', 'patrol', 'oversee', 'recruit', 'train'].includes(g.lordAction as string)) return null;
  if (!isStrArr(g.log) || !Array.isArray(g.reports) || !Array.isArray(g.dead)) return null;
  if (!g.reports.every((r) => isObj(r) && isInt(r.day) && typeof r.title === 'string' && isStrArr(r.lines))) return null;
  if (!isObj(g.stats) || !isNum(g.stats.expeditions) || !isNum(g.stats.kills) || !isNum(g.stats.income)) return null;
  if (g.over !== null && !(isObj(g.over) && typeof g.over.won === 'boolean' && isInt(g.over.day))) return null;
  return g as unknown as Game;
}
