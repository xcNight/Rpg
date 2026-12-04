// 平衡用的機器人：照一套樸素的策略玩完一局。不是最佳解，只是「普通玩家」的參考下限。
import { build, MAX_PARTY, recruit, send, setLordAction, upgrade, whyNotAfford, whyNotBuild, whyNotRecruit, whyNotSend, whyNotUpgrade } from './actions';
import { BuildingId, buildCost, DUNGEONS } from './data';
import { busyIds, capacity, Game, hiredCount, LORD_ID, lordAvailable, maxHp, newGame } from './state';
import { Live, makeLive, runDay } from './sim';
import { chooseEvent, EVENTS, whyNotChoose } from './events';
import { acceptQuest, deliverQuest, whyNotAccept, whyNotDeliver } from './quests';
import { doorOf, placedCells, tileIndex, Tile, TOWN } from './world';

const BUILD_ORDER: BuildingId[] = ['tavern', 'house', 'house', 'weapon', 'armor', 'inn', 'house', 'apothecary', 'training', 'house', 'temple', 'house'];
const RESERVE = 120;

/** 早上做完決定，然後讓城鎮即時跑完一天 */
export function botDay(g: Game, live: Live): void {
  // 事件：有閒錢就選第一個能選的，否則選最後一個（通常是拒絕）
  if (g.event) {
    const n = EVENTS[g.event.id].choices.length;
    const order = g.gold > 400 ? [...Array(n).keys()] : [...Array(n).keys()].reverse();
    for (const i of order) if (whyNotChoose(g, i) === null) {
      chooseEvent(g, i);
      break;
    }
  }
  // 委託：有空位就接，能交就交
  for (const q of g.quests) if (!q.accepted && whyNotAccept(g, q.id) === null && q.kind !== 'craft') acceptQuest(g, q.id);
  for (const q of [...g.quests]) if (q.accepted && whyNotDeliver(g, q.id) === null) deliverQuest(g, q.id);
  // 建造：依序蓋，錢夠才蓋，保留薪水
  for (const id of BUILD_ORDER) {
    const have = g.buildings.filter((b) => b.id === id).length;
    const want = BUILD_ORDER.filter((x) => x === id).length;
    if (have >= want) continue;
    if (whyNotAfford(g, id) !== null) continue;
    if (g.gold - buildCost(id, 1).gold < RESERVE) break;
    const spot = findSpot(g, id);
    if (spot) build(g, id, spot.x, spot.y);
    break;
  }
  // 升級：公會先，其次商店
  if (g.gold > 600) {
    const order: BuildingId[] = ['guild', 'weapon', 'armor', 'tavern', 'apothecary', 'inn', 'training', 'temple', 'house'];
    for (const id of order) {
      const b = g.buildings.find((x) => x.id === id && whyNotUpgrade(g, x.uid) === null);
      if (b) {
        upgrade(g, b.uid);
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
  const busy = busyIds(g);
  const ready = g.members
    .filter((m) => !busy.has(m.id) && m.hp >= maxHp(m) * 0.7 && (m.id !== LORD_ID || lordAvailable(g)))
    .sort((a, b) => b.lv - a.lv);
  if (ready.length >= Math.min(3, g.members.length - busy.size)) {
    const party = ready.slice(0, MAX_PARTY);
    const avg = party.reduce((s, m) => s + m.lv, 0) / party.length;
    let target = 0;
    for (let d = 0; d <= Math.min(g.cleared, DUNGEONS.length - 1); d++) if (avg >= DUNGEONS[d].rank) target = d;
    if (whyNotSend(g, target, party.map((m) => m.id)) === null) send(g, target, party.map((m) => m.id));
  }
  setLordAction(g, g.buildings.some((b) => b.building > 0) ? 'oversee' : g.visitors.length === 0 && hiredCount(g) < capacity(g) ? 'recruit' : 'patrol');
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

/** 找一個能蓋的位置：優先門口在路上、離公會近的地方 */
export function findSpot(g: Game, id: BuildingId): Tile | null {
  const guild = g.buildings.find((b) => b.id === 'guild')!;
  const gd = doorOf(guild);
  const roads = new Set(g.roads);
  let best: { t: Tile; score: number } | null = null;
  for (let y = TOWN.y0; y <= TOWN.y1; y++)
    for (let x = TOWN.x0; x <= TOWN.x1; x++) {
      if (whyNotBuild(g, id, x, y) !== null) continue;
      const { door, cells } = placedCells(id, x, y);
      const onRoad = roads.has(tileIndex(door.x, door.y));
      const eatsRoad = cells.filter((c) => roads.has(tileIndex(c.x, c.y))).length;
      const score = Math.abs(door.x - gd.x) + Math.abs(door.y - gd.y) + (onRoad ? 0 : 6) + eatsRoad * 4;
      if (!best || score < best.score) best = { t: { x, y }, score };
    }
  return best?.t ?? null;
}
