// 《邊境領主》的靜態資料：職業、建築、地城、名字。所有可調整的數值集中在這裡。

export type ClassId = 'lord' | 'warrior' | 'archer' | 'mage' | 'priest' | 'rogue';

export interface ClassInfo {
  name: string;
  icon: string;
  /** 一級時的數值 */
  hp: number;
  atk: number;
  def: number;
  spd: number;
  /** 每升一級增加的數值 */
  gHp: number;
  gAtk: number;
  gDef: number;
  desc: string;
}

export const CLASS_INFO: Record<ClassId, ClassInfo> = {
  lord: { name: '領主', icon: '👑', hp: 70, atk: 10, def: 6, spd: 5, gHp: 13, gAtk: 2.3, gDef: 1.5, desc: '同行時全隊攻擊 +10%；倒下不會死，只會昏迷' },
  warrior: { name: '戰士', icon: '🛡️', hp: 60, atk: 9, def: 6, spd: 4, gHp: 12, gAtk: 2, gDef: 1.5, desc: '血厚，敵人較常攻擊他' },
  archer: { name: '弓手', icon: '🏹', hp: 40, atk: 12, def: 3, spd: 7, gHp: 8, gAtk: 2.6, gDef: 0.8, desc: '每場戰鬥第一回合射兩箭' },
  mage: { name: '法師', icon: '🔮', hp: 32, atk: 10, def: 2, spd: 5, gHp: 6, gAtk: 2.3, gDef: 0.6, desc: '法術打中所有敵人（每個 60%）' },
  priest: { name: '牧師', icon: '✨', hp: 38, atk: 6, def: 3, spd: 5, gHp: 7, gAtk: 1.2, gDef: 1, desc: '治療隊友；有牧師站著時，倒下的人較不會死' },
  rogue: { name: '盜賊', icon: '🗡️', hp: 42, atk: 10, def: 3, spd: 9, gHp: 8, gAtk: 2.2, gDef: 0.9, desc: '25% 閃避；同行時金幣與素材 +25%' },
};

export const HIRE_CLASSES: ClassId[] = ['warrior', 'archer', 'mage', 'priest', 'rogue'];
export const MAX_LEVEL = 30;

/** 從 lv 升到 lv+1 需要的經驗 */
export function xpToNext(lv: number): number {
  return Math.round(15 * Math.pow(lv, 1.6));
}

// ── 裝備 ──
export const GEAR_MAX = 6;
/** 武器每級攻擊、防具每級防禦 */
export const WEAPON_ATK = 3;
export const ARMOR_DEF = 2;
/** 買第 n 級裝備（n 從 1 起算）的價格 */
export function gearPrice(n: number): number {
  return 25 * n * n + 15;
}
/** 商店等級 L 最多能賣到第 2L 級 */
export function gearCap(shopLevel: number): number {
  return Math.min(GEAR_MAX, shopLevel * 2);
}

// ── 建築 ──
export type BuildingId = 'guild' | 'tavern' | 'inn' | 'weapon' | 'armor' | 'apothecary' | 'training' | 'temple' | 'house';

export interface BuildingInfo {
  name: string;
  icon: string;
  /** 建造（一級）的價格；升到 L 級的價格為 base × L。mats 是礦石 */
  gold: number;
  mats: number;
  days: number;
  /** 每級每天的維護費 */
  upkeep: number;
  /** 每局最多幾棟（民宅可以很多棟） */
  limit: number;
  /** 需要多少聲望才能建造 */
  fame: number;
  /** 形狀：'#' 是建築佔的格子，'D' 是門口（必須在建築外、可以走） */
  shape: string[];
  desc: (lv: number) => string;
}

export const MAX_BUILDING_LEVEL = 3;

export const BUILDING_INFO: Record<BuildingId, BuildingInfo> = {
  guild: { shape: ['###', '###', '###', '.D.'], name: '冒險者公會', icon: '🏰', gold: 300, mats: 6, days: 3, upkeep: 0, limit: 1, fame: 0, desc: (l) => `成員上限 ${guildCapacity(l)} 人` },
  tavern: { shape: ['##', '##', 'D.'], name: '酒館', icon: '🍺', gold: 120, mats: 0, days: 2, upkeep: 2, limit: 1, fame: 0, desc: (l) => `來訪冒險者變多；冒險者每次進來喝酒花 ${2 * l} 金幣` },
  house: { shape: ['#', 'D'], name: '民宅', icon: '🏠', gold: 80, mats: 0, days: 1, upkeep: 0, limit: 12, fame: 0, desc: (l) => `每天稅收 ${houseTax(l)} 金幣` },
  inn: { shape: ['###', '###', '.D.'], name: '旅店', icon: '🛏️', gold: 180, mats: 0, days: 2, upkeep: 3, limit: 1, fame: 10, desc: (l) => `受傷的冒險者入住回血 ${15 + 10 * l}%，每次付 ${3 * l} 金幣` },
  weapon: { shape: ['##', '##', '.D'], name: '武器店', icon: '⚔️', gold: 220, mats: 2, days: 2, upkeep: 3, limit: 1, fame: 10, desc: (l) => `冒險者自掏腰包買武器，最高 +${gearCap(l)}` },
  armor: { shape: ['##', '##', 'D.'], name: '防具店', icon: '🥋', gold: 220, mats: 2, days: 2, upkeep: 3, limit: 1, fame: 10, desc: (l) => `冒險者自掏腰包買防具，最高 +${gearCap(l)}` },
  apothecary: { shape: ['#', '#', 'D'], name: '藥鋪', icon: '⚗️', gold: 160, mats: 1, days: 2, upkeep: 2, limit: 1, fame: 20, desc: (l) => `出征時每人自動買 ${l} 瓶藥水（每瓶 ${POTION_PRICE} 金幣）` },
  training: { shape: ['###', '##.', 'D..'], name: '訓練場', icon: '🎯', gold: 260, mats: 4, days: 3, upkeep: 4, limit: 1, fame: 30, desc: (l) => `冒險者每次進來訓練得到 ${4 * l} 點經驗` },
  temple: { shape: ['.#.', '###', '###', '.D.'], name: '神殿', icon: '⛪', gold: 380, mats: 8, days: 4, upkeep: 5, limit: 1, fame: 60, desc: (l) => `鎮上回血 +${10 * l}%／天；地城中倒下的人死亡率 −${7 * l}%` },
};

export const BUILDING_LIST = Object.keys(BUILDING_INFO) as BuildingId[];

export function guildCapacity(lv: number): number {
  return 2 + 2 * lv;
}
export function houseTax(lv: number): number {
  return 4 * lv;
}
export const POTION_PRICE = 12;

/** 升到 lv 級需要的費用 */
export function buildCost(id: BuildingId, lv: number): { gold: number; mats: number; days: number } {
  const b = BUILDING_INFO[id];
  return { gold: b.gold * lv, mats: b.mats * lv, days: b.days + (lv - 1) };
}

// ── 地城 ──
export interface DungeonInfo {
  name: string;
  /** 建議等級，也決定魔物強度 */
  rank: number;
  floors: number;
  /** 單程行軍要幾秒（一天是 24 秒） */
  travel: number;
  /** 這裡的魔物會掉的素材 */
  drops: MatId[];
  monsters: string[];
  boss: string;
}

export const DUNGEONS: DungeonInfo[] = [
  { name: '哥布林洞窟', rank: 1, floors: 3, travel: 8, drops: ['ore', 'ore', 'hide'], monsters: ['哥布林', '洞穴蝙蝠', '大老鼠'], boss: '哥布林頭目' },
  { name: '迷霧森林', rank: 3, floors: 4, travel: 12, drops: ['hide', 'herb', 'ore'], monsters: ['野狼', '毒蘑菇人', '森林盜匪'], boss: '霧中巨熊' },
  { name: '廢棄礦坑', rank: 6, floors: 4, travel: 16, drops: ['ore', 'ore', 'bone'], monsters: ['礦坑蜘蛛', '石像鬼', '狗頭人'], boss: '鐵甲蜈蚣' },
  { name: '亡者墓穴', rank: 9, floors: 5, travel: 20, drops: ['bone', 'herb', 'ore'], monsters: ['骷髏兵', '食屍鬼', '怨靈'], boss: '墓穴巫妖' },
  { name: '飛龍斷崖', rank: 12, floors: 5, travel: 26, drops: ['hide', 'ore', 'crystal'], monsters: ['鷹身女妖', '幼龍', '岩石巨人'], boss: '赤鱗飛龍' },
  { name: '深淵之門', rank: 15, floors: 6, travel: 32, drops: ['crystal', 'bone', 'ore', 'hide'], monsters: ['深淵惡魔', '影之騎士', '虛空觸手'], boss: '深淵之主' },
];

export interface MonsterStats {
  name: string;
  hp: number;
  atk: number;
  def: number;
  spd: number;
  xp: number;
  gold: number;
  boss: boolean;
}

export function monsterStats(rank: number, name: string, boss: boolean): MonsterStats {
  const m = {
    name,
    // 前期溫和、後期加速變強（二次項）
    hp: 14 + 9 * rank + 0.3 * rank * rank,
    atk: 4 + 2.2 * rank + 0.05 * rank * rank,
    def: 1 + 1.2 * rank,
    spd: 5,
    xp: 4 + 2 * rank,
    gold: 5 + 3 * rank,
    boss,
  };
  if (boss) {
    m.hp *= 4.5;
    m.atk *= 1.5;
    m.def *= 1.3;
    m.spd = 6;
    m.xp *= 6;
    m.gold *= 8;
  }
  return m;
}

/** 第一次攻破地城得到的聲望 */
export function firstClearFame(dungeon: number): number {
  return 15 * (dungeon + 1);
}

// ── 一局的長度：一年四季，每季 30 天 ──
export const DAYS_PER_SEASON = 30;
export const SEASONS = ['春', '夏', '秋', '冬'];
export const YEAR_DAYS = DAYS_PER_SEASON * SEASONS.length;

export function dateLabel(day: number): string {
  const s = Math.min(SEASONS.length - 1, Math.floor((day - 1) / DAYS_PER_SEASON));
  const d = ((day - 1) % DAYS_PER_SEASON) + 1;
  return `${SEASONS[s]}季 第 ${d} 天`;
}

// ── 領地 ──
/** 每格道路的價格 */
export const ROAD_COST = 2;

// ── 城外的練怪區 ──
export type FieldId = 'meadow' | 'forest' | 'wastes';
export interface FieldInfo {
  name: string;
  icon: string;
  /** 從城鎮哪一側的小路出去 */
  exit: 'east' | 'north' | 'west';
  fame: number;
  /** 魔物強度：從 min 開始，隨天數成長到 max */
  min: number;
  max: number;
  drops: MatId[];
}
export const FIELDS: Record<FieldId, FieldInfo> = {
  meadow: { name: '東邊草原', icon: '🌾', exit: 'east', fame: 0, min: 1, max: 4, drops: ['herb', 'hide', 'ore'] },
  forest: { name: '北方森林', icon: '🌲', exit: 'north', fame: 40, min: 4, max: 8, drops: ['herb', 'hide', 'ore', 'bone'] },
  wastes: { name: '西側荒地', icon: '🪨', exit: 'west', fame: 120, min: 8, max: 13, drops: ['ore', 'bone', 'crystal', 'hide'] },
};
export const FIELD_LIST = Object.keys(FIELDS) as FieldId[];
export function fieldRank(f: FieldId, day: number): number {
  const i = FIELDS[f];
  return Math.min(i.max, i.min + Math.floor((day - 1) / 15));
}

export const NAMES = [
  '亞倫', '貝拉', '卡爾', '黛娜', '艾德', '菲歐娜', '葛雷', '海倫', '伊凡', '茱莉',
  '凱爾', '莉娜', '馬可', '妮娜', '奧斯卡', '佩拉', '昆恩', '羅莎', '塞拉斯', '泰莎',
  '烏爾', '薇拉', '威爾', '珊卓', '雷恩', '艾莉絲', '布蘭', '柯拉', '德瑞克', '伊芙',
  '加文', '海莉', '洛克', '米拉', '諾亞', '歐菲', '派克', '瑞秋', '席恩', '提雅',
];

// ── 素材 ──
export type MatId = 'ore' | 'hide' | 'herb' | 'bone' | 'crystal';
export const MAT_LIST: MatId[] = ['ore', 'hide', 'herb', 'bone', 'crystal'];
export const MATS: Record<MatId, { name: string; icon: string; /** 給商人與委託參考的價值 */ value: number }> = {
  ore: { name: '礦石', icon: '🪨', value: 12 },
  hide: { name: '獸皮', icon: '🐾', value: 10 },
  herb: { name: '藥草', icon: '🌿', value: 8 },
  bone: { name: '骨頭', icon: '🦴', value: 16 },
  crystal: { name: '魔晶', icon: '💎', value: 45 },
};
export type Bag = Partial<Record<MatId, number>>;

// ── 生產：商店用素材做出商品，冒險者只能買有庫存的 ──
export type ShopId = 'weapon' | 'armor' | 'apothecary';
export const SHOP_LIST: ShopId[] = ['weapon', 'armor', 'apothecary'];
export type ItemId = 'weapon1' | 'weapon2' | 'weapon3' | 'armor1' | 'armor2' | 'armor3' | 'potion';
export const ITEM_LIST: ItemId[] = ['weapon1', 'weapon2', 'weapon3', 'armor1', 'armor2', 'armor3', 'potion'];
export interface Recipe {
  name: string;
  icon: string;
  shop: ShopId;
  /** 需要的商店等級 */
  lv: number;
  cost: Bag;
  /** 做一次要幾秒（商店每升一級快 25%） */
  time: number;
}
export const RECIPES: Record<ItemId, Recipe> = {
  weapon1: { name: '鐵製武器', icon: '🗡️', shop: 'weapon', lv: 1, cost: { ore: 2 }, time: 8 },
  weapon2: { name: '精鋼武器', icon: '⚔️', shop: 'weapon', lv: 2, cost: { ore: 3, bone: 1 }, time: 14 },
  weapon3: { name: '魔晶武器', icon: '🔱', shop: 'weapon', lv: 3, cost: { ore: 4, crystal: 1 }, time: 20 },
  armor1: { name: '皮甲', icon: '🦺', shop: 'armor', lv: 1, cost: { hide: 2 }, time: 8 },
  armor2: { name: '鎖子甲', icon: '🛡️', shop: 'armor', lv: 2, cost: { hide: 2, bone: 1 }, time: 14 },
  armor3: { name: '魔紋鎧', icon: '🥋', shop: 'armor', lv: 3, cost: { hide: 2, crystal: 1 }, time: 20 },
  potion: { name: '藥水', icon: '🧪', shop: 'apothecary', lv: 1, cost: { herb: 1 }, time: 5 },
};
/** 裝備 +n 用的是第幾階商品（+1、+2 是第 1 階） */
export function gearTier(n: number): 1 | 2 | 3 {
  return Math.min(3, Math.ceil(n / 2)) as 1 | 2 | 3;
}
export function gearItem(kind: 'weapon' | 'armor', n: number): ItemId {
  return `${kind}${gearTier(n)}` as ItemId;
}
/** 每種商品最多囤多少（依商店等級） */
export function stockCap(item: ItemId, shopLv: number): number {
  return item === 'potion' ? 4 + 4 * shopLv : 2 + shopLv;
}
/** 藥鋪等級越高，一次做越多瓶 */
export function craftYield(item: ItemId, shopLv: number): number {
  return item === 'potion' ? shopLv : 1;
}

/** 魔物的英文代號：美術圖的檔名用這個（見 docs/lord-art.md） */
export const MONSTER_SLUG: Record<string, string> = {
  哥布林: 'goblin',
  洞穴蝙蝠: 'bat',
  大老鼠: 'rat',
  哥布林頭目: 'goblin_chief',
  野狼: 'wolf',
  毒蘑菇人: 'mushroom',
  森林盜匪: 'bandit',
  霧中巨熊: 'mist_bear',
  礦坑蜘蛛: 'spider',
  石像鬼: 'gargoyle',
  狗頭人: 'kobold',
  鐵甲蜈蚣: 'iron_centipede',
  骷髏兵: 'skeleton',
  食屍鬼: 'ghoul',
  怨靈: 'wraith',
  墓穴巫妖: 'lich',
  鷹身女妖: 'harpy',
  幼龍: 'drake',
  岩石巨人: 'rock_golem',
  赤鱗飛龍: 'red_wyvern',
  深淵惡魔: 'demon',
  影之騎士: 'shadow_knight',
  虛空觸手: 'void_tentacle',
  深淵之主: 'abyss_lord',
};
