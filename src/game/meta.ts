// 局外成長：餘燼、解鎖與永久存檔。只解鎖「選項」（新出身、新建築、新災厄），不直接增加任何數值。
import type { BuildingId } from './buildings';
import { BASE_DISASTERS, Disaster } from './disaster';
import { BASE_ORIGINS, Origin } from './people';
import type { Run, RunOptions } from './run';

export type UnlockKind = 'origin' | 'building' | 'disaster';

export interface Unlock {
  id: string;
  kind: UnlockKind;
  /** 解鎖的出身、建築或災厄 */
  target: Origin | BuildingId | Disaster;
  label: string;
  desc: string;
  /** 需要的餘燼 */
  cost: number;
}

export const UNLOCKS: Unlock[] = [
  { id: 'origin:carpenter', kind: 'origin', target: 'carpenter', label: '出身：工匠', desc: '民兵。修築只耗 1 木石。', cost: 25 },
  { id: 'origin:scout', kind: 'origin', target: 'scout', label: '出身：斥候', desc: '弓手。搜刮時不會受傷。', cost: 25 },
  { id: 'origin:herbalist', kind: 'origin', target: 'herbalist', label: '出身：草藥師', desc: '醫者。治療時一次照料兩位傷者（各 70%）。', cost: 25 },
  { id: 'origin:mercenary', kind: 'origin', target: 'mercenary', label: '出身：傭兵', desc: '民兵。訓練不耗鐵料。', cost: 30 },
  { id: 'building:watchtower', kind: 'building', target: 'watchtower', label: '建築：瞭望塔', desc: '每局可花 8 木石建造：夜晚所有弓手射程 +1。', cost: 35 },
  { id: 'building:herbGarden', kind: 'building', target: 'herbGarden', label: '建築：藥草園', desc: '每局可花 6 木石建造：每天早上全員回復 10 點血量。', cost: 35 },
  { id: 'building:forge', kind: 'building', target: 'forge', label: '建築：鐵料工坊', desc: '每局可花 6 木石建造：每天自動產出 1 鐵料。', cost: 35 },
  { id: 'disaster:bloodMoon', kind: 'disaster', target: 'bloodMoon', label: '災厄：血月', desc: '更難的挑戰：亡靈與狼人一同出沒，四面來襲。有機會在新的一局出現，獲得的餘燼 ×1.5。', cost: 60 },
];

export interface Meta {
  /** 目前可花的餘燼 */
  embers: number;
  /** 累計獲得的餘燼 */
  earned: number;
  unlocked: string[];
  runs: number;
  wins: number;
  /** 歷來最多撐過的夜晚數 */
  bestNights: number;
}

export function newMeta(): Meta {
  return { embers: 0, earned: 0, unlocked: [], runs: 0, wins: 0, bestNights: 0 };
}

/** 通關獎勵與血月的餘燼倍率 */
export const WIN_BONUS = 15;
export const BLOOD_MOON_MUL = 1.5;

export interface EmberResult {
  total: number;
  survivedNights: number;
  survivors: number;
  won: boolean;
}

/** 一局結束時能獲得的餘燼：撐過的夜晚 ×3 ＋ 存活人數 ×2，通關再加 15，血月 ×1.5 */
export function embersFor(run: Run): EmberResult {
  const won = run.status === 'won';
  const survivedNights = won ? run.maxNights : Math.max(0, run.night - 1);
  const survivors = run.roster.length;
  const base = survivedNights * 3 + survivors * 2 + (won ? WIN_BONUS : 0);
  const total = Math.round(base * (run.disaster === 'bloodMoon' ? BLOOD_MOON_MUL : 1));
  return { total, survivedNights, survivors, won };
}

/** 記錄一局的結果：加上餘燼並更新統計。只能對已結束（通關或陷落）的局呼叫，回傳獲得的餘燼 */
export function recordRun(meta: Meta, run: Run): number {
  if (run.status === 'between') throw new Error('這一局還沒有結束');
  const r = embersFor(run);
  meta.embers += r.total;
  meta.earned += r.total;
  meta.runs += 1;
  if (r.won) meta.wins += 1;
  meta.bestNights = Math.max(meta.bestNights, r.survivedNights);
  return r.total;
}

const find = (id: string) => UNLOCKS.find((u) => u.id === id);

export const isUnlocked = (meta: Meta, id: string) => meta.unlocked.includes(id);

/** 不能購買時回傳原因，可以購買回傳 undefined */
export function buyBlocker(meta: Meta, id: string): string | undefined {
  const u = find(id);
  if (!u) return '沒有這個項目';
  if (isUnlocked(meta, id)) return '已經解鎖';
  if (meta.embers < u.cost) return `餘燼不足（還差 ${u.cost - meta.embers}）`;
  return undefined;
}

/** 花餘燼解鎖，成功回傳 true */
export function buy(meta: Meta, id: string): boolean {
  if (buyBlocker(meta, id) !== undefined) return false;
  meta.embers -= find(id)!.cost;
  meta.unlocked.push(id);
  return true;
}

/** 依目前的解鎖，決定新的一局可用的出身與建築，以及可能遇到的災厄 */
export function optionsFor(meta: Meta): { options: RunOptions; disasters: Disaster[] } {
  const got = (kind: UnlockKind) =>
    UNLOCKS.filter((u) => u.kind === kind && isUnlocked(meta, u.id)).map((u) => u.target);
  return {
    options: {
      origins: [...BASE_ORIGINS, ...(got('origin') as Origin[])],
      buildings: got('building') as BuildingId[],
    },
    disasters: [...BASE_DISASTERS, ...(got('disaster') as Disaster[])],
  };
}

export function serializeMeta(meta: Meta): string {
  return JSON.stringify({ v: 1, meta });
}

const isCount = (x: unknown): x is number => typeof x === 'number' && Number.isInteger(x) && x >= 0 && x <= 1_000_000;

/** 讀回永久存檔。任何欄位不對就回傳 null（呼叫端會當作全新的存檔） */
export function parseMeta(text: string | null): Meta | null {
  if (!text) return null;
  let data: unknown;
  try {
    data = JSON.parse(text);
  } catch {
    return null;
  }
  if (typeof data !== 'object' || data === null || (data as { v?: unknown }).v !== 1) return null;
  const m = (data as { meta?: unknown }).meta as Record<string, unknown> | undefined;
  if (typeof m !== 'object' || m === null) return null;
  if (!isCount(m.embers) || !isCount(m.earned) || !isCount(m.runs) || !isCount(m.wins) || !isCount(m.bestNights)) return null;
  if (m.wins > m.runs || m.embers > m.earned) return null;
  if (!Array.isArray(m.unlocked) || m.unlocked.length > UNLOCKS.length) return null;
  const seen = new Set<string>();
  for (const id of m.unlocked) {
    if (typeof id !== 'string' || !find(id) || seen.has(id)) return null;
    seen.add(id);
  }
  return m as unknown as Meta;
}
