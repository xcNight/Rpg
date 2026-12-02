// 存檔：把一局（Run）轉成文字，以及讀回時的嚴格驗證。
// 這裡只處理資料，不碰 localStorage（由 main.ts 負責），方便測試。
import { BUILDING_LIST } from './buildings';
import { DISASTER_LIST } from './disaster';
import { EVENT_LIST, EventId } from './events';
import { BASE_ORIGINS, Origin, ORIGIN_INFO, ORIGIN_LIST, TRAIT_INFO } from './people';
import { Job, JOB_ORDER, Run } from './run';
import { BELL, BELL_MAX_HP, VillagerKind, W, H } from './sim';

const VERSION = 1;
const KINDS: VillagerKind[] = ['militia', 'archer', 'healer'];
/** 出身與特質加入前的舊存檔：依職業補上預設出身，特質為平凡 */
const LEGACY_ORIGIN: Record<VillagerKind, Origin> = { militia: 'guard', archer: 'hunter', healer: 'nun' };

export function serializeRun(run: Run): string {
  return JSON.stringify({ v: VERSION, run });
}

const isNum = (x: unknown): x is number => typeof x === 'number' && Number.isFinite(x);
const isInt = (x: unknown): x is number => isNum(x) && Number.isInteger(x);
const isObj = (x: unknown): x is Record<string, unknown> => typeof x === 'object' && x !== null && !Array.isArray(x);

/** 驗證一位鎮民（名冊成員或流民事件中的新人）。舊存檔缺少出身與特質時就地補上預設值 */
function validMember(m: unknown): m is Record<string, unknown> & { id: number } {
  if (!isObj(m) || !isInt(m.id)) return false;
  if (!KINDS.includes(m.kind as VillagerKind) || typeof m.name !== 'string' || m.name.length > 20) return false;
  if (m.origin === undefined) m.origin = LEGACY_ORIGIN[m.kind as VillagerKind];
  if (m.trait === undefined) m.trait = 'none';
  if (!ORIGIN_LIST.includes(m.origin as Origin) || !ORIGIN_INFO[m.origin as Origin].kinds.includes(m.kind as VillagerKind)) return false;
  if (typeof m.trait !== 'string' || !(m.trait in TRAIT_INFO)) return false;
  if (!isNum(m.maxHp) || m.maxHp <= 0 || m.maxHp > 1000) return false;
  if (!isNum(m.hp) || m.hp < 1 || m.hp > m.maxHp) return false;
  if (m.powerMul !== undefined && (!isNum(m.powerMul) || m.powerMul < 1 || m.powerMul > 3)) return false;
  return true;
}

/** 每局的可用選項：出身與建築都必須是已知且不重複的 */
function validOptions(o: unknown): boolean {
  if (!isObj(o) || !Array.isArray(o.origins) || !Array.isArray(o.buildings)) return false;
  if (o.origins.length < 1 || o.origins.length > ORIGIN_LIST.length || o.buildings.length > BUILDING_LIST.length) return false;
  if (!uniqueSubset(o.origins, ORIGIN_LIST) || !uniqueSubset(o.buildings, BUILDING_LIST)) return false;
  // 每個職業至少要有一種出身可抽，否則開局抽不出人
  return (['militia', 'archer', 'healer'] as VillagerKind[]).every((k) =>
    (o.origins as Origin[]).some((x) => ORIGIN_INFO[x].kinds.includes(k)),
  );
}

/** a 是 b 的子集合且沒有重複 */
function uniqueSubset(a: unknown, b: readonly unknown[]): boolean {
  return Array.isArray(a) && new Set(a).size === a.length && a.every((x) => b.includes(x));
}

/** 驗證今天的事件。沒有事件（null）或舊存檔沒有這個欄位都算合法 */
function validEvent(e: unknown, ids: Set<number>): boolean {
  if (e === null) return true;
  if (!isObj(e) || !EVENT_LIST.includes(e.id as EventId) || typeof e.resolved !== 'boolean') return false;
  // 未處理的事件，對象一定還在名冊裡；已處理的（例如被放走的逃兵）可能已經不在了
  if (e.target !== undefined && (!isInt(e.target) || (!e.resolved && !ids.has(e.target)))) return false;
  if (e.id === 'refugee' && !validMember(e.newcomer)) return false;
  if (e.id !== 'refugee' && e.newcomer !== undefined) return false;
  if ((e.id === 'deserter' || e.id === 'illness') && !ids.has(e.target as number) && !e.resolved) return false;
  if (e.result !== undefined && (!Array.isArray(e.result) || e.result.length > 10 || !e.result.every((t) => typeof t === 'string' && t.length < 200))) return false;
  return true;
}

/**
 * 讀回存檔。任何欄位缺漏、型別不對、數值超出合理範圍都回傳 null，
 * 避免壞掉的存檔（或手動改過的存檔）讓遊戲進入無法預期的狀態。
 * 只接受「白天、局還在進行」的存檔。
 */
export function parseRun(text: string | null): Run | null {
  if (!text) return null;
  let data: unknown;
  try {
    data = JSON.parse(text);
  } catch {
    return null;
  }
  if (!isObj(data) || data.v !== VERSION || !isObj(data.run)) return null;
  const r = data.run;

  if (!isNum(r.seed)) return null;
  // 災厄加入前的舊存檔沒有這個欄位，視為亡靈潮；有的話必須是已知的災厄
  if (r.disaster === undefined) r.disaster = 'undead';
  if (!DISASTER_LIST.includes(r.disaster as never)) return null;
  // 局外成長加入前的舊存檔：只有基礎出身，沒有建築
  if (r.options === undefined) r.options = { origins: [...BASE_ORIGINS], buildings: [] };
  if (r.built === undefined) r.built = [];
  if (!validOptions(r.options) || !uniqueSubset(r.built, (r.options as { buildings: unknown[] }).buildings)) return null;
  if (!isInt(r.maxNights) || r.maxNights < 1 || r.maxNights > 30) return null;
  if (!isInt(r.night) || r.night < 1 || r.night > r.maxNights) return null;
  if (r.status !== 'between') return null;
  if (typeof r.nightStarted !== 'boolean') return null;
  if (!isInt(r.kills) || r.kills < 0 || !isInt(r.breaches) || r.breaches < 0) return null;
  if (!isInt(r.bellHp) || r.bellHp < 1 || r.bellHp > BELL_MAX_HP) return null;

  if (!Array.isArray(r.roster) || r.roster.length < 1 || r.roster.length > 20) return null;
  const ids = new Set<number>();
  for (const m of r.roster) {
    if (!validMember(m) || ids.has(m.id as number)) return null;
    ids.add(m.id as number);
  }

  if (!isObj(r.resources)) return null;
  for (const k of ['wood', 'food', 'iron']) {
    const v = r.resources[k];
    if (!isInt(v) || v < 0 || v > 9999) return null;
  }

  if (!isObj(r.defense)) return null;
  const { tiles, hp } = r.defense;
  if (!Array.isArray(tiles) || !Array.isArray(hp) || tiles.length !== W * H || hp.length !== W * H) return null;
  for (let i = 0; i < tiles.length; i++) {
    if (!isInt(tiles[i]) || tiles[i] < 0 || tiles[i] > 4) return null;
    if (!isNum(hp[i]) || hp[i] < 0 || hp[i] > 1000) return null;
  }
  if (tiles[BELL.y * W + BELL.x] !== 2) return null;

  if (!isObj(r.jobs)) return null;
  for (const [id, job] of Object.entries(r.jobs)) {
    if (!ids.has(Number(id)) || !JOB_ORDER.includes(job as Job)) return null;
  }
  if (!Array.isArray(r.placedToday) || !r.placedToday.every((i) => isInt(i) && i >= 0 && i < W * H)) return null;

  // 舊存檔沒有事件欄位：視為今天沒有事件
  if (r.event === undefined) r.event = null;
  if (r.lastEvent === undefined) r.lastEvent = null;
  if (!validEvent(r.event, ids)) return null;
  if (r.lastEvent !== null && !EVENT_LIST.includes(r.lastEvent as EventId)) return null;

  if (!Array.isArray(r.fallen) || r.fallen.length > 100) return null;
  for (const f of r.fallen) {
    if (!isObj(f) || typeof f.name !== 'string' || !isInt(f.night) || f.night < 1) return null;
  }

  return r as unknown as Run;
}
