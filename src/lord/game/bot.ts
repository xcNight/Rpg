// 平衡用的機器人：照一套樸素的策略玩完一局。不是最佳解，只是「普通玩家」的參考下限。
import { build, MAX_PARTY, recruit, send, setLordAction, upgrade, whyNotBuild, whyNotRecruit, whyNotSend, whyNotUpgrade } from './actions';
import { BuildingId, DUNGEONS } from './data';
import { awayIds, capacity, Game, hiredCount, inTown, LORD_ID, lordAvailable, maxHp, newGame } from './state';
import { Live, makeLive, runDay } from './town';

const BUILD_ORDER: BuildingId[] = ['tavern', 'house', 'house', 'weapon', 'armor', 'inn', 'house', 'apothecary', 'training', 'house', 'temple', 'house'];
const RESERVE = 120;

/** 早上做完決定，然後讓城鎮即時跑完一天 */
export function botDay(g: Game, live: Live): void {
  // 建造：依序蓋，錢夠才蓋，保留薪水
  for (const id of BUILD_ORDER) {
    const have = g.grid.filter((b) => b?.id === id).length;
    const want = BUILD_ORDER.filter((x) => x === id).length;
    if (have >= want) continue;
    const cell = g.grid.findIndex((b) => b === null);
    if (cell < 0 || whyNotBuild(g, cell, id) !== null) continue;
    const before = g.gold;
    build(g, cell, id);
    if (g.gold < RESERVE) {
      // 太窮就撤回（直接還原），等下次
      g.grid[cell] = null;
      g.gold = before;
      g.mats += 0;
    }
    break;
  }
  // 升級：公會先，其次商店
  if (g.gold > 600) {
    const order: BuildingId[] = ['guild', 'weapon', 'armor', 'tavern', 'apothecary', 'inn', 'training', 'temple', 'house'];
    for (const id of order) {
      const cell = g.grid.findIndex((b) => b?.id === id && whyNotUpgrade(g, g.grid.indexOf(b)) === null);
      if (cell >= 0 && g.gold - 300 > 0) {
        upgrade(g, cell);
        break;
      }
    }
  }
  // 招募
  for (const v of [...g.visitors].sort((a, b) => b.lv - a.lv)) {
    if (hiredCount(g) >= capacity(g)) break;
    if (whyNotRecruit(g, v.id) === null && g.gold - v.fee > RESERVE) recruit(g, v.id);
  }
  // 出征：只要有人手就派
  const away = awayIds(g);
  const ready = inTown(g)
    .filter((m) => !away.has(m.id) && m.hp >= maxHp(m) * 0.7 && (m.id !== LORD_ID || lordAvailable(g)))
    .sort((a, b) => b.lv - a.lv);
  if (ready.length >= Math.min(3, g.members.length)) {
    const party = ready.slice(0, MAX_PARTY);
    const avg = party.reduce((s, m) => s + m.lv, 0) / party.length;
    let target = 0;
    for (let d = 0; d <= Math.min(g.cleared, DUNGEONS.length - 1); d++) if (avg >= DUNGEONS[d].rank) target = d;
    if (whyNotSend(g, target, party.map((m) => m.id)) === null) send(g, target, party.map((m) => m.id));
  }
  setLordAction(g, g.grid.some((b) => b && b.building > 0) ? 'oversee' : g.visitors.length === 0 && hiredCount(g) < capacity(g) ? 'recruit' : 'patrol');
  runDay(g, live);
}

export interface BotSummary {
  won: boolean;
  day: number;
  cleared: number;
  deaths: number;
  lordLv: number;
}

export function playBot(seed: number): BotSummary {
  const g = newGame(seed);
  const live = makeLive(g);
  while (!g.over) botDay(g, live);
  return { won: g.over.won, day: g.over.day, cleared: g.cleared, deaths: g.dead.length, lordLv: g.members.find((m) => m.id === LORD_ID)!.lv };
}
