import { describe, expect, it } from 'vitest';
import {
  canStartNight,
  describeEvent,
  EVENT_LIST,
  EventId,
  MAX_ROSTER,
  MERCHANT_TRADES,
  NEWCOMER_HP_RATIO,
  resolveEvent,
  rollEvent,
} from './events';
import { createRun, Run, settleNight, startNight } from './run';
import { parseRun, serializeRun } from './save';
import { DEFAULT_ROSTER, update } from './sim';
import { TRAIT_INFO } from './people';

const plainRun = (seed = 1) => createRun(seed, 7, 'undead', DEFAULT_ROSTER.map((r) => ({ ...r })));

/** 把一局推進到第 2 天並強制指定事件，方便逐一測試 */
function withEvent(id: EventId, patch?: (r: Run) => void, seed = 1): Run {
  const run = plainRun(seed);
  run.night = 2;
  patch?.(run);
  run.event = { id, resolved: false };
  if (id === 'deserter' || id === 'illness') run.event.target = run.roster[1].id; // 瑪莎
  if (id === 'refugee') {
    run.lastEvent = null;
    rollEvent(run);
    // 流民必須是這個事件：重抽直到抽中，或手動組一個
    run.event = {
      id: 'refugee',
      resolved: false,
      newcomer: { id: 7, kind: 'archer', name: '旅人', hp: 60, maxHp: 60, origin: 'hunter', trait: 'nightEye' },
    };
  }
  return run;
}

describe('事件的抽取', () => {
  it('第 1 天沒有事件', () => {
    const run = plainRun();
    rollEvent(run);
    expect(run.event).toBeNull();
    expect(canStartNight(run)).toBe(true);
  });

  it('第 2 天起每天都有事件；同一個種子與日子結果相同', () => {
    for (let seed = 1; seed <= 30; seed++) {
      const a = plainRun(seed);
      a.night = 3;
      rollEvent(a);
      const b = plainRun(seed);
      b.night = 3;
      rollEvent(b);
      expect(a.event).not.toBeNull();
      expect(a.event).toEqual(b.event);
    }
  });

  it('同一種事件不會連續兩天出現', () => {
    for (let seed = 1; seed <= 30; seed++) {
      const run = plainRun(seed);
      let prev: string | null = null;
      for (let night = 2; night <= 7; night++) {
        run.night = night;
        rollEvent(run);
        expect(run.event!.id).not.toBe(prev);
        prev = run.event!.id;
      }
    }
  });

  it('每一種事件都有機會出現', () => {
    const seen = new Set<string>();
    for (let seed = 1; seed <= 200; seed++) {
      const run = plainRun(seed);
      run.night = 4;
      rollEvent(run);
      seen.add(run.event!.id);
    }
    expect([...seen].sort()).toEqual([...EVENT_LIST].sort());
  });

  it('不適用的事件不會出現：客滿沒有流民、人太少沒有逃兵、糧食太少沒有鼠患', () => {
    for (let seed = 1; seed <= 100; seed++) {
      const full = plainRun(seed);
      full.night = 4;
      while (full.roster.length < MAX_ROSTER) {
        const id = full.roster.length + 1;
        full.roster.push({ ...DEFAULT_ROSTER[0], id, name: `甲${id}` });
      }
      rollEvent(full);
      expect(full.event!.id).not.toBe('refugee');

      const few = plainRun(seed);
      few.night = 4;
      few.roster = few.roster.slice(0, 3);
      few.resources.food = 0;
      rollEvent(few);
      expect(few.event!.id).not.toBe('deserter');
      expect(few.event!.id).not.toBe('spoilage');
    }
  });

  it('逃兵優先是膽小的人', () => {
    let found = 0;
    for (let seed = 1; seed <= 300; seed++) {
      const run = plainRun(seed);
      run.night = 4;
      run.roster[3].trait = 'timid';
      rollEvent(run);
      if (run.event!.id === 'deserter') {
        found++;
        expect(run.event!.target).toBe(run.roster[3].id);
      }
    }
    expect(found).toBeGreaterThan(5);
  });

  it('流民的新人：編號與名字不與現有鎮民重複，血量符合特質', () => {
    let n = 0;
    for (let seed = 1; seed <= 300; seed++) {
      const run = plainRun(seed);
      run.night = 4;
      rollEvent(run);
      if (run.event!.id !== 'refugee') continue;
      n++;
      const nc = run.event!.newcomer!;
      expect(run.roster.map((r) => r.id)).not.toContain(nc.id);
      expect(run.roster.map((r) => r.name)).not.toContain(nc.name);
      expect(['militia', 'archer']).toContain(nc.kind);
      expect(nc.hp).toBe(Math.ceil(nc.maxHp * NEWCOMER_HP_RATIO)); // 流民到達時是虛弱的
      expect(nc.trait).not.toBe('none');
      expect(TRAIT_INFO[nc.trait]).toBeDefined();
    }
    expect(n).toBeGreaterThan(5);
  });
});

describe('處理事件', () => {
  it('事件未處理前不能入夜，處理後才可以', () => {
    const run = withEvent('priest');
    expect(canStartNight(run)).toBe(false);
    resolveEvent(run, 2);
    expect(canStartNight(run)).toBe(true);
  });

  it('同一個事件不能處理兩次；不存在的選項不會改變狀態', () => {
    const run = withEvent('priest', (r) => (r.resources.food = 10));
    expect(resolveEvent(run, 9)).toBeNull();
    expect(resolveEvent(run, -1)).toBeNull();
    expect(run.event!.resolved).toBe(false);
    expect(resolveEvent(run, 0)).not.toBeNull();
    const food = run.resources.food;
    expect(resolveEvent(run, 0)).toBeNull();
    expect(run.resources.food).toBe(food);
  });

  it('沒有事件時處理一律回傳 null', () => {
    const run = plainRun();
    expect(resolveEvent(run, 0)).toBeNull();
    expect(describeEvent(run)).toBeNull();
  });

  it('資源不足的選項不能選，並說明原因，且不會扣任何東西', () => {
    const run = withEvent('priest', (r) => {
      r.resources.food = 1;
      r.resources.iron = 0;
    });
    const view = describeEvent(run)!;
    expect(view.choices[0].enabled).toBe(false);
    expect(view.choices[0].reason).toContain('糧食不足');
    expect(view.choices[1].enabled).toBe(false);
    expect(resolveEvent(run, 0)).toBeNull();
    expect(resolveEvent(run, 1)).toBeNull();
    expect(run.resources).toEqual({ wood: 4, food: 1, iron: 0 });
    expect(run.event!.resolved).toBe(false);
    expect(resolveEvent(run, 2)).not.toBeNull(); // 婉拒永遠可以
  });

  it('流民：收留會加入名冊與工作表；婉拒沒有變化', () => {
    const a = withEvent('refugee');
    expect(resolveEvent(a, 0)).not.toBeNull();
    expect(a.roster).toHaveLength(7);
    expect(a.roster[6].name).toBe('旅人');
    expect(a.jobs[7]).toBe('rest');
    const b = withEvent('refugee');
    resolveEvent(b, 1);
    expect(b.roster).toHaveLength(6);
  });

  it('流民：客滿時不能收留', () => {
    const run = withEvent('refugee', (r) => {
      while (r.roster.length < MAX_ROSTER) {
        const id = r.roster.length + 1;
        r.roster.push({ ...DEFAULT_ROSTER[0], id, name: `甲${id}` });
      }
    });
    run.event = { ...run.event!, resolved: false };
    expect(describeEvent(run)!.choices[0].enabled).toBe(false);
    expect(resolveEvent(run, 0)).toBeNull();
    expect(run.roster).toHaveLength(MAX_ROSTER);
  });

  it('新加入的鎮民能參加夜戰', () => {
    const run = withEvent('refugee');
    resolveEvent(run, 0);
    const g = startNight(run);
    expect(g.villagers).toHaveLength(7);
    expect(g.villagers[6].trait).toBe('nightEye');
    expect(g.villagers[6].rangeBonus).toBe(1);
  });

  it('商人：三種交易各自扣除與取得正確的資源', () => {
    const expected = [
      { wood: 4, food: 5, iron: 3 },
      { wood: 0, food: 14, iron: 0 },
      { wood: 10, food: 8, iron: 0 },
    ];
    const start = [
      { wood: 4, food: 8, iron: 0 },
      { wood: 4, food: 8, iron: 0 },
      { wood: 4, food: 8, iron: 2 },
    ];
    for (let i = 0; i < MERCHANT_TRADES.length; i++) {
      const run = withEvent('merchant', (r) => (r.resources = { ...start[i] }));
      expect(resolveEvent(run, i)).not.toBeNull();
      expect(run.resources).toEqual(expected[i]);
    }
  });

  it('商人：資源不夠的交易不能選；不交易不改變資源', () => {
    const run = withEvent('merchant', (r) => (r.resources = { wood: 1, food: 1, iron: 0 }));
    const view = describeEvent(run)!;
    expect(view.choices.map((c) => c.enabled)).toEqual([false, false, false, true]);
    resolveEvent(run, 3);
    expect(run.resources).toEqual({ wood: 1, food: 1, iron: 0 });
  });

  it('逃兵：挽留耗糧食留下；放走失去鎮民並得到行囊', () => {
    const a = withEvent('deserter');
    resolveEvent(a, 0);
    expect(a.roster).toHaveLength(6);
    expect(a.resources.food).toBe(6);

    const b = withEvent('deserter');
    const before = { ...b.resources };
    resolveEvent(b, 1);
    expect(b.roster.map((r) => r.name)).not.toContain('瑪莎');
    expect(b.jobs[2]).toBeUndefined();
    expect(b.resources.wood).toBe(before.wood + 2);
    expect(b.resources.iron).toBe(before.iron + 1);
  });

  it('逃兵：威嚇的結果由種子決定，且兩種結果都會出現', () => {
    let stayed = 0;
    let left = 0;
    for (let seed = 1; seed <= 100; seed++) {
      const run = withEvent('deserter', undefined, seed);
      const food = run.resources.food;
      resolveEvent(run, 2);
      if (run.roster.length === 6) stayed++;
      else {
        left++;
        expect(run.resources.food).toBe(food - 3);
      }
      // 同種子重來結果相同
      const again = withEvent('deserter', undefined, seed);
      resolveEvent(again, 2);
      expect(again.roster.length).toBe(run.roster.length);
    }
    expect(stayed).toBeGreaterThan(30);
    expect(left).toBeGreaterThan(15);
  });

  it('糧倉鬧鼠：不管損失 3 糧食（不會變負），加固不損失但耗木石', () => {
    const a = withEvent('spoilage');
    resolveEvent(a, 0);
    expect(a.resources.food).toBe(5);
    const b = withEvent('spoilage', (r) => (r.resources.food = 3));
    resolveEvent(b, 0);
    expect(b.resources.food).toBe(0);
    const c = withEvent('spoilage');
    resolveEvent(c, 1);
    expect(c.resources.food).toBe(8);
    expect(c.resources.wood).toBe(2);
  });

  it('傷寒：熬藥耗糧食不扣血；隔離扣 25 血且最低留 1', () => {
    const a = withEvent('illness');
    resolveEvent(a, 0);
    expect(a.resources.food).toBe(6);
    expect(a.roster[1].hp).toBe(120);
    const b = withEvent('illness');
    resolveEvent(b, 1);
    expect(b.roster[1].hp).toBe(95);
    const c = withEvent('illness', (r) => (r.roster[1].hp = 10));
    resolveEvent(c, 1);
    expect(c.roster[1].hp).toBe(1);
  });

  it('舊倉庫：成功與意外兩種結果都會出現；無視沒有變化', () => {
    let good = 0;
    let bad = 0;
    for (let seed = 1; seed <= 100; seed++) {
      const run = withEvent('cache', undefined, seed);
      const before = { ...run.resources };
      const hp = run.roster.map((r) => r.hp);
      resolveEvent(run, 0);
      if (run.resources.food === before.food + 3) {
        good++;
        expect(run.resources.wood).toBe(before.wood + 3);
        expect(run.resources.iron).toBe(before.iron + 1);
      } else {
        bad++;
        expect(run.resources.wood).toBe(before.wood + 2);
        expect(run.roster.filter((r, i) => r.hp < hp[i])).toHaveLength(1);
      }
    }
    expect(good).toBeGreaterThan(40);
    expect(bad).toBeGreaterThan(15);
    const skip = withEvent('cache');
    resolveEvent(skip, 1);
    expect(skip.resources).toEqual({ wood: 4, food: 8, iron: 0 });
  });

  it('神父：祈福全員回血不超過上限；祝聖讓下一夜戰力提高且訓練不會把它蓋掉', () => {
    const a = withEvent('priest', (r) => (r.roster[0].hp = 100));
    resolveEvent(a, 0);
    expect(a.roster[0].hp).toBe(120);
    expect(a.resources.food).toBe(6);

    const b = withEvent('priest', (r) => (r.resources.iron = 1));
    resolveEvent(b, 1);
    expect(b.roster.every((r) => r.powerMul === 1.1)).toBe(true);
    expect(b.resources.iron).toBe(0);
    expect(startNight(b).villagers.every((v) => v.powerMul === 1.1)).toBe(true);
  });
});

describe('事件與一局、存檔', () => {
  it('夜晚結算進入隔天時會抽出新事件', () => {
    const run = plainRun(3);
    const g = startNight(run);
    g.nightLength = 5;
    g.spawnTimer = 1000;
    update(g, 6);
    settleNight(run, g);
    expect(run.night).toBe(2);
    expect(run.event).not.toBeNull();
    expect(run.event!.resolved).toBe(false);
    expect(run.lastEvent).toBe(run.event!.id);
  });

  it('未處理與已處理的事件都能存檔讀回', () => {
    const run = plainRun(3);
    run.night = 3;
    rollEvent(run);
    expect(parseRun(serializeRun(run))).toEqual(run);
    const view = describeEvent(run)!;
    const i = view.choices.findIndex((c) => c.enabled);
    resolveEvent(run, i);
    expect(parseRun(serializeRun(run))).toEqual(run);
  });

  it('逃兵被放走之後存檔仍可讀回（對象已不在名冊裡）', () => {
    const run = withEvent('deserter');
    resolveEvent(run, 1);
    expect(run.event!.target).toBe(2);
    const loaded = parseRun(serializeRun(run));
    expect(loaded).not.toBeNull();
    expect(loaded!.event!.result!.length).toBe(1);
  });

  it('舊存檔沒有事件欄位時視為今天沒有事件', () => {
    const obj = JSON.parse(serializeRun(plainRun(3)));
    delete obj.run.event;
    delete obj.run.lastEvent;
    const loaded = parseRun(JSON.stringify(obj))!;
    expect(loaded.event).toBeNull();
    expect(loaded.lastEvent).toBeNull();
  });

  const bad: [string, (r: any) => void][] = [
    ['事件種類不存在', (r) => (r.event = { id: 'dragon', resolved: false })],
    ['事件缺少 resolved', (r) => (r.event = { id: 'priest' })],
    ['對象不在名冊（未處理）', (r) => (r.event = { id: 'illness', resolved: false, target: 999 })],
    ['流民缺少新人', (r) => (r.event = { id: 'refugee', resolved: false })],
    ['非流民卻帶新人', (r) => (r.event = { id: 'priest', resolved: false, newcomer: r.roster[0] })],
    ['結果不是文字陣列', (r) => (r.event = { id: 'priest', resolved: true, result: [1] })],
    ['lastEvent 不存在', (r) => (r.lastEvent = 'dragon')],
  ];
  for (const [name, mutate] of bad) {
    it(`壞存檔會被拒絕：${name}`, () => {
      const obj = JSON.parse(serializeRun(plainRun(3)));
      mutate(obj.run);
      expect(parseRun(JSON.stringify(obj))).toBeNull();
    });
  }
});
