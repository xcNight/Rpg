// 地城遠征的自動戰鬥。出發時就把整趟算完，產生戰報；回到領地時才把結果套用到成員身上。
import { CLASS_INFO, DUNGEONS, monsterStats, MonsterStats } from './data';
import { Adventurer, atk, def, LORD_ID, maxHp } from './state';

export interface MemberOutcome {
  id: number;
  hp: number;
  xp: number;
  /** 分到的金幣（個人收入） */
  gold: number;
  died: boolean;
  /** 這趟曾經倒下過（領主倒下要昏迷休養） */
  downed: boolean;
  potionsUsed: number;
}

export interface ExpeditionResult {
  /** 打倒最後一層的首領 */
  cleared: boolean;
  /** 全隊倒下 */
  wiped: boolean;
  retreated: boolean;
  floors: number;
  kills: number;
  /** 交給領主的金幣（公會抽成） */
  lordGold: number;
  mats: number;
  members: MemberOutcome[];
  lines: string[];
}

/** 公會抽成：戰利品金幣有多少交給領主，其餘由隊員平分 */
export const GUILD_CUT = 0.5;
/** 倒下的人在戰鬥結束時的死亡率 */
export const DOWN_DEATH = 0.3;
/** 全滅時，沒人能把倒下的人拖回來 */
export const WIPE_DEATH = 0.55;

interface Unit {
  id: number;
  name: string;
  cls: Adventurer['cls'] | 'monster';
  hp: number;
  maxHp: number;
  atk: number;
  def: number;
  spd: number;
  potions: number;
  potionsUsed: number;
  boss?: boolean;
  xp?: number;
  gold?: number;
}

export interface ExpeditionInput {
  dungeon: number;
  party: Adventurer[];
  potionsEach: number;
  templeLv: number;
  rnd: () => number;
}

export function simulateExpedition(input: ExpeditionInput): ExpeditionResult {
  const { rnd } = input;
  const d = DUNGEONS[input.dungeon];
  const lines: string[] = [];
  const hasLord = input.party.some((a) => a.id === LORD_ID);
  const atkMul = hasLord ? 1.1 : 1;
  const hasRogue = input.party.some((a) => a.cls === 'rogue');
  const lootMul = hasRogue ? 1.25 : 1;

  const party: Unit[] = input.party.map((a) => ({
    id: a.id,
    name: a.name,
    cls: a.cls,
    hp: a.hp,
    maxHp: maxHp(a),
    atk: atk(a) * atkMul,
    def: def(a),
    spd: CLASS_INFO[a.cls].spd,
    potions: input.potionsEach,
    potionsUsed: 0,
  }));
  const xp = new Map<number, number>(party.map((u) => [u.id, 0]));
  const dead = new Set<number>();
  const downed = new Set<number>();
  let gold = 0;
  let mats = 0;
  let kills = 0;
  let floors = 0;
  let cleared = false;
  let wiped = false;
  let retreated = false;

  const deathChance = (base: number) => Math.max(0.05, base - 0.07 * input.templeLv);
  const label = (u: Unit) => (u.id === LORD_ID ? '領主' : u.name);

  lines.push(`隊伍（${party.map(label).join('、')}）出發前往${d.name}。`);

  for (let f = 1; f <= d.floors; f++) {
    const isBoss = f === d.floors;
    const foes = makeFoes(input.dungeon, isBoss, rnd);
    lines.push(`── 第 ${f} 層：${summarize(foes)}`);
    const won = battle(party, foes, rnd, lines, label);
    for (const u of party) if (u.hp <= 0) downed.add(u.id);
    // 結算這場的經驗與戰利品（只算打倒的敵人）
    const beaten = foes.filter((m) => m.hp <= 0);
    kills += beaten.length;
    const share = beaten.reduce((s, m) => s + (m.xp ?? 0), 0);
    for (const u of party) if (!dead.has(u.id)) xp.set(u.id, (xp.get(u.id) ?? 0) + share);
    gold += beaten.reduce((s, m) => s + (m.gold ?? 0), 0) * lootMul;

    if (!won) {
      wiped = true;
      lines.push(`全隊倒下了！`);
      for (const u of party) {
        if (u.id === LORD_ID || dead.has(u.id)) continue;
        if (rnd() < deathChance(WIPE_DEATH)) {
          dead.add(u.id);
          lines.push(`💀 ${u.name}沒能回來。`);
        }
      }
      for (const u of party) if (!dead.has(u.id)) u.hp = 1;
      lines.push(`倖存者扛著同伴狼狽撤回，丟下了一半的戰利品。`);
      gold /= 2;
      break;
    }

    floors = f;
    mats += d.mats * lootMul;
    // 倒下的人：有牧師站著較容易救回
    const priestUp = party.some((u) => u.cls === 'priest' && u.hp > 0);
    for (const u of party) {
      if (u.hp > 0 || dead.has(u.id)) continue;
      if (u.id !== LORD_ID && rnd() < deathChance(DOWN_DEATH - (priestUp ? 0.15 : 0))) {
        dead.add(u.id);
        lines.push(`💀 ${u.name}倒下後再也沒有起來。`);
      } else {
        u.hp = 1;
        lines.push(`${label(u)}重傷，勉強撐住。`);
      }
    }
    if (isBoss) {
      cleared = true;
      lines.push(`🏆 打倒了${d.boss}，攻破${d.name}！`);
      break;
    }
    // 撤退判斷：有人重傷或全隊血量不到四成
    const alive = party.filter((u) => !dead.has(u.id));
    const ratio = alive.reduce((s, u) => s + u.hp, 0) / alive.reduce((s, u) => s + u.maxHp, 0);
    const someoneCritical = alive.some((u) => u.hp / u.maxHp < 0.2 && u.potions === 0);
    if (ratio < 0.4 || someoneCritical) {
      retreated = true;
      lines.push(`隊伍判斷無法再深入，帶著戰利品撤退。`);
      break;
    }
  }

  gold = Math.round(gold);
  mats = Math.floor(mats);
  const lordGold = Math.round(gold * GUILD_CUT);
  const survivors = party.filter((u) => !dead.has(u.id) && u.id !== LORD_ID);
  const each = survivors.length > 0 ? Math.floor((gold - lordGold) / survivors.length) : 0;
  lines.push(`戰利品：金幣 ${gold}（公會抽成 ${lordGold}）、素材 ${mats}。`);

  return {
    cleared,
    wiped,
    retreated,
    floors,
    kills,
    lordGold,
    mats,
    lines,
    members: party.map((u) => ({
      id: u.id,
      hp: dead.has(u.id) ? 0 : Math.max(1, Math.round(u.hp)),
      xp: xp.get(u.id) ?? 0,
      gold: dead.has(u.id) || u.id === LORD_ID ? 0 : each,
      died: dead.has(u.id),
      downed: downed.has(u.id),
      potionsUsed: u.potionsUsed,
    })),
  };
}

function makeFoes(dungeon: number, boss: boolean, rnd: () => number): Unit[] {
  const d = DUNGEONS[dungeon];
  const list: MonsterStats[] = [];
  if (boss) {
    list.push(monsterStats(d.rank, d.boss, true));
    const n = 1 + Math.floor(rnd() * 2);
    for (let i = 0; i < n; i++) list.push(monsterStats(d.rank, d.monsters[Math.floor(rnd() * d.monsters.length)], false));
  } else {
    const n = 2 + Math.floor(rnd() * 3);
    for (let i = 0; i < n; i++) list.push(monsterStats(d.rank, d.monsters[Math.floor(rnd() * d.monsters.length)], false));
  }
  return list.map((m, i) => ({
    id: -1 - i,
    name: m.name,
    cls: 'monster',
    hp: m.hp,
    maxHp: m.hp,
    atk: m.atk,
    def: m.def,
    spd: m.spd,
    potions: 0,
    potionsUsed: 0,
    boss: m.boss,
    xp: m.xp,
    gold: m.gold,
  }));
}

function summarize(foes: Unit[]): string {
  const count = new Map<string, number>();
  for (const f of foes) count.set(f.name, (count.get(f.name) ?? 0) + 1);
  return [...count].map(([n, c]) => (c > 1 ? `${n} ×${c}` : n)).join('、');
}

function hit(attacker: Unit, target: Unit, mul: number, rnd: () => number): number {
  if (target.cls === 'rogue' && rnd() < 0.25) return -1;
  const raw = attacker.atk * mul * (0.85 + rnd() * 0.3) - target.def * 0.5;
  const dmg = Math.max(1, Math.round(raw));
  target.hp -= dmg;
  return dmg;
}

/** 一場戰鬥，回傳隊伍是否獲勝。戰報只記重點，避免太長 */
function battle(party: Unit[], foes: Unit[], rnd: () => number, lines: string[], label: (u: Unit) => string): boolean {
  const up = (xs: Unit[]) => xs.filter((u) => u.hp > 0);
  for (let round = 1; round <= 40; round++) {
    const order = [...up(party), ...up(foes)].sort((a, b) => b.spd + rnd() * 3 - (a.spd + rnd() * 3));
    for (const u of order) {
      if (u.hp <= 0) continue;
      const allies = u.cls === 'monster' ? foes : party;
      const enemies = up(u.cls === 'monster' ? party : foes);
      if (enemies.length === 0) break;

      if (u.cls === 'monster') {
        // 戰士與領主比較會吸引火力
        const weights = enemies.map((e) => (e.cls === 'warrior' || e.cls === 'lord' ? 3 : 1));
        const total = weights.reduce((s, w) => s + w, 0);
        let r = rnd() * total;
        let target = enemies[0];
        for (let i = 0; i < enemies.length; i++) {
          r -= weights[i];
          if (r <= 0) {
            target = enemies[i];
            break;
          }
        }
        const dmg = hit(u, target, 1, rnd);
        if (target.hp <= 0) lines.push(`${u.name}擊倒了${label(target)}！`);
        else if (u.boss && dmg > 0 && dmg >= target.maxHp * 0.3) lines.push(`${u.name}重擊${label(target)}，造成 ${dmg} 點傷害。`);
        continue;
      }

      // 隊員：危急時先喝藥
      if (u.hp < u.maxHp * 0.3 && u.potions > 0) {
        u.potions--;
        u.potionsUsed++;
        u.hp = Math.min(u.maxHp, u.hp + u.maxHp * 0.5);
        continue;
      }
      if (u.cls === 'priest') {
        const hurt = up(allies).filter((a) => a.hp < a.maxHp * 0.6).sort((a, b) => a.hp / a.maxHp - b.hp / b.maxHp)[0];
        if (hurt) {
          hurt.hp = Math.min(hurt.maxHp, hurt.hp + 12 + u.atk * 1.6);
          continue;
        }
      }
      if (u.cls === 'mage') {
        for (const e of enemies) hit(u, e, 0.6, rnd);
      } else {
        // 優先打最虛弱的
        const target = enemies.sort((a, b) => a.hp - b.hp)[0];
        hit(u, target, 1, rnd);
        if (u.cls === 'archer' && round === 1 && target.hp > 0) hit(u, target, 1, rnd);
      }
      for (const e of enemies) if (e.hp <= 0 && e.boss) lines.push(`${label(u)}給了${e.name}最後一擊！`);
    }
    if (up(foes).length === 0) {
      lines.push(`勝利（${round} 回合）。`);
      return true;
    }
    if (up(party).length === 0) return false;
  }
  // 拖太久：當作隊伍撐不住而撤退，算輸
  lines.push(`戰鬥陷入僵局……`);
  for (const u of party) u.hp = Math.min(u.hp, 0);
  return false;
}
