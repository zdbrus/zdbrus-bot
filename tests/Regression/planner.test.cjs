// Run with: node --test tests\Regression\planner.test.cjs
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const { test } = require('node:test');

const html = fs.readFileSync(path.join(__dirname, '..', '..', 'src', 'Planner', 'planner.html'), 'utf8');
const engineScript = html.match(/<script>([\s\S]*?)<\/script>/)[1];
const context = { module: { exports: {} } };
vm.runInNewContext(engineScript, context);
const E = context.module.exports;
for (const match of html.matchAll(/<script>([\s\S]*?)<\/script>/g)) new vm.Script(match[1]);
const crystalContext = { fin: Number.isFinite };
vm.runInNewContext(html.slice(html.indexOf('const CRYSTAL_SLOTS ='), html.indexOf('const crystalReady =')) +
  '\nglobalThis.options = crystalOptions;', crystalContext);
const ids = Object.keys(E.WAR_MACHINES);
const role = id => E.WAR_MACHINES[id].spec;
const machine = (id, level = 1, extra = {}) => ({ id, level, owned: true, ...extra });
const account = (machines, heroes = []) => ({ machines, heroes, engineerLevel: 1 });
const score = (a, m, mode, crew = []) => {
  const stats = E.machineStats(m, a, crew);
  return mode === 'arena' ? stats.arenaPower : stats.battlePower;
};
const plain = value => JSON.parse(JSON.stringify(value));

test('balanced crystal rows use server priority, cheaper boundary ties and exact hero targeting', () => {
  const item = (hero, slot, cost) => ({ hero, slot, cost, level: 0, powerGain: 100,
    values: { balanced: { all: (slot === 6 ? 4 : 1) / cost, hero: (slot === 6 ? 4 : 1) / cost } } });
  const ring = item(1, 6, 239), relic = item(2, 7, 60), wrist = item(3, 3, 60);
  assert.equal(crystalContext.options([ring, relic, wrist], 'balanced', -1)[0].slot, 6);
  ring.cost = 240; ring.values.balanced.all = 4 / 240;
  assert.equal(crystalContext.options([ring, relic, wrist], 'balanced', -1)[0].slot, 7);
  ring.cost = 241; ring.values.balanced.all = 4 / 241;
  assert.equal(crystalContext.options([ring, relic, wrist], 'balanced', -1)[2].slot, 6);
  assert.deepEqual(plain(crystalContext.options([ring, relic, wrist], 'balanced', 1)).map(i => i.hero), [1]);
  assert.equal(crystalContext.options([{ ...ring, cost: NaN }], 'balanced', -1).length, 0);
  assert.match(html, /<select id="crystal-goal"[^>]*>\s*<option value="balanced">/);
});

for (const mode of ['campaign', 'arena']) {
  test(`${mode}: low-power healer and tank both survive stronger damage machines`, () => {
    const a = account(ids.map(id => machine(id, role(id) === 'damage' ? 100 : 1)));
    const r = E.optimize(a, { mode, requireTank: true });
    assert.equal(r.squad.length, 5);
    assert.equal(new Set(r.squad).size, 5);
    assert.ok(r.squad.some(id => role(id) === 'tank'));
    assert.ok(r.squad.some(id => role(id) === 'healer'));
    const damage = a.machines.filter(m => role(m.id) === 'damage')
      .sort((x, y) => score(a, y, mode) - score(a, x, mode));
    assert.deepEqual(r.squad.filter(id => role(id) === 'damage').sort(),
      plain(damage.slice(0, 3).map(m => m.id).sort()));
  });

  test(`${mode}: preserve a sole tank when inserting a healer`, () => {
    const a = account([
      ...ids.filter(id => role(id) === 'damage').map(id => machine(id, 100)),
      machine('fortress', 50), machine('hunter'),
    ]);
    const r = E.optimize(a, { mode, requireTank: true });
    assert.ok(r.squad.includes('fortress'));
    assert.ok(r.squad.includes('hunter'));
  });

  test(`${mode}: lineup maximizes solo power subject to owned role requirements`, () => {
    const a = account(ids.map((id, i) => machine(id, i * 7 + 1)));
    const r = E.optimize(a, { mode, requireTank: true });
    let best = -Infinity;
    for (let mask = 0; mask < 1 << ids.length; mask++) {
      const squad = a.machines.filter((_, i) => mask & (1 << i));
      if (squad.length !== 5 || !squad.some(m => role(m.id) === 'tank') ||
          !squad.some(m => role(m.id) === 'healer')) continue;
      best = Math.max(best, squad.reduce((total, m) => total + score(a, m, mode), 0));
    }
    assert.ok(Math.abs(r.squadPower - best) < 1e-8);
  });

  test(`${mode}: unavailable roles, small rosters and empty accounts remain valid`, () => {
    for (const roster of [
      [], ['hunter'], ['hunter', 'fortress'], ['aegis', 'hunter', 'fortress'],
      ids.filter(id => role(id) !== 'healer'),
      ids.filter(id => role(id) !== 'tank'),
      ids.filter(id => role(id) === 'damage'),
    ]) {
      const a = account(roster.map(id => machine(id)));
      const r = E.optimize(a, { mode, requireTank: true });
      assert.equal(r.squad.length, Math.min(5, roster.length));
      assert.equal(new Set(r.squad).size, r.squad.length);
      for (const spec of ['tank', 'healer']) {
        if (roster.some(id => role(id) === spec))
          assert.ok(r.squad.some(id => role(id) === spec));
      }
      assert.ok(Number.isFinite(r.squadPower));
    }
    const a = account(ids.map(id => machine(id, 1, { owned: role(id) === 'damage' })));
    assert.ok(E.optimize(a, { mode, requireTank: true }).squad.every(id => role(id) === 'damage'));
  });

  test(`${mode}: crew is unique, capped and locked assignments survive`, () => {
    const heroes = Array.from({ length: 8 }, (_, i) => ({
      id: `hero-${i}`, spec: ['damage', 'tank', 'healer'][i % 3], jewels: {},
    }));
    const a = { ...account(ids.map(id => machine(id)), heroes), crewSlots: 1 };
    const before = JSON.stringify(a);
    const r = E.optimize(a, { mode, requireTank: true, locked: { 'hero-0': 'fortress' } });
    assert.deepEqual(plain(r.crews.fortress), ['hero-0']);
    const assigned = Object.values(r.crews).flat();
    assert.equal(assigned.length, 5);
    assert.equal(new Set(assigned).size, 5);
    assert.ok(Object.values(r.crews).every(crew => crew.length <= a.crewSlots));
    const expected = r.squad.reduce((total, id) => total + score(a,
      a.machines.find(m => m.id === id), mode,
      r.crews[id].map(hid => heroes.find(h => h.id === hid))), 0);
    assert.equal(r.squadPower, expected);
    assert.equal(JSON.stringify(a), before);
  });
}

test('default options still require a healer, without forcing a tank', () => {
  const a = account(ids.map(id => machine(id, role(id) === 'damage' ? 100 : 1)));
  const r = E.optimize(a);
  assert.ok(r.squad.some(id => role(id) === 'healer'));
  assert.ok(!r.squad.some(id => role(id) === 'tank'));
});

test('Arena machine selection differs from Campaign when power rankings differ', () => {
  const a = account([
    machine('aegis', 1, { basicOverride: { damage: 1e12, health: 5100, armor: 115 } }),
    ...['cloudfist', 'firecracker', 'talos', 'harvester', 'judgement'].map(id => machine(id, 300)),
    machine('hunter'), machine('fortress'),
  ]);
  const campaign = E.optimize(a, { mode: 'campaign', requireTank: true });
  const arena = E.optimize(a, { mode: 'arena', requireTank: true });
  assert.ok(campaign.squad.includes('aegis'));
  assert.ok(!arena.squad.includes('aegis'));
});

test('greedy crew fill uses Arena marginal power, not Campaign power', () => {
  const heroes = [{ id: 'hero', spec: 'healer', jewels: {} }];
  const a = { ...account([
    machine('aegis', 1, { basicOverride: { damage: 1e12, health: 5100, armor: 115 } }),
    machine('hunter', 300),
  ], heroes), crewSlots: 1 };
  const campaign = E.optimize(a, { mode: 'campaign' });
  const arena = E.optimize(a, { mode: 'arena' });
  assert.deepEqual(plain(campaign.crews), { aegis: ['hero'], hunter: [] });
  assert.deepEqual(plain(arena.crews), { aegis: [], hunter: ['hero'] });
});

// A real account read from the game on 2026-12-17: pre-crew stats, crews and the game's own finished numbers.
const LIVE_HEROES = [
  [0, 'tank', [['ankh', 3, 2], ['rune', 3, 3], ['idol', 3, 1], ['necklace', 3, 1], ['trinket', 2, 0]], [19.5, 15, 32.2]],
  [1, 'damage', [['ankh', 3, 2], ['rune', 3, 3], ['idol', 3, 0], ['necklace', 1, 2]], [19.6, 11, 12]],
  [2, 'damage', [['ankh', 3, 3], ['rune', 2, 3], ['idol', 2, 1], ['talisman', 1, 2]], [21, 11, 5.5]],
  [3, 'damage', [['ankh', 3, 1], ['rune', 3, 3], ['idol', 3, 1], ['talisman', 1, 2], ['necklace', 3, 3], ['trinket', 1, 2]], [34.3, 19, 24.5]],
  [4, 'healer', [['ankh', 3, 1], ['rune', 3, 3], ['idol', 2, 1], ['talisman', 3, 3]], [20.5, 30.8, 5.5]],
  [21, 'tank', [['ankh', 3, 1], ['rune', 3, 1], ['idol', 3, 1], ['necklace', 2, 1]], [15, 9.5, 21]],
].map(([id, spec, jewels, game]) => ({ id, spec, game,
  jewels: Object.fromEntries(jewels.map(([slot, rarity, level]) => [slot, { rarity, level }])) }));
const LIVE_MACHINES = [
  ['fortress', [1483.545974108303, 35476.09938085073, 967.5299831141109], [0, 4], [60825, 1660281, 37443], 41759, 6530],
  ['judgement', [2138.3261273945504, 7291.242615099026, 139.61953943806645], [3], [75482, 145824, 3560], 18668, 4657],
  ['talos', [2173.17716802305, 9307.969295871097, 201.6726680772071], [21], [34770, 97733, 4436], 12467, 4067],
  ['cloudfist', [3128.9919653910342, 16425.176269941665, 247.4914499299248], [1, 2], [130166, 377779, 4578], 28909, 5389],
];
const liveAccount = () => ({ ...account(LIVE_MACHINES.map(([id, [damage, health, armor]]) =>
  machine(id, 1, { basicOverride: { damage, health, armor } })), LIVE_HEROES), engineerLevel: 4, crewSlots: 4 });

test('crew bonus, battle stats, power and arena power match the game for a real account', () => {
  for (const h of LIVE_HEROES)
    E.ATTRS.forEach((attr, i) => assert.ok(Math.abs(E.crewMemberBonus(h, attr) - h.game[i]) < 1e-9, `${h.id} ${attr}`));
  const a = liveAccount();
  for (const [id, , crewIds, battle, power, arenaPower] of LIVE_MACHINES) {
    const stats = E.machineStats(a.machines.find(m => m.id === id), a, crewIds.map(c => LIVE_HEROES.find(h => h.id === c)));
    E.ATTRS.forEach((attr, i) => assert.ok(Math.abs(stats.battle[attr] / battle[i] - 1) < 5e-4, `${id} ${attr}`));
    assert.ok(Math.abs(stats.battlePower - power) <= 2, `${id} power ${stats.battlePower}`);
    assert.ok(Math.abs(stats.arenaPower - arenaPower) <= 2, `${id} arena ${stats.arenaPower}`);
  }
});

// Every way to seat the heroes (or bench them) on a fixed squad, for checking the optimizer's answer.
function bruteBest(a, squad, mode) {
  const heroes = a.heroes, cap = a.crewSlots, seats = new Array(heroes.length).fill(-1);
  let best = -1;
  (function place(i) {
    if (i === heroes.length) {
      const crews = squad.map((_, k) => heroes.filter((_, j) => seats[j] === k));
      if (crews.some(c => c.length > cap)) return;
      const total = squad.reduce((s, m, k) => s + score(a, m, mode, crews[k]), 0);
      if (total > best) best = total;
      return;
    }
    for (let k = -1; k < squad.length; k++) { seats[i] = k; place(i + 1); }
  })(0);
  return best;
}

test('optimizer finds the best crews for a real account in Campaign and Arena', () => {
  const a = liveAccount();
  for (const mode of ['campaign', 'arena']) {
    const r = E.optimize(a, { mode, requireTank: true });
    const best = bruteBest(a, r.squad.map(id => a.machines.find(m => m.id === id)), mode);
    assert.ok(Math.abs(r.squadPower - best) < 1e-6, `${mode}: ${r.squadPower} vs best ${best}`);
  }
  // Campaign wants three heroes on Fortress, which swaps alone could never reach.
  const campaign = E.optimize(a, { mode: 'campaign', requireTank: true });
  assert.equal(campaign.crews.fortress.length, 3);
});

test('optimizer matches the best crews on random rosters', () => {
  let seed = 1;
  const rnd = n => { seed = (seed * 1103515245 + 12345) % 2147483648; return Math.floor(seed / 2147483648 * n); };
  const specs = ['damage', 'tank', 'healer'], types = Object.keys(E.JEWEL_TYPES);
  for (let t = 0; t < 25; t++) {
    const machines = ids.slice().sort(() => rnd(3) - 1).slice(0, 4).map(id => machine(id, 1 + rnd(40),
      { rarity: rnd(4), blueprints: { damage: rnd(30), health: rnd(30), armor: rnd(30) } }));
    const heroes = [...Array(5)].map((_, i) => ({ id: i, spec: specs[rnd(3)],
      jewels: Object.fromEntries(types.filter(() => rnd(10) < 7).map(k => [k, { rarity: 1 + rnd(5), level: rnd(8) }])) }));
    const a = { ...account(machines, heroes), engineerLevel: 10, crewSlots: 2 + rnd(2) };
    for (const mode of ['campaign', 'arena']) {
      const r = E.optimize(a, { mode });
      const best = bruteBest(a, r.squad.map(id => machines.find(m => m.id === id)), mode);
      assert.ok(r.squadPower >= best * (1 - 1e-3), `roster ${t} ${mode}: ${r.squadPower} vs ${best}`);
    }
  }
});

test('locked heroes stay put through the shake rounds', () => {
  const a = liveAccount();
  const r = E.optimize(a, { mode: 'campaign', requireTank: true, locked: { 21: 'judgement', 3: 'talos' } });
  assert.ok(r.crews.judgement.includes(21));
  assert.ok(r.crews.talos.includes(3));
});

test('campaign power needed matches the game after patch 9.1.4', () => {
  // First mission of each difficulty and missions 10/11 of Normal, read from the game on 2026-12-17.
  const game = { easy: [2300, 2600, 3000], normal: [145200, 165000, 187400], hard: [70579400, 80187200, 91102800],
    insane: [2028305001600], nightmare: [19883904202486000], merciless: [1.9628273642569292e+24] };
  for (const [d, list] of Object.entries(game))
    list.forEach((v, i) => assert.ok(Math.abs(E.requiredPower(d, i + 1) / v - 1) < 0.02, `${d} ${i + 1}`));
  const n10 = E.requiredPower('normal', 10), n11 = E.requiredPower('normal', 11);
  assert.ok(Math.abs(n11 / n10 - 2.4514) < 0.001, 'x3 step every 10 missions');
});

test('jewel effects match the game table (enchant level 9 is 24)', () => {
  // JewelHandler tables read from the game on 2026-12-17.
  const enchant = [0, 1.5, 2, 3, 4, 6, 8, 12, 16, 24, 32, 48, 64, 96, 128, 192, 256, 384, 512];
  enchant.forEach((v, l) => assert.equal(E.JEWEL_LEVEL_EFFECT[l], v, `level ${l}`));
  [0, 2, 4, 8, 16, 32, 64, 128, 256, 512].forEach((v, r) => assert.equal(E.JEWEL_RARITY_EFFECT[r], v, `rarity ${r}`));
  assert.equal(E.jewelEffect(9, 9), 512 + 24);
  // The live jewels the game reported: rarity 3 level 2 = 10, rarity 3 level 3 = 11, rarity 2 level 0 = 4.
  assert.equal(E.jewelEffect(3, 2), 10); assert.equal(E.jewelEffect(3, 3), 11); assert.equal(E.jewelEffect(2, 0), 4);
});

test('jewel enchant prices come from the game table by tier', () => {
  // JewelHandler.allJewelsEnchantCost read from the game on 2026-12-17 (first levels of each tier).
  const ctx = { module: { exports: {} } };
  vm.runInNewContext(engineScript, ctx);
  const F = ctx.module.exports;
  F.setJewelTable({ cost: { 1: { 0: 30, 1: 60, 7: 3840, 8: 5760 }, 2: { 0: 60, 1: 120, 8: 11520 } } });
  assert.equal(F.JEWEL_COST[1][8], 5760);
  assert.equal(F.JEWEL_COST[2][0], 60);
  assert.equal(F.JEWEL_COST[2][8], 11520);
  F.setJewelTable({ enchant: { 9: 24 }, rarity: { ankh: { 3: 8 } } });
  assert.equal(F.jewelEffect(3, 6), 8 + 8); // rarity 3 tops out at level 6
  assert.equal(F.JEWEL_LEVEL_EFFECT[9], 24);
});
