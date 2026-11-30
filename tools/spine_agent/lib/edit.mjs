// Editing a Spine 4.2 JSON document with a list of operations. Every name is checked before anything changes,
// world-space goals are solved on the official runtime, and the result is loaded again before it is written.
import fs from 'node:fs';
import path from 'node:path';
import { buildRig, Fail, unknown, pngSize, readJson } from './load.mjs';
import { Playback, round } from './pose.mjs';
import { pick } from './look.mjs';
import * as solve from './solve.mjs';
import {
  BONE_CHANNELS, channelName, splitCombined, evaluate, insertKey, setKey, deleteKeys, addOffset, amplify, fit,
  timelines, remapTimes, animationDuration, T,
} from './curves.mjs';

const EPS = 1e-6;
const need = (op, ...fields) => { for (const f of fields) if (op[f] === undefined) throw new Fail(`"${op.op}" needs "${f}".`); };
const isNum = v => typeof v === 'number' && Number.isFinite(v);

class Editor {
  constructor(file, json, loadOptions) {
    this.file = file; this.json = json; this.loadOptions = loadOptions; this.built = null;
    json.animations ??= {};
  }
  get boneNames() { return this.json.bones.map(b => b.name); }
  get slotNames() { return (this.json.slots ?? []).map(s => s.name); }
  touch() { this.built = null; }
  rig() { return this.built ??= buildRig(this.file, this.json, { ...this.loadOptions, noImages: true }); }

  anim(name) {
    const a = this.json.animations[name];
    if (!a) throw unknown('animation', name, Object.keys(this.json.animations));
    return a;
  }
  bone(name) {
    if (!this.boneNames.includes(name)) throw unknown('bone', name, this.boneNames);
    return this.json.bones.find(b => b.name === name);
  }
  slot(name) {
    if (!this.slotNames.includes(name)) throw unknown('slot', name, this.slotNames);
    return this.json.slots.find(s => s.name === name);
  }
  bones(patterns) { return pick(patterns, this.boneNames, 'bone'); }

  /** The key list of one channel of one bone in one animation; created when `create`. */
  channel(animName, boneName, channel, create = true) {
    const animation = this.anim(animName);
    this.bone(boneName);
    const [timeline, def] = BONE_CHANNELS[channelName(channel)];
    const track = animation.bones?.[boneName];
    if (!track && !create) return { keys: null, def };
    const t = splitCombined((animation.bones ??= {})[boneName] ??= {});
    if (!t[timeline] && !create) return { keys: null, def };
    return { keys: t[timeline] ??= [], def };
  }
  /** A skeleton posed at a moment of an animation as the document stands now (physics off: repeatable). */
  skeletonAt(animName, time, physics = 'none') {
    this.anim(animName);
    return new Playback(this.rig(), { anim: animName, physics, loop: false }).seek(time);
  }
  tidy(animName) {
    const a = this.json.animations[animName];
    for (const group of ['bones', 'slots']) {
      for (const [target, track] of Object.entries(a[group] ?? {})) {
        for (const name of Object.keys(track)) if (!track[name].length) delete track[name];
        if (!Object.keys(track).length) delete a[group][target];
      }
      if (a[group] && !Object.keys(a[group]).length) delete a[group];
    }
  }
}

function tuples(list, what) {
  if (!Array.isArray(list) || !list.length) throw new Fail(`${what} must be a list of [time, value] or [time, value, ease].`);
  const out = list.map(item => {
    if (!Array.isArray(item) || !isNum(item[0]) || item[0] < 0) throw new Fail(`${what}: each key is [time >= 0, value, ease?]; got ${JSON.stringify(item)}`);
    return item;
  });
  return out.sort((a, b) => a[0] - b[0]);
}

function channelsIn(op) {
  const out = [];
  for (const key of Object.keys(op)) {
    if (['op', 'anim', 'bone', 'add', 'replace', 'ease', 'time', 'note'].includes(key)) continue;
    out.push([channelName(key), op[key]]);
  }
  if (!out.length) throw new Fail(`"${op.op}" names no channel. Channels: ${Object.keys(BONE_CHANNELS).join(', ')}`);
  return out;
}

/** Keep a rotation key close to what the channel does around it, so the bone never spins the long way round. */
function nearest(value, around) {
  return value + 360 * Math.round((around - value) / 360);
}

/** A goal given at several times owns the stretch between them: older keys in between would pull the bone away. */
function ownSpan(keys, times, def, keep) {
  if (keep || times.length < 2 || !keys.length) return;
  const first = Math.min(...times), last = Math.max(...times);
  insertKey(keys, first, def); insertKey(keys, last, def);
  for (let i = keys.length - 1; i >= 0; i--) if (T(keys[i]) > first + EPS && T(keys[i]) < last - EPS && !times.some(t => Math.abs(t - T(keys[i])) <= EPS)) keys.splice(i, 1);
}

// ------------------------------------------------------------------------------------------------ draw order
function decodeOrder(names, key) {
  const index = new Map(names.map((n, i) => [n, i]));
  const result = new Array(names.length).fill(null), unchanged = [];
  let next = 0;
  for (const item of key.offsets ?? []) {
    const i = index.get(item.slot);
    if (i === undefined) throw new Fail(`Draw-order key names unknown slot "${item.slot}".`);
    while (next < i) unchanged.push(next++);
    result[i + item.offset] = i;
    next = i + 1;
  }
  while (next < names.length) unchanged.push(next++);
  let u = 0;
  return result.map(i => names[i ?? unchanged[u++]]);
}
function encodeOrder(names, order, time) {
  const position = new Map(order.map((n, i) => [n, i]));
  const key = {};
  if (time) key.time = time;
  const offsets = names.map((n, i) => ({ slot: n, offset: position.get(n) - i })).filter(o => o.offset);
  if (offsets.length) key.offsets = offsets;
  return key;
}
function orderAt(names, keys, time) {
  let order = names.slice();
  for (const k of keys ?? []) if (T(k) <= time + EPS) order = decodeOrder(names, k);
  return order;
}

// ------------------------------------------------------------------------------------------------ operations
const OPS = {
  // ---- animations
  new_anim(ed, op) {
    need(op, 'name');
    const all = ed.json.animations;
    if (all[op.name] && !op.replace) throw new Fail(`Animation "${op.name}" already exists (add "replace": true to overwrite it).`);
    all[op.name] = op.copy ? structuredClone(ed.anim(op.copy)) : {};
    return op.copy ? `new animation "${op.name}" copied from "${op.copy}"` : `new empty animation "${op.name}"`;
  },
  delete_anim(ed, op) { need(op, 'anim'); ed.anim(op.anim); delete ed.json.animations[op.anim]; return `deleted animation "${op.anim}"`; },
  rename_anim(ed, op) {
    need(op, 'anim', 'to');
    const a = ed.anim(op.anim);
    if (ed.json.animations[op.to]) throw new Fail(`Animation "${op.to}" already exists.`);
    ed.json.animations = Object.fromEntries(Object.entries(ed.json.animations).map(([k, v]) => [k === op.anim ? op.to : k, k === op.anim ? a : v]));
    return `renamed "${op.anim}" to "${op.to}"`;
  },

  // ---- keys on bones
  keys(ed, op) {
    need(op, 'anim', 'bone');
    const done = [];
    for (const [channel, list] of channelsIn(op)) {
      const { keys, def } = ed.channel(op.anim, op.bone, channel);
      const items = tuples(list, `${op.bone}.${channel}`);
      const values = items.map(([t, v]) => {
        if (!isNum(v)) throw new Fail(`${op.bone}.${channel}: value at ${t} is not a number.`);
        return op.add ? evaluate(keys, t, def) + v : v;
      });
      if (op.replace === 'all') keys.length = 0;
      else if (op.replace === 'range' || op.replace === true) {
        const first = items[0][0], last = items.at(-1)[0];
        if (keys.length) { insertKey(keys, first, def); insertKey(keys, last, def); }
        for (let i = keys.length - 1; i >= 0; i--) if (T(keys[i]) > first + EPS && T(keys[i]) < last - EPS) keys.splice(i, 1);
        const at = keys.findIndex(k => Math.abs(T(k) - first) <= EPS);
        if (at >= 0 && Array.isArray(keys[at].curve)) delete keys[at].curve;
      }
      items.forEach(([t, , ease], i) => setKey(keys, t, values[i], def, ease ?? op.ease ?? 'auto'));
      done.push(`${channel} ${items.length}`);
    }
    ed.tidy(op.anim);
    return `${op.anim}: ${op.bone} keyed (${done.join(', ')})`;
  },
  pose(ed, op) {
    need(op, 'anim', 'time', 'bones');
    let count = 0;
    for (const [bone, values] of Object.entries(op.bones)) {
      for (const [name, value] of Object.entries(values)) {
        if (!isNum(value)) throw new Fail(`pose: ${bone}.${name} is not a number.`);
        const { keys, def } = ed.channel(op.anim, bone, name);
        setKey(keys, op.time, op.add ? evaluate(keys, op.time, def) + value : value, def, op.ease ?? 'auto');
        count++;
      }
    }
    return `${op.anim}: pose at ${op.time} s, ${count} values on ${Object.keys(op.bones).length} bones`;
  },
  offset(ed, op) {
    need(op, 'anim', 'bone');
    const done = [];
    for (const [channel, list] of channelsIn(op)) {
      const { keys, def } = ed.channel(op.anim, op.bone, channel);
      const env = tuples(list, `${op.bone}.${channel}`);
      if (env.length < 2) throw new Fail('offset: an envelope needs at least two keys, e.g. [[0.2, 0], [0.4, 15], [0.7, 0]].');
      addOffset(keys, env, def);
      done.push(channel);
    }
    ed.tidy(op.anim);
    return `${op.anim}: offset layered on ${op.bone} (${done.join(', ')})`;
  },
  amplify(ed, op) {
    need(op, 'anim', 'bones', 'factor');
    const channels = (op.channels ?? ['rotate', 'x', 'y']).map(channelName);
    let count = 0;
    for (const bone of ed.bones(op.bones)) {
      for (const channel of channels) {
        const { keys, def } = ed.channel(op.anim, bone, channel, false);
        if (!keys?.length) continue;
        const inside = keys.filter(k => T(k) >= (op.from ?? -Infinity) - EPS && T(k) <= (op.to ?? Infinity) + EPS);
        if (!inside.length) continue;
        const about = isNum(op.about) ? op.about : op.about === 'setup' ? def
          : op.about === 'mean' ? inside.reduce((s, k) => s + (k.value ?? def), 0) / inside.length : (inside[0].value ?? def);
        amplify(keys, op.factor, about, def, op.from, op.to);
        count++;
      }
    }
    ed.tidy(op.anim);
    return `${op.anim}: ${count} channels scaled by ${op.factor} about ${op.about ?? 'first'} key value`;
  },
  bake(ed, op) {
    need(op, 'anim', 'bone', 'channel', 'samples');
    const { keys, def } = ed.channel(op.anim, op.bone, op.channel);
    const samples = tuples(op.samples, 'samples').map(([t, v]) => [t, v]);
    const fitted = fit(samples, op.tolerance ?? 0.5, def);
    const first = samples[0][0], last = samples.at(-1)[0];
    if (keys.length) { insertKey(keys, first, def); insertKey(keys, last, def); }
    const before = keys.filter(k => T(k) < first - EPS), after = keys.filter(k => T(k) > last + EPS);
    keys.length = 0;
    keys.push(...before, ...fitted, ...after);
    return `${op.anim}: ${op.bone}.${channelName(op.channel)} baked from ${samples.length} samples into ${fitted.length} keys`;
  },
  delete_keys(ed, op) {
    need(op, 'anim');
    const a = ed.anim(op.anim);
    let removed = 0;
    const channels = op.channels?.map(channelName);
    if (op.slots) {
      for (const slot of pick(op.slots, ed.slotNames, 'slot')) for (const name of Object.keys(a.slots?.[slot] ?? {})) removed += deleteKeys(a.slots[slot][name], op.from, op.to);
    }
    if (op.bones || !op.slots) {
      for (const bone of ed.bones(op.bones ?? 'all')) {
        if (!a.bones?.[bone]) continue;
        const track = splitCombined(a.bones[bone]);
        for (const name of Object.keys(track)) {
          if (channels && !channels.some(c => BONE_CHANNELS[c][0] === name)) continue;
          removed += deleteKeys(track[name], op.from, op.to);
        }
      }
    }
    ed.tidy(op.anim);
    return `${op.anim}: ${removed} keys deleted`;
  },
  copy_pose(ed, op) {
    need(op, 'anim', 'time', 'from_anim');
    const source = ed.anim(op.from_anim), at = op.from_time ?? 0;
    const names = op.bones ? ed.bones(op.bones) : Object.keys(source.bones ?? {});
    let count = 0;
    for (const bone of names) {
      const track = splitCombined(structuredClone(source.bones?.[bone] ?? {}));
      for (const [channel, [timeline, def]] of Object.entries(BONE_CHANNELS)) {
        const target = ed.channel(op.anim, bone, channel, false);
        if (!track[timeline] && !target.keys) continue;
        const value = evaluate(track[timeline], at, def);
        const { keys } = ed.channel(op.anim, bone, channel);
        setKey(keys, op.time, channel === 'rotate' && keys.length ? nearest(value, evaluate(keys, op.time, def)) : value, def, op.ease ?? 'auto');
        count++;
      }
    }
    ed.tidy(op.anim);
    return `${op.anim}: pose of "${op.from_anim}" at ${at} s copied to ${op.time} s (${count} values, ${names.length} bones)`;
  },
  copy_keys(ed, op) {
    need(op, 'anim', 'from_anim', 'bones');
    const source = ed.anim(op.from_anim);
    const from = op.from ?? 0, to = op.to ?? animationDuration(source), at = op.at ?? from;
    let count = 0;
    for (const bone of ed.bones(op.bones)) {
      const track = splitCombined(structuredClone(source.bones?.[bone] ?? {}));
      for (const [channel, [timeline, def]] of Object.entries(BONE_CHANNELS)) {
        if (!track[timeline]?.length) continue;
        const src = track[timeline];
        insertKey(src, from, def); insertKey(src, to, def);
        const piece = src.filter(k => T(k) >= from - EPS && T(k) <= to + EPS);
        delete piece.at(-1).curve;
        remapTimes(piece, t => t + at - from);
        const { keys } = ed.channel(op.anim, bone, channel);
        if (keys.length) { insertKey(keys, at, def); insertKey(keys, at + to - from, def); }
        for (let i = keys.length - 1; i >= 0; i--) if (T(keys[i]) >= at - EPS && T(keys[i]) <= at + to - from + EPS) keys.splice(i, 1);
        let before = keys.filter(k => T(k) < at);
        if (before.length && Array.isArray(before.at(-1).curve)) delete before.at(-1).curve;
        keys.push(...piece);
        keys.sort((a, b) => T(a) - T(b));
        count++;
      }
    }
    ed.tidy(op.anim);
    return `${op.anim}: ${count} channels copied from "${op.from_anim}" ${from}..${to} s to ${at} s`;
  },

  // ---- timing
  retime(ed, op) {
    need(op, 'anim');
    const a = ed.anim(op.anim), total = animationDuration(a);
    const from = op.from ?? 0, to = op.to ?? total;
    if (!(to > from)) throw new Fail('retime: "to" must be after "from".');
    const scale = op.scale ?? (op.duration !== undefined ? op.duration / (to - from) : undefined);
    if (!isNum(scale) || scale <= 0) throw new Fail('retime needs "scale" (e.g. 0.8 = faster) or "duration" (new length of the span, seconds).');
    const map = t => t <= from ? t : t >= to ? t + (to - from) * (scale - 1) : from + (t - from) * scale;
    for (const t of timelines(a)) remapTimes(t.keys, map);
    return `${op.anim}: ${from}..${to} s now takes ${round((to - from) * scale, 4)} s; clip is ${round(animationDuration(a), 4)} s`;
  },
  stagger(ed, op) {
    need(op, 'anim', 'bones', 'by');
    const a = ed.anim(op.anim), total = animationDuration(a);
    const wrapAround = op.wrap ?? /loop$/i.test(op.anim);
    const channels = (op.channels ?? Object.keys(BONE_CHANNELS)).map(channelName);
    const names = Array.isArray(op.bones) && op.bones.every(n => !n.includes('*')) ? op.bones.map(n => (ed.bone(n), n)) : ed.bones(op.bones);
    let count = 0;
    names.forEach((bone, i) => {
      const delay = op.each === false ? op.by : op.by * (i + (op.first ? 0 : 1));
      if (!delay) return;
      for (const channel of channels) {
        const { keys, def } = ed.channel(op.anim, bone, channel, false);
        if (!keys?.length) continue;
        if (!wrapAround) {
          // a clip that plays once keeps its first and last key where they are; the keys between them come later
          if (keys.length < 3) continue;
          const first = T(keys[0]), last = T(keys.at(-1)), a = T(keys[1]), b = T(keys.at(-2));
          if (b + delay >= last - EPS || a + delay <= first + EPS) throw new Fail(`stagger: ${bone}.${channel} has no room for a delay of ${delay} s between its first and last key.`);
          remapTimes(keys, t => t <= first || t >= last ? t
            : t <= a ? first + (t - first) * (a + delay - first) / (a - first)
            : t >= b ? last - (last - t) * (last - b - delay) / (last - b) : t + delay);
        } else {
          const s = ((delay % total) + total) % total;
          if (s < EPS) continue;
          insertKey(keys, 0, def); insertKey(keys, total, def);
          const cut = total - s;
          insertKey(keys, cut, def);
          const tail = structuredClone(keys.filter(k => T(k) >= cut - EPS)), head = structuredClone(keys.filter(k => T(k) <= cut + EPS));
          remapTimes(tail, t => Math.max(0, t - cut)); remapTimes(head, t => t + s);
          tail.pop();                                           // the old end of the loop is the old start, which follows
          delete head.at(-1).curve;
          keys.length = 0;
          keys.push(...tail, ...head);
        }
        count++;
      }
    });
    ed.tidy(op.anim);
    return `${op.anim}: ${count} channels on ${names.length} bones delayed by ${op.by} s${op.each === false ? '' : ' each, down the list'}${wrapAround ? ' (wrapped round the loop)' : ''}`;
  },
  loop_close(ed, op) {
    need(op, 'anim');
    const a = ed.anim(op.anim), total = op.duration ?? animationDuration(a);
    let count = 0;
    for (const bone of Object.keys(a.bones ?? {})) {
      const track = splitCombined(a.bones[bone]);
      for (const [channel, [timeline, def]] of Object.entries(BONE_CHANNELS)) {
        const keys = track[timeline];
        if (!keys?.length) continue;
        const start = evaluate(keys, 0, def);
        if (Math.abs(evaluate(keys, total, def) - start) < 1e-4 && Math.abs(T(keys.at(-1)) - total) < EPS) continue;
        setKey(keys, 0, start, def);
        setKey(keys, total, start, def, op.ease ?? 'ease');
        count++;
      }
    }
    return `${op.anim}: ${count} bone channels now end at ${round(total, 4)} s on the value they start with`;
  },

  // ---- world-space goals
  reach(ed, op) {
    need(op, 'anim', 'chain', 'to');
    const times = op.times ?? [op.time ?? (() => { throw new Fail('"reach" needs "time" or "times".'); })()];
    const end = op.end ?? op.chain.at(-1), point = op.point ?? (op.end ? 'origin' : 'tip');
    let previous = null;
    const solved = times.map(time => {
      const skeleton = ed.skeletonAt(op.anim, time, op.physics);
      // start each moment from the answer for the one before, so the limb keeps bending the same way
      previous = { time, ...solve.reach(skeleton, { chain: op.chain, end, point, target: op.to, bend: op.bend, tolerance: op.tolerance, start: previous?.rotations }) };
      return previous;
    });
    for (const bone of op.chain) { const { keys, def } = ed.channel(op.anim, bone, 'rotate'); ownSpan(keys, times, def, op.keep_between); }
    const written = {};
    for (const s of solved) for (const [bone, rotation] of Object.entries(s.rotations)) {
      const { keys, def } = ed.channel(op.anim, bone, 'rotate');
      // no long way round: stay close to the key this operation wrote just before, else to what the channel does here
      const value = nearest(rotation - (ed.bone(bone).rotation ?? 0), written[bone] ?? evaluate(keys, s.time, def));
      setKey(keys, s.time, written[bone] = value, def, op.ease ?? 'auto');
    }
    const worst = Math.max(...solved.map(s => s.error));
    return {
      text: `${op.anim}: ${end} ${point} reaches (${solved.map(s => s.target.map(v => round(v, 1)).join(', ')).join(' | ')}) at ${times.join(', ')} s by turning ${op.chain.join(', ')}; miss ${round(worst, 2)} units`
        + (worst > 1 ? ' - OUT OF REACH: the limb is straight and still short; move the body, lengthen the chain, or pick a nearer target' : ''),
      solved: solved.map(s => ({ time: s.time, target: s.target.map(v => round(v)), miss: round(s.error, 3), localRotation: Object.fromEntries(Object.entries(s.rotations).map(([k, v]) => [k, round(v)])) })),
    };
  },
  aim(ed, op) {
    need(op, 'anim', 'bone');
    if (op.to === undefined && op.angle === undefined) throw new Fail('"aim" needs "to" (a point to face) or "angle" (world direction, degrees).');
    const times = op.times ?? [op.time ?? (() => { throw new Fail('"aim" needs "time" or "times".'); })()];
    const solved = times.map(time => ({ time, ...solve.aim(ed.skeletonAt(op.anim, time, op.physics), { bone: op.bone, target: op.to, angle: op.angle }) }));
    const { keys, def } = ed.channel(op.anim, op.bone, 'rotate');
    ownSpan(keys, times, def, op.keep_between);
    let last;
    for (const s of solved) setKey(keys, s.time, last = nearest(s.rotations[op.bone] - (ed.bone(op.bone).rotation ?? 0), last ?? evaluate(keys, s.time, def)), def, op.ease ?? 'auto');
    return `${op.anim}: ${op.bone} faces ${solved.map(s => round(s.worldRotation, 1) + ' deg').join(' | ')} (world) at ${times.join(', ')} s`;
  },
  place(ed, op) {
    need(op, 'anim', 'bone', 'to');
    const times = op.times ?? [op.time ?? (() => { throw new Fail('"place" needs "time" or "times".'); })()];
    const data = ed.bone(op.bone);
    const solved = times.map(time => ({ time, ...solve.place(ed.skeletonAt(op.anim, time, op.physics), { bone: op.bone, target: op.to }) }));
    for (const channel of ['x', 'y']) { const { keys, def } = ed.channel(op.anim, op.bone, channel); ownSpan(keys, times, def, op.keep_between); }
    for (const s of solved) {
      const [x, y] = s.position[op.bone];
      for (const [channel, value] of [['x', x - (data.x ?? 0)], ['y', y - (data.y ?? 0)]]) {
        const { keys, def } = ed.channel(op.anim, op.bone, channel);
        setKey(keys, s.time, value, def, op.ease ?? 'auto');
      }
    }
    const worst = Math.max(...solved.map(s => s.error));
    return `${op.anim}: ${op.bone} placed at (${solved.map(s => s.target.map(v => round(v, 1)).join(', ')).join(' | ')}) at ${times.join(', ')} s; miss ${round(worst, 2)} units`
      + (worst > 1 ? ' - a constraint is holding this bone; place the bone that drives it instead' : '');
  },

  // ---- slots, draw order, events, constraints
  attachment(ed, op) {
    need(op, 'anim', 'slot', 'keys');
    ed.slot(op.slot);
    const known = new Set();
    for (const skin of ed.json.skins ?? []) for (const name of Object.keys(skin.attachments?.[op.slot] ?? {})) known.add(name);
    const a = ed.anim(op.anim);
    const list = ((a.slots ??= {})[op.slot] ??= {}).attachment ??= [];
    for (const [time, name] of tuples(op.keys, 'attachment keys')) {
      if (name !== null && !known.has(name)) throw unknown(`drawing of slot "${op.slot}"`, name, [...known]);
      const at = list.findIndex(k => Math.abs(T(k) - time) <= EPS);
      const key = { ...(time ? { time } : {}), name };
      if (at >= 0) list[at] = key; else list.push(key);
    }
    list.sort((x, y) => T(x) - T(y));
    return `${op.anim}: slot ${op.slot} shows ${op.keys.map(([t, n]) => `${n ?? 'nothing'}@${t}`).join(', ')}`;
  },
  alpha(ed, op) {
    need(op, 'anim', 'slot', 'keys');
    ed.slot(op.slot);
    const track = ((ed.anim(op.anim).slots ??= {})[op.slot] ??= {});
    if (track.rgba || track.rgba2) throw new Fail(`Slot "${op.slot}" already has a colour timeline in "${op.anim}"; alpha keys cannot be added next to it.`);
    const keys = track.alpha ??= [];
    tuples(op.keys, 'alpha keys').forEach(([t, v, ease], i) => setKey(keys, t, v, 1, ease === undefined && i > 0 ? 'ease' : ease));
    return `${op.anim}: slot ${op.slot} alpha keyed (${op.keys.length})`;
  },
  draw_order(ed, op) {
    need(op, 'anim', 'time', 'move');
    const side = op.above !== undefined ? 'above' : op.behind !== undefined ? 'behind' : null;
    if (!side) throw new Fail('"draw_order" needs "above": slot or "behind": slot.');
    const reference = op[side], names = ed.slotNames;
    const moving = pick(op.move, names, 'slot');
    ed.slot(reference);
    if (moving.includes(reference)) throw new Fail('The reference slot cannot be one of the moved slots.');
    const a = ed.anim(op.anim);
    const keys = a.drawOrder ??= [];
    const decoded = keys.map(k => [T(k), decodeOrder(names, k)]);
    const until = op.until ?? Infinity;
    const move = order => {
      const rest = order.filter(n => !moving.includes(n)), chosen = order.filter(n => moving.includes(n));
      const i = rest.indexOf(reference) + (side === 'above' ? 1 : 0);
      return [...rest.slice(0, i), ...chosen, ...rest.slice(i)];
    };
    const result = new Map(decoded.map(([t, order]) => [t, t >= op.time - EPS && t < until - EPS ? move(order) : order]));
    if (![...result.keys()].some(t => Math.abs(t - op.time) <= EPS)) result.set(op.time, move(orderAt(names, keys, op.time)));
    if (until !== Infinity && ![...result.keys()].some(t => Math.abs(t - until) <= EPS)) result.set(until, orderAt(names, keys, until));
    a.drawOrder = [...result.entries()].sort((x, y) => x[0] - y[0]).map(([t, order]) => encodeOrder(names, order, t));
    return `${op.anim}: ${moving.join(', ')} drawn ${side} ${reference} from ${op.time} s${until === Infinity ? '' : ` until ${until} s`}`;
  },
  event(ed, op) {
    need(op, 'anim', 'time', 'name');
    const events = ed.json.events ??= {};
    if (!events[op.name]) {
      if (!op.create) throw unknown('event', op.name, Object.keys(events));
      events[op.name] = {};
    }
    const key = { ...(op.time ? { time: op.time } : {}), name: op.name };
    for (const f of ['int', 'float', 'string', 'volume', 'balance']) if (op[f] !== undefined) key[f] = op[f];
    const list = ed.anim(op.anim).events ??= [];
    list.push(key);
    list.sort((x, y) => T(x) - T(y));
    return `${op.anim}: event ${op.name} at ${op.time} s`;
  },
  ik(ed, op) {
    need(op, 'anim', 'constraint', 'keys');
    const c = (ed.json.ik ?? []).find(k => k.name === op.constraint);
    if (!c) throw unknown('IK constraint', op.constraint, (ed.json.ik ?? []).map(k => k.name));
    const list = (ed.anim(op.anim).ik ??= {})[op.constraint] ??= [];
    const defaults = { mix: c.mix ?? 1, softness: c.softness ?? 0, bendPositive: c.bendPositive ?? true, compress: c.compress ?? false, stretch: c.stretch ?? false };
    for (const [time, values] of tuples(op.keys, 'ik keys')) {
      // a key that leaves a field out means "the JSON default", not "unchanged": write every field
      const earlier = [...list].reverse().find(k => T(k) <= time + EPS);
      const state = earlier ? { mix: earlier.mix ?? 1, softness: earlier.softness ?? 0, bendPositive: earlier.bendPositive ?? true, compress: earlier.compress ?? false, stretch: earlier.stretch ?? false } : defaults;
      const key = { ...(time ? { time } : {}), ...state, ...values };
      const at = list.findIndex(k => Math.abs(T(k) - time) <= EPS);
      if (at >= 0) list[at] = key; else list.push(key);
    }
    list.sort((x, y) => T(x) - T(y));
    return `${op.anim}: IK ${op.constraint} keyed (${op.keys.length})`;
  },
  physics_reset(ed, op) {
    need(op, 'anim', 'times');
    if (op.constraint && !(ed.json.physics ?? []).some(p => p.name === op.constraint)) throw unknown('physics constraint', op.constraint, (ed.json.physics ?? []).map(p => p.name));
    const track = (ed.anim(op.anim).physics ??= {})[op.constraint ?? ''] ??= {};
    track.reset = [...new Set([...(track.reset ?? []).map(T), ...op.times])].sort((x, y) => x - y).map(t => (t ? { time: t } : {}));
    return `${op.anim}: physics reset at ${op.times.join(', ')} s`;
  },

  // ---- the rig itself (setup pose)
  set_bone(ed, op) {
    need(op, 'bone');
    const b = ed.bone(op.bone);
    const changed = [];
    for (const f of ['x', 'y', 'rotation', 'length', 'scaleX', 'scaleY', 'shearX', 'shearY', 'inherit', 'color']) {
      if (op[f] !== undefined) { b[f] = op[f]; changed.push(f); }
    }
    if (!changed.length) throw new Fail('"set_bone" changes nothing: give x, y, rotation, length, scaleX, scaleY, ...');
    return `setup: bone ${op.bone} ${changed.map(f => `${f}=${b[f]}`).join(' ')}`;
  },
  add_bone(ed, op) {
    need(op, 'name', 'parent');
    if (ed.boneNames.includes(op.name)) throw new Fail(`Bone "${op.name}" already exists.`);
    ed.bone(op.parent);
    const bone = { name: op.name, parent: op.parent };
    for (const f of ['length', 'x', 'y', 'rotation', 'scaleX', 'scaleY', 'shearX', 'shearY', 'inherit', 'color']) if (op[f] !== undefined) bone[f] = op[f];
    if (op.at) {
      // a world position in the setup pose, turned into the parent's space
      const rig = ed.rig(), skeleton = new Playback(rig, { physics: 'none' }).seek(0), p = skeleton.findBone(op.parent);
      const det = p.a * p.d - p.b * p.c, dx = op.at[0] - p.worldX, dy = op.at[1] - p.worldY;
      bone.x = round((p.d * dx - p.b * dy) / det, 3); bone.y = round((p.a * dy - p.c * dx) / det, 3);
    }
    ed.json.bones.push(bone);
    return `setup: new bone ${op.name} under ${op.parent}${op.at ? ` at world (${op.at.join(', ')})` : ''}`;
  },
  add_slot(ed, op) {
    need(op, 'name', 'bone');
    if (ed.slotNames.includes(op.name)) throw new Fail(`Slot "${op.name}" already exists.`);
    ed.bone(op.bone);
    const names = ed.slotNames, reference = op.above ?? op.behind;
    if (reference !== undefined) ed.slot(reference);
    const index = reference === undefined ? names.length : names.indexOf(reference) + (op.above !== undefined ? 1 : 0);
    // draw-order keys store positions as numbers: read them with the old slot list, write them with the new one
    const orders = Object.values(ed.json.animations).filter(a => a.drawOrder).map(a => [a, a.drawOrder.map(k => [T(k), decodeOrder(names, k)])]);
    const slot = { name: op.name, bone: op.bone };
    for (const f of ['attachment', 'color', 'dark', 'blend']) if (op[f] !== undefined) slot[f] = op[f];
    (ed.json.slots ??= []).splice(index, 0, slot);
    const now = ed.slotNames;
    for (const [a, list] of orders) {
      a.drawOrder = list.map(([t, order]) => {
        const at = reference === undefined ? order.length : order.indexOf(reference) + (op.above !== undefined ? 1 : 0);
        return encodeOrder(now, [...order.slice(0, at), op.name, ...order.slice(at)], t);
      });
    }
    return `setup: new slot ${op.name} on bone ${op.bone}, ${reference === undefined ? 'in front of everything' : `${op.above !== undefined ? 'above' : 'behind'} ${reference}`}`;
  },
  add_attachment(ed, op) {
    need(op, 'slot', 'name');
    ed.slot(op.slot);
    const skins = ed.json.skins ??= [];
    let skin = skins.find(s => s.name === (op.skin ?? 'default'));
    if (!skin) skins.push(skin = { name: op.skin ?? 'default' });
    const att = {};
    if (op.path && op.path !== op.name) att.path = op.path;
    for (const f of ['x', 'y', 'rotation', 'scaleX', 'scaleY', 'width', 'height', 'color']) if (op[f] !== undefined) att[f] = op[f];
    let note = '';
    if (op.image) {
      const image = path.resolve(op.image);
      if (!fs.existsSync(image)) throw new Fail(`Image not found: ${image}`);
      const size = pngSize(image);
      att.width ??= size.width; att.height ??= size.height;
      const imagesDir = ed.json.skeleton?.images ? path.resolve(path.dirname(ed.file), ed.json.skeleton.images) : path.join(path.dirname(ed.file), 'images');
      const dest = path.join(imagesDir, (op.path ?? op.name) + '.png');
      if (path.resolve(dest) !== image) { fs.mkdirSync(path.dirname(dest), { recursive: true }); fs.copyFileSync(image, dest); note = `; picture copied to ${dest}`; }
    } else if (att.width === undefined || att.height === undefined) throw new Fail('"add_attachment" needs "image" (a PNG to take the size from) or "width" and "height".');
    ((skin.attachments ??= {})[op.slot] ??= {})[op.name] = att;
    if (op.show) ed.slot(op.slot).attachment = op.name;
    return `setup: slot ${op.slot} has a new drawing "${op.name}" (${att.width}x${att.height})${op.show ? ', shown in the setup pose' : ''}${note}`;
  },
  set_slot(ed, op) {
    need(op, 'slot');
    const s = ed.slot(op.slot);
    for (const f of ['attachment', 'color', 'dark', 'blend']) if (op[f] !== undefined) { if (op[f] === null) delete s[f]; else s[f] = op[f]; }
    return `setup: slot ${op.slot} updated`;
  },
  add_ik(ed, op) {
    need(op, 'name', 'bones', 'target');
    const list = ed.json.ik ??= [];
    if (list.some(c => c.name === op.name)) throw new Fail(`IK constraint "${op.name}" already exists.`);
    if (!Array.isArray(op.bones) || op.bones.length < 1 || op.bones.length > 2) throw new Fail('An IK constraint drives one or two bones (parent first).');
    op.bones.forEach(b => ed.bone(b)); ed.bone(op.target);
    const order = Math.max(-1, ...['ik', 'transform', 'path', 'physics'].flatMap(g => (ed.json[g] ?? []).map(c => c.order ?? 0))) + 1;
    const c = { name: op.name, order, bones: op.bones, target: op.target };
    for (const f of ['mix', 'softness', 'bendPositive', 'compress', 'stretch', 'uniform']) if (op[f] !== undefined) c[f] = op[f];
    list.push(c);
    return `setup: new IK constraint ${op.name}: ${op.bones.join(' -> ')} reach for ${op.target}`;
  },
  add_physics(ed, op) {
    need(op, 'name', 'bone');
    const list = ed.json.physics ??= [];
    if (list.some(c => c.name === op.name)) throw new Fail(`Physics constraint "${op.name}" already exists.`);
    ed.bone(op.bone);
    const order = Math.max(-1, ...['ik', 'transform', 'path', 'physics'].flatMap(g => (ed.json[g] ?? []).map(c => c.order ?? 0))) + 1;
    const c = { name: op.name, order, bone: op.bone };
    for (const f of ['x', 'y', 'rotate', 'scaleX', 'shearX', 'limit', 'fps', 'inertia', 'strength', 'damping', 'mass', 'wind', 'gravity', 'mix']) if (op[f] !== undefined) c[f] = op[f];
    if (!['x', 'y', 'rotate', 'scaleX', 'shearX'].some(f => c[f])) throw new Fail('"add_physics" needs at least one of rotate, x, y, scaleX, shearX (0..1: how much physics moves that value).');
    list.push(c);
    return `setup: new physics constraint ${op.name} on bone ${op.bone}`;
  },
  add_event(ed, op) {
    need(op, 'name');
    const e = (ed.json.events ??= {})[op.name] ??= {};
    for (const f of ['int', 'float', 'string', 'audio', 'volume', 'balance']) if (op[f] !== undefined) e[f] = op[f];
    return `setup: event ${op.name}`;
  },
};

export const OP_NAMES = Object.keys(OPS);

/**
 * Apply operations to a JSON rig. options: out, inPlace, dry, atlas, images.
 * Nothing is written when any operation fails. Returns { out, report: [...], animations: {name: duration} }.
 */
export function edit(file, ops, options = {}) {
  file = path.resolve(file);
  if (path.extname(file).toLowerCase() !== '.json') throw new Fail(`Editing works on Spine JSON. Convert first: spine-agent editor convert "${file}" rig.json`);
  if (!Array.isArray(ops)) ops = ops?.ops;
  if (!Array.isArray(ops) || !ops.length) throw new Fail('The operations must be a JSON list like [{"op": "keys", ...}] (or {"ops": [...]}).');
  const json = readJson(file);
  const ed = new Editor(file, json, options);
  ed.rig();                                                     // the source must load before anything is tried
  const report = [];
  ops.forEach((op, i) => {
    if (!op || typeof op !== 'object' || !OPS[op.op]) throw new Fail(`Operation ${i + 1}: unknown op ${JSON.stringify(op?.op)}. Ops: ${OP_NAMES.join(', ')}`);
    try {
      const result = OPS[op.op](ed, op);
      ed.touch();
      report.push(typeof result === 'string' ? { op: op.op, text: result } : { op: op.op, ...result });
    } catch (error) {
      if (error instanceof Fail) throw new Fail(`Operation ${i + 1} (${op.op}): ${error.message}\nNothing was written.`);
      throw error;
    }
  });
  let rig;
  try { rig = ed.rig(); } catch (error) { throw new Fail(`The edited rig does not load: ${error.message}\nNothing was written.`); }
  const result = { report, animations: Object.fromEntries(rig.data.animations.map(a => [a.name, round(a.duration, 4)])) };
  if (options.dry) return { ...result, out: null };
  const out = options.inPlace ? file : options.out ? path.resolve(options.out) : null;
  if (!out) throw new Fail('Where to write? Give -o new.json (or --in-place to overwrite the source, --dry to only check).');
  if (out === file && !options.inPlace) throw new Fail('The output is the source file. Use --in-place if that is intended.');
  const meta = json.skeleton ??= {};
  delete meta.hash;
  if (out !== file) for (const f of ['images', 'audio']) {
    if (meta[f]) meta[f] = path.relative(path.dirname(out), path.resolve(path.dirname(file), meta[f])).replace(/\\/g, '/') + '/';
  }
  fs.mkdirSync(path.dirname(out), { recursive: true });
  const temp = out + '.tmp-' + process.pid;
  fs.writeFileSync(temp, JSON.stringify(json));
  fs.renameSync(temp, out);
  return { ...result, out };
}
