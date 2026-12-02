// 建築：在營地解鎖後，每局可以花木石各建造一次。純資料。

export type BuildingId = 'watchtower' | 'herbGarden' | 'forge';
export const BUILDING_LIST: BuildingId[] = ['watchtower', 'herbGarden', 'forge'];

export interface BuildingInfo {
  label: string;
  desc: string;
  /** 建造需要的木石 */
  woodCost: number;
}

export const BUILDING_INFO: Record<BuildingId, BuildingInfo> = {
  watchtower: { label: '瞭望塔', desc: '夜晚所有弓手的射程 +1', woodCost: 8 },
  herbGarden: { label: '藥草園', desc: '每天早上全員回復 10 點血量', woodCost: 6 },
  forge: { label: '鐵料工坊', desc: '每天自動產出 1 鐵料', woodCost: 6 },
};

/** 藥草園每天的回復量、工坊每天的產量 */
export const HERB_GARDEN_HEAL = 10;
export const FORGE_IRON = 1;
