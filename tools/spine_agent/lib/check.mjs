// Looking for trouble an agent cannot see by reading keys: jumps at the loop seam, limbs that cannot reach,
// drawings that do not exist, long-way-round turns, single-frame pops, everything moving in step.
// And comparing two rigs: what moved, by how much, when.
import { spine, Fail, unknown } from './load.mjs';
import { Playback, round } from './pose.mjs';
import { describeTimeline } from './inspect.mjs';

function snapshot(skeleton) {
  return skeleton.bones.map(b => [b.worldX, b.worldY, b.getWorldRotationX(), b.active]);
}
const angle = d => Math.abs(d - 360 * Math.round(d / 360));

function rigSize(rig) {
  const sk = new spine.Skeleton(rig.data);
  sk.setToSetupPose(); sk.updateWorldTransform(spine.Physics.none);
  let lo = Infinity, hi = -Infinity, left = Infinity, right = -Infinity;
  for (const b of sk.bones) { lo = Math.min(lo, b.worldY); hi = Math.max(hi, b.worldY); left = Math.min(left, b.worldX); right = Math.max(right, b.worldX); }
  return Math.max(hi - lo, right - left, 1);
}

function checkAnimation(rig, animation, size, options) {
  const data = rig.data, findings = [];
  const add = (level, what, message) => findings.push({ level, what, message });
  const timelines = animation.timelines.map(t => describeTimeline(t, data));
  const duration = animation.duration;
  const looping = options.loop ?? /loop$/i.test(animation.name);

  // ---- keys
  const keyTimes = new Set(), curveCount = { linear: 0, stepped: 0, bezier: 0 };
  const signatures = new Map();
  let boneTimelines = 0;
  for (const t of timelines) {
    for (const time of t.times) keyTimes.add(round(time, 4));
    const same = (x, y) => x.every((v, k) => v === y[k]);
    (t.curves ?? []).forEach((c, i) => {
      if (!c || (t.values?.[i + 1] && same(t.values[i], t.values[i + 1]))) return;      // a hold is a hold, whatever its curve
      curveCount[c]++;
    });
    if (t.kind === 'bone' && t.times.length > 1 && !(t.values && t.values.every(v => same(v, t.values[0])))) {
      boneTimelines++;
      const sig = t.times.map(v => round(v, 4)).join(',');
      signatures.set(sig, (signatures.get(sig) ?? 0) + 1);
    }
    if (t.kind === 'slot' && t.class === 'Attachment') {
      const slotIndex = data.slots.findIndex(s => s.name === t.target);
      const known = new Set();
      for (const skin of data.skins) for (const e of skin.getAttachments()) if (e.slotIndex === slotIndex) known.add(e.name);
      t.values.forEach(([name], i) => {
        if (name && !known.has(name)) add('error', 'missing drawing', `slot "${t.target}" > "${name}" at ${round(t.times[i], 3)} s`);
      });
    }
    if (t.kind === 'bone' && t.class === 'Rotate') {
      for (let i = 1; i < t.times.length; i++) {
        const turn = t.values[i][0] - t.values[i - 1][0];
        if (Math.abs(turn) > 180 && t.curves[i - 1] !== 'stepped') add('warn', 'long turn', `${t.target} ${round(turn, 0)} deg in ${round(t.times[i - 1], 3)}..${round(t.times[i], 3)} s`);
      }
    }
    if (t.kind === 'bone' && t.values && t.times[0] > 1e-4) {
      const rest = t.class.startsWith('Scale') ? 1 : 0;
      if (t.values[0].some(v => Math.abs(v - rest) > 1e-3)) add('info', 'late first key', `${t.target}.${t.property} at ${round(t.times[0], 3)} s`);
    }
  }
  const biggestGroup = Math.max(0, ...signatures.values());
  const metrics = {
    duration: round(duration, 4), timelines: timelines.length, distinctKeyTimes: keyTimes.size,
    curves: curveCount, boneTimelinesInStep: boneTimelines ? `${biggestGroup} of ${boneTimelines}` : '0',
  };
  if (boneTimelines >= 8 && biggestGroup / boneTimelines > 0.6) add('hint', 'in step', `${biggestGroup} of ${boneTimelines} bone timelines`);
  const curved = curveCount.linear + curveCount.bezier;
  if (curved >= 20 && curveCount.bezier / curved < 0.15) add('hint', 'straight curves', `${curveCount.linear} of ${curved} stretches`);
  if (duration <= 0) { add('warn', 'empty', 'no length'); return { name: animation.name, metrics, findings }; }

  // ---- motion, sampled without physics so that it is repeatable
  const fps = options.fps ?? 60, frames = Math.max(2, Math.round(duration * fps) + 1);
  const playback = new Playback(rig, { anim: animation.name, physics: 'none', loop: false });
  const poses = [], reach = new Map();
  for (let i = 0; i < frames; i++) {
    const time = Math.min(duration, i / fps);
    const skeleton = playback.seek(time);
    poses.push(snapshot(skeleton));
    for (const c of skeleton.ikConstraints) {
      if (!c.active || c.mix < 0.5 || c.stretch) continue;
      const first = c.bones[0];
      const total = c.bones.reduce((sum, b) => sum + b.data.length * Math.abs(b.getWorldScaleX()), 0);
      const ratio = Math.hypot(c.target.worldX - first.worldX, c.target.worldY - first.worldY) / (total || 1);
      if (c.bones.length === 2 && ratio > 1.002) {
        const r = reach.get(c.data.name) ?? { from: time, to: time, worst: ratio };
        r.to = time; r.worst = Math.max(r.worst, ratio);
        reach.set(c.data.name, r);
      }
    }
  }
  for (const [name, r] of reach) add('warn', 'out of reach', `IK ${name} in ${round(r.from, 3)}..${round(r.to, 3)} s (target at ${round(r.worst * 100, 0)}% of the limb length)`);

  // pops: one frame that moves far more than the frames around it
  const names = data.bones.map(b => b.name);
  const pops = [];
  for (let b = 0; b < names.length; b++) {
    for (let i = 1; i < frames; i++) {
      const step = Math.hypot(poses[i][b][0] - poses[i - 1][b][0], poses[i][b][1] - poses[i - 1][b][1]);
      if (step < size * 0.08) continue;
      const before = i > 1 ? Math.hypot(poses[i - 1][b][0] - poses[i - 2][b][0], poses[i - 1][b][1] - poses[i - 2][b][1]) : 0;
      const after = i + 1 < frames ? Math.hypot(poses[i + 1][b][0] - poses[i][b][0], poses[i + 1][b][1] - poses[i][b][1]) : 0;
      if (step > 4 * Math.max(before, after, size * 0.005)) pops.push({ bone: names[b], time: i / fps, step });
    }
  }
  const popTimes = new Map();
  for (const p of pops) { const k = round(p.time, 3); if (!popTimes.has(k) || popTimes.get(k).step < p.step) popTimes.set(k, { ...p, count: (popTimes.get(k)?.count ?? 0) + 1 }); else popTimes.get(k).count++; }
  for (const [time, p] of [...popTimes].sort((x, y) => x[0] - y[0])) add('info', 'pop', `${time} s (${p.count} bone${p.count > 1 ? 's' : ''}, most ${p.bone}: ${round(p.step, 0)} units)`);

  // loop seam
  if (looping) {
    const first = poses[0], last = poses[frames - 1];
    let worst = null;
    for (let b = 0; b < names.length; b++) {
      if (!first[b][3]) continue;
      const d = Math.hypot(first[b][0] - last[b][0], first[b][1] - last[b][1]), turn = angle(first[b][2] - last[b][2]);
      const score = d / size + turn / 180;
      if ((d > size * 0.004 || turn > 1.5) && (!worst || score > worst.score)) worst = { bone: names[b], d, turn, score };
    }
    if (worst) add('warn', 'loop seam', `worst is ${worst.bone}: off by ${round(worst.d, 1)} units and ${round(worst.turn, 1)} deg`);
    else if (frames > 4) {
      // same pose, but is the speed the same on both sides of the seam?
      let hitch = null;
      for (let b = 0; b < names.length; b++) {
        const vin = [last[b][0] - poses[frames - 2][b][0], last[b][1] - poses[frames - 2][b][1]], vout = [poses[1][b][0] - first[b][0], poses[1][b][1] - first[b][1]];
        const d = Math.hypot(vin[0] - vout[0], vin[1] - vout[1]) * fps;
        if (d > size * 0.6 && (!hitch || d > hitch.d)) hitch = { bone: names[b], d };
      }
      if (hitch) add('info', 'loop hitch', `${hitch.bone} changes speed by ${round(hitch.d, 0)} units/s`);
    }
  }

  // what moves most
  const travel = names.map((name, b) => {
    let sum = 0;
    for (let i = 1; i < frames; i++) sum += Math.hypot(poses[i][b][0] - poses[i - 1][b][0], poses[i][b][1] - poses[i - 1][b][1]);
    return [name, sum];
  }).sort((a, b) => b[1] - a[1]);
  metrics.mostTravel = travel.slice(0, 5).map(([n, v]) => `${n} ${round(v, 0)}`);
  metrics.still = travel.filter(([, v]) => v < size * 0.001).length;
  return { name: animation.name, metrics, findings };
}

const EXPLAIN = {
  'missing drawing': 'a slot is keyed to show a drawing that no skin has, so it will show nothing',
  'long turn': 'more than 180 degrees between two keys; if a short turn was meant, a key is off by 360',
  'late first key': 'these sit in the setup pose until their first key and then jump to it',
  'in step': 'have exactly the same key times; everything moving in step reads as mechanical (op "stagger" delays outer bones)',
  'straight curves': 'between keys are straight lines, so motion starts and stops abruptly (give keys an ease)',
  'empty': 'the animation has no keys after time 0',
  'out of reach': 'the IK target is farther than the limb is long: the limb locks straight and its end slides off the target',
  'pop': 'bones jump in a single frame; fine for a hit or a cut, a mistake anywhere else',
  'loop seam': 'the last frame does not match the first, so the loop jumps (op "loop_close" makes the ends equal)',
  'loop hitch': 'the loop closes, but the speed differs on the two sides of the seam',
  'missing pictures': 'pictures were not found and are drawn as flat boxes',
};

export function check(rig, options = {}) {
  const data = rig.data;
  const animations = options.anim ? [data.findAnimation(options.anim) ?? (() => { throw unknown('animation', options.anim, data.animations.map(a => a.name)); })()] : data.animations;
  const size = rigSize(rig);
  const general = [];
  for (const name of rig.missing) general.push({ level: 'warn', what: 'missing pictures', message: name });
  let results = animations.map(a => checkAnimation(rig, a, size, options));
  if (options.baselineRig) {
    // only what the other rig does not have already: the trouble this edit brought in
    const old = new Set();
    for (const a of options.baselineRig.data.animations) for (const f of checkAnimation(options.baselineRig, a, size, options).findings) old.add(`${a.name}|${f.what}|${f.message}`);
    results = results.map(r => ({ ...r, findings: r.findings.filter(f => !old.has(`${r.name}|${f.what}|${f.message}`)) }));
  }
  const grouped = (findings, indent) => {
    const groups = new Map();
    for (const f of findings) { if (!groups.has(f.what)) groups.set(f.what, { level: f.level, items: [] }); groups.get(f.what).items.push(f.message); }
    const order = { error: 0, warn: 1, hint: 2, info: 3 };
    return [...groups].sort((x, y) => order[x[1].level] - order[y[1].level]).map(([what, g]) => {
      const shown = options.all ? g.items : g.items.slice(0, 4);
      return `${indent}[${g.level}] ${what}${g.items.length > 1 ? ` x${g.items.length}` : ''}: ${shown.join('; ')}${g.items.length > shown.length ? `; ... ${g.items.length - shown.length} more (--all)` : ''}\n${indent}       = ${EXPLAIN[what] ?? ''}`;
    });
  };
  const lines = [];
  lines.push(...grouped(general, ''));
  for (const r of results) {
    const m = r.metrics;
    lines.push(`${r.name}: ${m.duration} s, ${m.timelines} timelines, ${m.distinctKeyTimes} distinct key times, curves ${m.curves.bezier} bezier / ${m.curves.linear} straight / ${m.curves.stepped} stepped, in step ${m.boneTimelinesInStep}`);
    if (m.mostTravel) lines.push(`  moves most: ${m.mostTravel.join(', ')}; ${m.still} bones do not move`);
    lines.push(...grouped(r.findings, '  '));
    if (!r.findings.length) lines.push(options.baselineRig ? '  nothing new' : '  nothing found');
  }
  const count = level => results.reduce((n, r) => n + r.findings.filter(f => f.level === level).length, general.filter(g => g.level === level).length);
  lines.push(`total: ${count('error')} errors, ${count('warn')} warnings, ${count('hint')} hints, ${count('info')} notes. This finds mechanical trouble only; whether the motion looks good needs a look at "render".`);
  return { text: lines.join('\n'), data: { general, animations: results } };
}

/** What differs between two rigs: structure, and for every animation they share, which bones move differently. */
export function diff(a, b, options = {}) {
  const lines = [], out = { structure: {}, animations: {} };
  const names = (list, f = x => x.name) => list.map(f);
  const compare = (label, x, y) => {
    const added = y.filter(n => !x.includes(n)), removed = x.filter(n => !y.includes(n));
    if (added.length || removed.length) {
      out.structure[label] = { added, removed };
      lines.push(`${label}: ${added.length ? '+ ' + added.join(', ') : ''}${added.length && removed.length ? '; ' : ''}${removed.length ? '- ' + removed.join(', ') : ''}`);
    }
  };
  compare('bones', names(a.data.bones), names(b.data.bones));
  compare('slots', names(a.data.slots), names(b.data.slots));
  compare('animations', names(a.data.animations), names(b.data.animations));
  compare('skins', names(a.data.skins), names(b.data.skins));
  compare('events', names(a.data.events), names(b.data.events));
  for (const group of ['ikConstraints', 'transformConstraints', 'pathConstraints', 'physicsConstraints']) compare(group, names(a.data[group]), names(b.data[group]));
  const setup = [];
  for (const bone of a.data.bones) {
    const other = b.data.findBone(bone.name);
    if (!other) continue;
    const changed = ['x', 'y', 'rotation', 'length', 'scaleX', 'scaleY'].filter(f => Math.abs(bone[f] - other[f]) > 0.02);
    if (changed.length) setup.push(`${bone.name} (${changed.map(f => `${f} ${round(bone[f])} -> ${round(other[f])}`).join(', ')})`);
  }
  if (setup.length) { out.structure.setup = setup; lines.push(`setup pose: ${setup.slice(0, 12).join('; ')}${setup.length > 12 ? `; ... ${setup.length - 12} more` : ''}`); }
  const slotOrderA = names(a.data.slots).filter(n => b.data.findSlot(n)), slotOrderB = names(b.data.slots).filter(n => a.data.findSlot(n));
  if (slotOrderA.join() !== slotOrderB.join()) lines.push('slot order (draw order in the setup pose) differs');

  const fps = options.fps ?? 30;
  // JSON keeps two decimals and binary keeps floats: the same rig in two formats differs by a unit or so
  const tolMove = options.tolerance ?? Math.min(3, Math.max(1, rigSize(a) * 0.004)), tolTurn = options.tolerance !== undefined ? options.tolerance : 1.5;
  const shared = a.data.animations.filter(x => b.data.findAnimation(x.name) && (!options.anim || x.name === options.anim));
  if (options.anim && !shared.length) throw new Fail(`Both rigs must have animation "${options.anim}".`);
  const common = names(a.data.bones).filter(n => b.data.findBone(n));
  let same = 0;
  for (const animation of shared) {
    const other = b.data.findAnimation(animation.name);
    const duration = Math.max(animation.duration, other.duration);
    const pa = new Playback(a, { anim: animation.name, physics: 'none', loop: false }), pb = new Playback(b, { anim: animation.name, physics: 'none', loop: false });
    const worst = new Map(), slotChanges = new Set();
    for (let i = 0; i <= Math.round(duration * fps); i++) {
      // a little off the frame grid: a key that sits exactly on a frame is stored with different rounding in JSON
      // and binary, and a stepped key would then seem to differ by a whole pose for that one sample
      const time = Math.min(duration, i / fps + 1 / 240);
      const sa = pa.seek(time), sb = pb.seek(time);
      for (const name of common) {
        const x = sa.findBone(name), y = sb.findBone(name);
        const moved = Math.hypot(x.worldX - y.worldX, x.worldY - y.worldY), turned = angle(x.getWorldRotationX() - y.getWorldRotationX());
        if (moved < 0.05 && turned < 0.05) continue;
        const w = worst.get(name) ?? { moved: 0, movedAt: 0, turned: 0, turnedAt: 0, from: time, to: time, local: false };
        if (moved > w.moved) { w.moved = moved; w.movedAt = time; }
        if (turned > w.turned) { w.turned = turned; w.turnedAt = time; }
        if (Math.abs(x.arotation - y.arotation) > 0.05 || Math.abs(x.ax - y.ax) > 0.05 || Math.abs(x.ay - y.ay) > 0.05 || Math.abs(x.ascaleX - y.ascaleX) > 1e-3 || Math.abs(x.ascaleY - y.ascaleY) > 1e-3) w.local = true;
        w.to = time;
        worst.set(name, w);
      }
      for (const slot of sa.slots) {
        const o = sb.findSlot(slot.data.name);
        if (o && (slot.getAttachment()?.name ?? null) !== (o.getAttachment()?.name ?? null)) slotChanges.add(slot.data.name);
      }
      const orderA = sa.drawOrder.map(s => s.data.name).filter(n => sb.findSlot(n)), orderB = sb.drawOrder.map(s => s.data.name).filter(n => sa.findSlot(n));
      if (orderA.join() !== orderB.join()) slotChanges.add('(draw order)');
    }
    for (const [name, w] of [...worst]) if (w.moved <= tolMove && w.turned <= tolTurn) worst.delete(name);
    const lengthChanged = Math.abs(animation.duration - other.duration) > 1e-3;
    if (![...worst.values()].some(w => w.local) && !slotChanges.size && !lengthChanged) { same++; continue; }
    // bones whose own values changed are the edit; the rest only follow their parents
    const own = [...worst].filter(([, w]) => w.local).sort((x, y) => y[1].moved + y[1].turned - x[1].moved - x[1].turned);
    out.animations[animation.name] = {
      duration: [round(animation.duration, 4), round(other.duration, 4)],
      changedBones: own.map(([name, w]) => ({ bone: name, from: round(w.from, 3), to: round(w.to, 3), maxMove: round(w.moved, 1), maxMoveAt: round(w.movedAt, 3), maxTurn: round(w.turned, 1), maxTurnAt: round(w.turnedAt, 3) })),
      followers: worst.size - own.length, slots: [...slotChanges],
    };
    lines.push(`${animation.name}:${lengthChanged ? ` length ${round(animation.duration, 4)} -> ${round(other.duration, 4)} s;` : ''} ${own.length} bones changed themselves, ${worst.size - own.length} more only follow them${slotChanges.size ? `; slots that differ: ${[...slotChanges].join(', ')}` : ''}`);
    for (const [name, w] of own.slice(0, options.all ? Infinity : 12)) lines.push(`  ${name.padEnd(28)} ${round(w.from, 2)}..${round(w.to, 2)} s   up to ${round(w.moved, 1)} units (at ${round(w.movedAt, 2)}) and ${round(w.turned, 1)} deg (at ${round(w.turnedAt, 2)})`);
    if (own.length > 12 && !options.all) lines.push(`  ... ${own.length - 12} more (--all lists them)`);
  }
  lines.push(`${same} shared animation(s) are the same${Object.keys(out.animations).length ? `, ${Object.keys(out.animations).length} differ` : ''} (differences up to ${round(tolMove, 1)} units and ${tolTurn} deg are ignored as rounding; --tolerance 0 shows all).`);
  return { text: lines.join('\n'), data: out };
}
