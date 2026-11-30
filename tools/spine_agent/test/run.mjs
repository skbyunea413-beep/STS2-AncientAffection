// Self-test on a small made-up rig (no pictures, no editor needed): node test/run.mjs
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { loadRig, buildRig, Fail } from '../lib/load.mjs';
import { Playback } from '../lib/pose.mjs';
import { evaluate, insertKey, setKey, fit, addOffset, splitCombined } from '../lib/curves.mjs';
import { edit } from '../lib/edit.mjs';
import { check, diff } from '../lib/check.mjs';
import { render, parts } from '../lib/look.mjs';
import { info, pose, sample } from '../lib/inspect.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'spine-agent-test-'));
let passed = 0, failed = 0;
function test(name, fn) {
  try { fn(); passed++; console.log(`ok    ${name}`); }
  catch (error) { failed++; console.log(`FAIL  ${name}\n      ${String(error.stack ?? error).split('\n').slice(0, 4).join('\n      ')}`); }
}
function ok(condition, message) { if (!condition) throw new Error(message ?? 'assertion failed'); }
function near(a, b, tolerance, message) { if (!(Math.abs(a - b) <= tolerance)) throw new Error(`${message ?? 'value'}: ${a} is not within ${tolerance} of ${b}`); }
function throws(fn, pattern) {
  try { fn(); } catch (error) { ok(error instanceof Fail, `expected a Fail, got ${error}`); ok(pattern.test(error.message), `message "${error.message}" does not match ${pattern}`); return; }
  throw new Error('expected an error');
}

// ---- the rig: a torso with an FK arm, an IK leg, a few boxes, a loop and an attack
const stick = {
  skeleton: { spine: '4.2.43', x: -60, y: 0, width: 120, height: 220 },
  bones: [
    { name: 'root' },
    { name: 'hip', parent: 'root', y: 100 },
    { name: 'torso', parent: 'hip', length: 60, rotation: 90 },
    { name: 'head', parent: 'torso', length: 20, x: 60 },
    { name: 'arm_upper', parent: 'torso', length: 40, x: 55, rotation: -150 },
    { name: 'arm_lower', parent: 'arm_upper', length: 40, x: 40, rotation: 20 },
    { name: 'hand', parent: 'arm_lower', length: 10, x: 40 },
    { name: 'thigh', parent: 'hip', length: 52, rotation: -80 },
    { name: 'shin', parent: 'thigh', length: 52, x: 52, rotation: -20 },
    { name: 'foot_target', parent: 'root', x: 12, y: 2 },
  ],
  slots: [
    { name: 'leg', bone: 'thigh', attachment: 'leg' },
    { name: 'body', bone: 'torso', attachment: 'body' },
    { name: 'arm', bone: 'arm_upper', attachment: 'arm' },
    { name: 'fist', bone: 'hand', attachment: 'fist' },
  ],
  ik: [{ name: 'leg_ik', bones: ['thigh', 'shin'], target: 'foot_target', bendPositive: false }],
  skins: [{
    name: 'default', attachments: {
      leg: { leg: { x: 26, width: 52, height: 12 } }, body: { body: { x: 30, width: 60, height: 30 } },
      arm: { arm: { x: 20, width: 40, height: 10 } }, fist: { fist: { x: 5, width: 12, height: 12 }, open: { x: 6, width: 16, height: 14 } },
    },
  }],
  events: { hit: {} },
  animations: {
    idle_loop: {
      bones: {
        torso: { rotate: [{ value: 0, curve: [0.3, 0, 0.7, 6] }, { time: 1, value: 6, curve: [1.3, 6, 1.7, 0] }, { time: 2 }] },
        arm_upper: { rotate: [{ value: 0, curve: [0.4, 0, 0.8, -10] }, { time: 1.2, value: -10, curve: [1.5, -10, 1.8, 0] }, { time: 2 }] },
        hip: { translate: [{ curve: [0.3, 0, 0.7, 0, 0.3, 0, 0.7, -8] }, { time: 1, y: -8, curve: [1.3, 0, 1.7, 0, 1.3, -8, 1.7, 0] }, { time: 2 }] },
      },
    },
    attack: {
      bones: {
        arm_upper: { rotate: [{}, { time: 0.2, value: 40, curve: 'stepped' }, { time: 0.3, value: -60 }, { time: 0.8 }] },
        arm_lower: { rotate: [{}, { time: 0.3, value: -20 }, { time: 0.8 }] },
      },
      slots: { fist: { attachment: [{ time: 0.2, name: 'open' }, { time: 0.6, name: 'fist' }] } },
      events: [{ time: 0.3, name: 'hit' }],
    },
  },
};
const file = path.join(dir, 'stick.json');
fs.writeFileSync(file, JSON.stringify(stick));
const boneAt = (rigFile, anim, time, bone) => new Playback(loadRig(rigFile), { anim, physics: 'none', loop: false }).seek(time).findBone(bone);
const run = (ops, name = 'out.json', source = file) => { const out = path.join(dir, name); const r = edit(source, ops, { out }); return { ...r, out }; };

// ---- reading
test('loads JSON, lists what is in it', () => {
  const rig = loadRig(file);
  ok(rig.version === '4.2.43' && rig.data.bones.length === 10);
  const text = info(rig).text;
  ok(/idle_loop/.test(text) && /attack/.test(text) && /hit@0.3/.test(text), text);
  ok(/leg_ik: thigh -> shin reaches for foot_target/.test(info(rig, { constraints: true }).text));
  ok(/arm_upper/.test(info(rig, { find: 'ARM' }).text));
});
test('names that do not exist get suggestions', () => {
  throws(() => pose(loadRig(file), { anim: 'idel_loop', time: 0 }), /Did you mean: idle_loop/);
  throws(() => pose(loadRig(file), { anim: 'attack', time: 0, bones: ['arm_uper'] }), /Did you mean: arm_upper/);
  throws(() => loadRig(path.join(dir, 'nope.json')), /File not found/);
});
test('pose measures world positions', () => {
  const p = pose(loadRig(file), { bones: ['head', 'hip'] }).data.poses[0].bones;
  near(p[0].world.x, 0, 0.01); near(p[0].world.y, 160, 0.01); near(p[0].world.rotation, 90, 0.01); near(p[0].world.tipY, 180, 0.01);
  const ik = pose(loadRig(file), { ik: true }).data.poses[0].ik[0];
  ok(ik.reach < 1 && ik.bendPositive === false);
});
test('sample reports range and extremes', () => {
  const s = sample(loadRig(file), { anim: 'idle_loop', bones: ['hip'], fields: ['wy'] }).data.summary[0];
  near(s.min, 92, 0.1); near(s.minAt, 1, 0.05); near(s.range, 8, 0.1);
});

// ---- curve maths against the runtime
test('evaluate agrees with the runtime', () => {
  const keys = stick.animations.idle_loop.bones.torso.rotate;
  for (const t of [0, 0.25, 0.5, 0.9, 1, 1.4, 1.99]) near(evaluate(keys, t, 0) + 90, boneAt(file, 'idle_loop', t, 'torso').rotation, 0.05, `t=${t}`);
});
test('inserting a key does not change the motion', () => {
  const keys = structuredClone(stick.animations.idle_loop.bones.torso.rotate), before = [];
  for (let t = 0; t <= 2; t += 0.05) before.push(evaluate(keys, t, 0));
  insertKey(keys, 0.37, 0); insertKey(keys, 1.61, 0);
  ok(keys.length === 5);
  let i = 0;
  for (let t = 0; t <= 2; t += 0.05) near(evaluate(keys, t, 0), before[i++], 1e-6, `t=${t}`);
});
test('splitting x/y timelines keeps the motion', () => {
  const copy = structuredClone(stick);
  splitCombined(copy.animations.idle_loop.bones.hip);
  ok(copy.animations.idle_loop.bones.hip.translatey && !copy.animations.idle_loop.bones.hip.translate && !copy.animations.idle_loop.bones.hip.translatex);
  const f = path.join(dir, 'split.json');
  fs.writeFileSync(f, JSON.stringify(copy));
  for (const t of [0.2, 0.5, 1, 1.5]) near(boneAt(f, 'idle_loop', t, 'hip').y, boneAt(file, 'idle_loop', t, 'hip').y, 1e-4);
});
test('setKey keeps neighbours and applies the ease', () => {
  const keys = [{ value: 0 }, { time: 1, value: 10 }];
  setKey(keys, 0.5, 20, 0, 'ease');
  near(evaluate(keys, 0.5, 0), 20, 1e-9); near(evaluate(keys, 0, 0), 0, 1e-9); near(evaluate(keys, 1, 0), 10, 1e-9);
  ok(evaluate(keys, 0.1, 0) < 20 * 0.2 * 0.7, 'an ease starts slower than a straight line');
});
test('fit turns samples into few keys within tolerance', () => {
  const samples = Array.from({ length: 121 }, (_, i) => [i / 60, 30 * Math.sin(i / 60 * Math.PI)]);
  const keys = fit(samples, 0.3, 0);
  ok(keys.length <= 8, `too many keys: ${keys.length}`);
  for (const [t, v] of samples) near(evaluate(keys, t, 0), v, 0.31, `t=${t}`);
});
test('an offset adds exactly its envelope at the keys and stays smooth', () => {
  const keys = structuredClone(stick.animations.idle_loop.bones.torso.rotate), base = t => evaluate(stick.animations.idle_loop.bones.torso.rotate, t, 0);
  addOffset(keys, [[0.4, 0], [0.8, 12], [1.6, 0]], 0);
  near(evaluate(keys, 0.8, 0), base(0.8) + 12, 1e-6); near(evaluate(keys, 0.2, 0), base(0.2), 1e-6); near(evaluate(keys, 1.9, 0), base(1.9), 1e-6);
  near(evaluate(keys, 0.6, 0), base(0.6) + 6, 1.5, 'half way up the envelope');
  near(evaluate(keys, 1, 0), base(1) + 12 * (1 - (3 * 0.25 ** 2 - 2 * 0.25 ** 3)), 2.5, 'on the way down');
});

// ---- editing
test('keys: new animation, values, eases, runtime agrees', () => {
  const r = run([
    { op: 'new_anim', name: 'nod' },
    { op: 'keys', anim: 'nod', bone: 'head', rotate: [[0, 0], [0.2, -25, 'easeOut'], [0.5, 10, 'overshoot'], [0.8, 0]], x: [[0, 0], [0.5, 4]] },
  ]);
  near(boneAt(r.out, 'nod', 0.2, 'head').rotation, -25, 0.01); near(boneAt(r.out, 'nod', 0.5, 'head').x, 64, 0.01);
  near(r.animations.nod, 0.8, 1e-6);
  ok(r.animations.attack === 0.8 && r.animations.idle_loop === 2);
});
test('keys with add and replace', () => {
  const r = run([{ op: 'keys', anim: 'attack', bone: 'arm_upper', rotate: [[0.1, 5], [0.5, 5]], add: true, replace: 'range' }]);
  const keys = JSON.parse(fs.readFileSync(r.out)).animations.attack.bones.arm_upper.rotate;
  ok(!keys.some(k => (k.time ?? 0) > 0.1 + 1e-6 && (k.time ?? 0) < 0.5 - 1e-6), 'keys inside the range are gone');
  near(boneAt(r.out, 'attack', 0.1, 'arm_upper').rotation, -150 + 20 + 5, 0.01);
});
test('reach puts the hand on the target and holds between times', () => {
  const r = run([{ op: 'new_anim', name: 'grab', copy: 'idle_loop' }, { op: 'reach', anim: 'grab', chain: ['arm_upper', 'arm_lower'], end: 'hand', times: [0.5, 1.5], to: [55, 150] }]);
  for (const t of [0.5, 1.5]) { const h = boneAt(r.out, 'grab', t, 'hand'); near(Math.hypot(h.worldX - 55, h.worldY - 150), 0, 0.5, `miss at ${t}`); }
  const mid = boneAt(r.out, 'grab', 1.0, 'hand');
  near(Math.hypot(mid.worldX - 55, mid.worldY - 150), 0, 12, 'the hand stays near the target between the two times');
  ok(/miss 0/.test(r.report[1].text), r.report[1].text);
});
test('reach says so when the target is too far', () => {
  const r = run([{ op: 'reach', anim: 'attack', chain: ['arm_upper', 'arm_lower'], end: 'hand', time: 0.5, to: [400, 400] }]);
  ok(/OUT OF REACH/.test(r.report[0].text));
});
test('reach bend picks the elbow side', () => {
  const side = name => {
    const sk = new Playback(loadRig(path.join(dir, name)), { anim: 'attack', physics: 'none' }).seek(0.5);
    const a = sk.findBone('arm_upper'), b = sk.findBone('arm_lower'), h = sk.findBone('hand');
    return Math.sign((b.worldX - a.worldX) * (h.worldY - b.worldY) - (b.worldY - a.worldY) * (h.worldX - b.worldX));
  };
  run([{ op: 'reach', anim: 'attack', chain: ['arm_upper', 'arm_lower'], end: 'hand', time: 0.5, to: [50, 140], bend: '+' }], 'plus.json');
  run([{ op: 'reach', anim: 'attack', chain: ['arm_upper', 'arm_lower'], end: 'hand', time: 0.5, to: [50, 140], bend: '-' }], 'minus.json');
  ok(side('plus.json') === 1 && side('minus.json') === -1, `sides ${side('plus.json')} ${side('minus.json')}`);
});
test('turning an IK-driven bone is refused with advice; place moves the target', () => {
  throws(() => run([{ op: 'reach', anim: 'attack', chain: ['thigh', 'shin'], time: 0.2, to: [30, 30] }]), /driven by IK constraint "leg_ik"[\s\S]*"op": "place", "bone": "foot_target"/);
  const r = run([{ op: 'place', anim: 'attack', bone: 'foot_target', time: 0.4, to: [40, 20] }]);
  const f = boneAt(r.out, 'attack', 0.4, 'foot_target');
  near(f.worldX, 40, 0.01); near(f.worldY, 20, 0.01);
  const shin = boneAt(r.out, 'attack', 0.4, 'shin');
  near(shin.worldX + shin.a * 52, 40, 0.5, 'the leg follows its target');
});
test('aim points a bone at a point or to an angle', () => {
  const r = run([{ op: 'aim', anim: 'attack', bone: 'head', time: 0.3, to: [100, 160] }, { op: 'aim', anim: 'attack', bone: 'arm_lower', time: 0.5, angle: 45 }]);
  near(boneAt(r.out, 'attack', 0.3, 'head').getWorldRotationX(), 0, 0.05);
  near(boneAt(r.out, 'attack', 0.5, 'arm_lower').getWorldRotationX(), 45, 0.05);
});
test('retime scales a span and everything after it', () => {
  const r = run([{ op: 'retime', anim: 'attack', from: 0.2, to: 0.8, scale: 0.5 }]);
  near(r.animations.attack, 0.5, 1e-6);
  near(boneAt(r.out, 'attack', 0.25, 'arm_upper').rotation, boneAt(file, 'attack', 0.3, 'arm_upper').rotation, 0.01);
  const data = JSON.parse(fs.readFileSync(r.out)).animations.attack;
  near(data.events[0].time, 0.25, 1e-9); near(data.slots.fist.attachment[1].time, 0.4, 1e-9);
});
test('stagger delays a bone and wraps round a loop', () => {
  const r = run([{ op: 'stagger', anim: 'idle_loop', bones: ['arm_upper'], by: 0.3 }]);
  for (const t of [0, 0.4, 1.1, 1.9]) {
    const then = ((t - 0.3) % 2 + 2) % 2;
    near(boneAt(r.out, 'idle_loop', t, 'arm_upper').rotation, boneAt(file, 'idle_loop', then, 'arm_upper').rotation, 0.06, `t=${t}`);
  }
  near(r.animations.idle_loop, 2, 1e-6);
});
test('stagger on a clip that plays once keeps its ends', () => {
  const r = run([{ op: 'stagger', anim: 'attack', bones: ['arm_lower'], by: 0.1 }]);
  near(r.animations.attack, 0.8, 1e-6);
  const keys = JSON.parse(fs.readFileSync(r.out)).animations.attack.bones.arm_lower.rotate;
  ok((keys[0].time ?? 0) === 0 && Math.abs(keys[1].time - 0.4) < 1e-9 && Math.abs(keys[2].time - 0.8) < 1e-9, JSON.stringify(keys));
  throws(() => run([{ op: 'stagger', anim: 'attack', bones: ['arm_lower'], by: 0.6 }]), /no room/);
});
test('amplify scales motion about the first key', () => {
  const r = run([{ op: 'amplify', anim: 'idle_loop', bones: ['torso'], factor: 2 }]);
  near(boneAt(r.out, 'idle_loop', 1, 'torso').rotation, 90 + 12, 0.01); near(boneAt(r.out, 'idle_loop', 0.5, 'torso').rotation - 90, 2 * (boneAt(file, 'idle_loop', 0.5, 'torso').rotation - 90), 0.05);
});
test('copy_pose and copy_keys bring motion over from another clip', () => {
  const r = run([
    { op: 'new_anim', name: 'mix' },
    { op: 'copy_pose', anim: 'mix', time: 0, from_anim: 'attack', from_time: 0.3 },
    { op: 'copy_keys', anim: 'mix', from_anim: 'idle_loop', bones: ['torso'], from: 0, to: 1, at: 0.5 },
  ]);
  near(boneAt(r.out, 'mix', 0, 'arm_upper').rotation, -210, 0.01);
  near(boneAt(r.out, 'mix', 1.0, 'torso').rotation, boneAt(file, 'idle_loop', 0.5, 'torso').rotation, 0.05);
});
test('bake fits samples into keys', () => {
  const samples = Array.from({ length: 61 }, (_, i) => [i / 60, 20 * Math.sin(i / 60 * Math.PI * 2)]);
  const r = run([{ op: 'new_anim', name: 'sway' }, { op: 'bake', anim: 'sway', bone: 'torso', channel: 'rotate', samples, tolerance: 0.3 }]);
  ok(JSON.parse(fs.readFileSync(r.out)).animations.sway.bones.torso.rotate.length < 12);
  near(boneAt(r.out, 'sway', 0.25, 'torso').rotation, 110, 0.4);
});
test('loop_close makes a broken loop close, and check sees both states', () => {
  const broken = run([{ op: 'keys', anim: 'idle_loop', bone: 'torso', rotate: [[2, 9]] }], 'broken.json');
  ok(/loop seam/.test(check(loadRig(broken.out), { anim: 'idle_loop' }).text));
  const fixed = run([{ op: 'loop_close', anim: 'idle_loop' }], 'fixed.json', broken.out);
  ok(!/loop seam/.test(check(loadRig(fixed.out), { anim: 'idle_loop' }).text));
});
test('attachment, alpha, event, ik and draw order keys', () => {
  const r = run([
    { op: 'attachment', anim: 'idle_loop', slot: 'fist', keys: [[0.5, 'open'], [1.5, null]] },
    { op: 'alpha', anim: 'idle_loop', slot: 'body', keys: [[0, 1], [1, 0.25]] },
    { op: 'event', anim: 'idle_loop', time: 1, name: 'hit' },
    { op: 'ik', anim: 'idle_loop', constraint: 'leg_ik', keys: [[0, { mix: 1 }], [1, { mix: 0 }]] },
    { op: 'draw_order', anim: 'idle_loop', time: 0.5, move: ['leg'], above: 'arm', until: 1.5 },
  ]);
  const at = t => new Playback(loadRig(r.out), { anim: 'idle_loop', physics: 'none', loop: false }).seek(t);
  ok(at(0.7).findSlot('fist').getAttachment().name === 'open' && at(1.6).findSlot('fist').getAttachment() === null);
  near(at(1).findSlot('body').color.a, 0.25, 0.01);
  ok(at(0.7).drawOrder.map(s => s.data.name).join() === 'body,arm,leg,fist', at(0.7).drawOrder.map(s => s.data.name).join());
  ok(at(1.7).drawOrder.map(s => s.data.name).join() === 'leg,body,arm,fist');
  const c = at(0.5).ikConstraints[0];
  ok(c.bendDirection === -1, 'an IK key must not flip the bend direction');
  near(c.mix, 0.5, 0.01);
  throws(() => run([{ op: 'attachment', anim: 'idle_loop', slot: 'fist', keys: [[0, 'opne']] }]), /Did you mean: open/);
});
test('new bone, slot and drawing; existing draw-order keys still mean the same', () => {
  const base = run([{ op: 'draw_order', anim: 'attack', time: 0.2, move: ['fist'], behind: 'body' }], 'order.json');
  const r = run([
    { op: 'add_bone', name: 'hat', parent: 'head', at: [0, 190], length: 10 },
    { op: 'add_slot', name: 'hat', bone: 'hat', above: 'body' },
    { op: 'add_attachment', slot: 'hat', name: 'hat', width: 30, height: 12, show: true },
    { op: 'add_event', name: 'whoosh' }, { op: 'event', anim: 'attack', time: 0.1, name: 'whoosh' },
    { op: 'set_bone', bone: 'hand', length: 14 },
  ], 'hat.json', base.out);
  const sk = new Playback(loadRig(r.out), { anim: 'attack', physics: 'none' }).seek(0.4);
  near(sk.findBone('hat').worldY, 190, 0.01); near(sk.findBone('hat').worldX, 0, 0.01);
  ok(sk.drawOrder.map(s => s.data.name).join() === 'leg,fist,body,hat,arm', sk.drawOrder.map(s => s.data.name).join());
  ok(/hat/.test(diff(loadRig(file), loadRig(r.out)).text));
});
test('a failing operation writes nothing and names the problem', () => {
  const out = path.join(dir, 'never.json');
  throws(() => edit(file, [{ op: 'new_anim', name: 'x' }, { op: 'keys', anim: 'x', bone: 'hed', rotate: [[0, 1]] }], { out }), /Operation 2 \(keys\): Unknown bone "hed"\. Did you mean: head/);
  ok(!fs.existsSync(out));
  throws(() => edit(file, [{ op: 'fly' }], { out }), /unknown op "fly"/);
  throws(() => edit(file, [{ op: 'new_anim', name: 'x' }], {}), /Where to write/);
  ok(edit(file, [{ op: 'new_anim', name: 'x' }], { dry: true }).out === null);
});

// ---- checking and comparing
test('check finds planted trouble and stays quiet on a clean clip', () => {
  const bad = structuredClone(stick);
  bad.animations.attack.slots.fist.attachment.push({ time: 0.7, name: 'missing_hand' });
  bad.animations.attack.bones.arm_lower.rotate[1].value = 250;
  bad.animations.attack.bones.foot_target = { translate: [{}, { time: 0.4, x: 150, y: 0 }, { time: 0.8 }] };
  const f = path.join(dir, 'bad.json');
  fs.writeFileSync(f, JSON.stringify(bad));
  const text = check(loadRig(f), { anim: 'attack' }).text;
  ok(/missing drawing/.test(text) && /long turn/.test(text) && /out of reach/.test(text), text);
  ok(/nothing found/.test(check(loadRig(file), { anim: 'idle_loop' }).text));
  const only = check(loadRig(f), { anim: 'attack', baselineRig: loadRig(file) }).text;
  ok(/missing drawing/.test(only) && !/late first key/.test(only), only);
});
test('diff names the bones an edit changed and nothing else', () => {
  const r = run([{ op: 'offset', anim: 'attack', bone: 'head', rotate: [[0.1, 0], [0.4, 30], [0.7, 0]] }]);
  const d = diff(loadRig(file), loadRig(r.out)).data;
  ok(Object.keys(d.animations).join() === 'attack');
  ok(d.animations.attack.changedBones.map(b => b.bone).join() === 'head', JSON.stringify(d.animations.attack.changedBones));
  near(d.animations.attack.changedBones[0].maxTurn, 30, 1);
});

// ---- pictures
test('render writes single frames, strips and ghosts; parts writes a catalogue', () => {
  const rig = loadRig(file);
  const one = render(rig, { anim: 'attack', time: 0.3, out: path.join(dir, 'one.png'), bones: true, labels: ['hand'], grid: true, trail: ['hand'] });
  ok(fs.statSync(one.files[0]).size > 500 && one.view.pixelsPerUnit > 0 && one.trails[0].travelled > 10);
  const strip = render(rig, { anim: 'attack', frames: 6, out: path.join(dir, 'strip.png') });
  ok(strip.sheet.columns * strip.sheet.rows >= 6 && strip.times.length === 6);
  const ghosts = render(rig, { anim: 'attack', times: [0, 0.3, 0.6], onion: true, out: path.join(dir, 'ghosts.png') });
  ok(ghosts.files.length === 1 && !ghosts.sheet);
  ok(rig.missing.length === 5, 'pictures are missing and drawn as boxes');
  const p = parts(rig, { out: path.join(dir, 'parts.png') });
  ok(p.parts.length === 5 && p.parts.some(x => x.attachment === 'open' && !x.shownInSetup));
  const tried = render(rig, { time: 0, out: path.join(dir, 'try.png'), tweaks: [{ bone: 'arm_upper', field: 'rotation', value: 30, add: true }] });
  ok(fs.existsSync(tried.files[0]));
});

// ---- the command line and the MCP server
const cli = (...args) => spawnSync(process.execPath, [path.join(here, '..', 'cli.mjs'), ...args], { encoding: 'utf8', input: '' });
test('command line: help, text and JSON output, errors', () => {
  ok(/render/.test(cli().stdout) && /--trail/.test(cli('help', 'render').stdout));
  ok(/idle_loop/.test(cli('info', file).stdout));
  ok(JSON.parse(cli('pose', file, '--anim', 'attack', '--time', '0.3', '--bones', 'hand', '--json').stdout).poses[0].bones[0].name === 'hand');
  const bad = cli('pose', file, '--anim', 'atack');
  ok(bad.status === 1 && /Did you mean: attack/.test(bad.stderr) && !/at file:/.test(bad.stderr));
  ok(/Unknown option --bogus/.test(cli('info', file, '--bogus').stderr));
  const tried = cli('pose', file, '--bones', 'arm_upper', '--set', 'arm_upper.rotation+=30', '--json');
  near(JSON.parse(tried.stdout).poses[0].bones[0].local.rotation, -120, 0.01);
});
test('MCP server: lists tools and runs one', () => {
  const messages = [
    { jsonrpc: '2.0', id: 1, method: 'initialize', params: { protocolVersion: '2024-11-05', capabilities: {}, clientInfo: { name: 't', version: '0' } } },
    { jsonrpc: '2.0', method: 'notifications/initialized' },
    { jsonrpc: '2.0', id: 2, method: 'tools/list' },
    { jsonrpc: '2.0', id: 3, method: 'tools/call', params: { name: 'spine_render', arguments: { rig: file, anim: 'attack', time: 0.3, out: path.join(dir, 'mcp.png') } } },
    { jsonrpc: '2.0', id: 4, method: 'tools/call', params: { name: 'spine_pose', arguments: { rig: file, anim: 'atack' } } },
  ];
  const r = spawnSync(process.execPath, [path.join(here, '..', 'mcp.mjs')], { encoding: 'utf8', input: messages.map(m => JSON.stringify(m)).join('\n') + '\n' });
  const replies = r.stdout.trim().split('\n').map(l => JSON.parse(l));
  ok(replies.find(m => m.id === 1).result.serverInfo.name === 'spine-agent');
  const tools = replies.find(m => m.id === 2).result.tools;
  ok(tools.some(t => t.name === 'spine_edit') && tools.every(t => t.inputSchema.type === 'object'));
  const shot = replies.find(m => m.id === 3).result;
  ok(shot.content.some(c => c.type === 'image' && c.mimeType === 'image/png' && c.data.length > 100) && shot.content.some(c => c.type === 'text'));
  const bad = replies.find(m => m.id === 4).result;
  ok(bad.isError && /Did you mean: attack/.test(bad.content[0].text));
});

fs.rmSync(dir, { recursive: true, force: true });
console.log(`\n${passed} passed, ${failed} failed`);
process.exitCode = failed ? 1 : 0;
