// 素材與生產：魔物掉素材進倉庫，商店用素材自動做出商品，冒險者只能買有庫存的東西。
import {
  Bag,
  craftYield,
  DUNGEONS,
  FieldId,
  FIELDS,
  gearItem,
  gearTier,
  ItemId,
  ITEM_LIST,
  MatId,
  MATS,
  RECIPES,
  SHOP_LIST,
  ShopId,
  stockCap,
} from './data';
import { Game, have, levelOf, LORD_ID, rand, take } from './state';

export function stockOf(g: Game, item: ItemId): number {
  return g.stock[item] ?? 0;
}

/** 有沒有 +n 的裝備可以賣（商店等級也要夠） */
export function canSellGear(g: Game, kind: 'weapon' | 'armor', n: number): boolean {
  const shop = levelOf(g, kind);
  return shop >= gearTier(n) && stockOf(g, gearItem(kind, n)) > 0;
}

export function takeStock(g: Game, item: ItemId, n = 1): boolean {
  if (stockOf(g, item) < n) return false;
  g.stock[item] = stockOf(g, item) - n;
  return true;
}

// ── 掉落 ──
/** 練怪區的魔物掉落（機率較低） */
export const FIELD_DROP = 0.35;
/** 地城的魔物掉落 */
export const DUNGEON_DROP = 0.55;

export function rollDrop(g: Game, table: MatId[], chance: number): MatId | null {
  if (rand(g) >= chance) return null;
  return table[Math.floor(rand(g) * table.length)];
}
export function fieldDrops(f: FieldId): MatId[] {
  return FIELDS[f].drops;
}
export function dungeonDrops(d: number): MatId[] {
  return DUNGEONS[d].drops;
}

// ── 生產 ──
/** 有多少人等著買這一階的裝備（下一件要升的裝備剛好是這一階） */
function demand(g: Game, item: ItemId): number {
  if (item === 'potion') return 2;
  const kind = item.startsWith('weapon') ? 'weapon' : 'armor';
  const tier = Number(item.slice(-1));
  let n = 0;
  for (const m of g.members) {
    if (m.id === LORD_ID) continue;
    if (gearTier(m[kind] + 1) === tier && m[kind] < 6) n++;
  }
  return n;
}

/** 這間店接下來要做什麼：需求高的先做，同樣需求先做高階的 */
export function nextCraft(g: Game, shop: ShopId): ItemId | null {
  const lv = levelOf(g, shop);
  if (lv === 0 || g.craftOff.includes(shop)) return null;
  const options = ITEM_LIST.filter((i) => RECIPES[i].shop === shop && RECIPES[i].lv <= lv && stockOf(g, i) < stockCap(i, lv) && have(g, RECIPES[i].cost));
  if (options.length === 0) return null;
  options.sort((a, b) => demand(g, b) - stockOf(g, b) - (demand(g, a) - stockOf(g, a)) || RECIPES[b].lv - RECIPES[a].lv);
  return options[0];
}

export function craftTime(item: ItemId, shopLv: number): number {
  return RECIPES[item].time / (1 + 0.25 * (shopLv - 1));
}

/** 每一步推進生產。開工時就扣素材 */
export function stepCraft(g: Game, dt: number): void {
  for (const shop of SHOP_LIST) {
    const lv = levelOf(g, shop);
    if (lv === 0) {
      delete g.craft[shop];
      continue;
    }
    let c = g.craft[shop];
    if (!c) {
      const item = nextCraft(g, shop);
      if (!item) continue;
      take(g, RECIPES[item].cost);
      c = g.craft[shop] = { item, t: 0 };
    }
    c.t += dt;
    if (c.t >= craftTime(c.item, lv)) {
      g.stock[c.item] = stockOf(g, c.item) + craftYield(c.item, lv);
      delete g.craft[shop];
    }
  }
}

export function toggleCraft(g: Game, shop: ShopId): void {
  g.craftOff = g.craftOff.includes(shop) ? g.craftOff.filter((s) => s !== shop) : [...g.craftOff, shop];
}

export function bagText(bag: Bag): string {
  return Object.entries(bag)
    .filter(([, n]) => (n ?? 0) > 0)
    .map(([k, n]) => `${MATS[k as MatId].icon}${n}`)
    .join(' ');
}
