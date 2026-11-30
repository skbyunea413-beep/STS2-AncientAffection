// Reading a rig as numbers and names: what it is made of, where things are at a moment, how they move over time.
import { spine, Fail, unknown } from './load.mjs';
import { Playback, timeList, round, measureBone } from './pose.mjs';
import { drawList, boundsOf } from './render.mjs';
import { pick } from './look.mjs';

const pad = (s, n) => String(s).padEnd(n);
const num = (v, n = 9, d = 2) => (Number.isFinite(v) ? v.toFixed(d) : String(v)).padStart(n);

/** What a timeline animates, in words: { kind: 'bone' | 'slot' | ..., target, property, times, values, curves }. */
export function describeTimeline(timeline, data) {
  const cls = timeline.constructor.name.replace(/Timeline$/, '');
  const entries = timeline.getFrameEntries(), count = timeline.getFrameCount(), f = timeline.frames;
  const times = Array.from({ length: count }, (_, i) => f[i * entries]);
  const curves = timeline.curves ? times.map((_, i) => i === count - 1 ? '' : timeline.curves[i] === 0 ? 'linear' : timeline.curves[i] === 1 ? 'stepped' : 'bezier') : null;
  const out = { class: cls, times, curves, values: null };
  if (timeline.boneIndex != null) { out.kind = 'bone'; out.target = data.bones[timeline.boneIndex].name; out.property = cls.toLowerCase(); }
  else if (timeline.slotIndex != null) {
    out.kind = 'slot'; out.target = data.slots[timeline.slotIndex].name; out.property = cls.toLowerCase();
    if (cls === 'Attachment') out.values = timeline.attachmentNames.map(n => [n]);
    if (cls === 'Deform' || cls === 'Sequence') out.property += ':' + timeline.attachment.name;
  } else if (cls === 'DrawOrder') { out.kind = 'drawOrder'; out.target = ''; out.property = 'drawOrder'; }
  else if (cls === 'Event') { out.kind = 'event'; out.target = ''; out.property = 'event'; out.values = timeline.events.map(e => [e.data.name]); }
  else if (cls.startsWith('IkConstraint')) { out.kind = 'ik'; out.target = data.ikConstraints[timeline.constraintIndex].name; out.property = 'ik'; }
  else if (cls.startsWith('TransformConstraint')) { out.kind = 'transform'; out.target = data.transformConstraints[timeline.constraintIndex].name; out.property = 'mix'; }
  else if (cls.startsWith('PathConstraint')) { out.kind = 'path'; out.target = data.pathConstraints[timeline.constraintIndex].name; out.property = cls.replace('PathConstraint', '').toLowerCase(); }
  else if (cls.startsWith('PhysicsConstraint')) {
    out.kind = 'physics'; out.target = timeline.constraintIndex < 0 ? '(all)' : data.physicsConstraints[timeline.constraintIndex].name;
    out.property = cls.replace('PhysicsConstraint', '').toLowerCase();
  } else { out.kind = 'other'; out.target = ''; out.property = cls; }
  if (!out.values && out.kind === 'bone' && entries <= 3 && cls !== 'Inherit') {
    out.values = times.map((_, i) => Array.from({ length: entries - 1 }, (_, k) => round(f[i * entries + 1 + k], 3)));
  }
  return out;
}

function setupBounds(rig) {
  const skeleton = new spine.Skeleton(rig.data);
  skeleton.setToSetupPose();
  skeleton.updateWorldTransform(spine.Physics.none);
  return boundsOf(drawList(skeleton)).map(v => round(v, 1));
}

export function info(rig, options = {}) {
  const data = rig.data;
  const lines = [];
  const out = { file: rig.file, version: rig.version, pictures: rig.pictures };

  if (options.find) {
    const q = String(options.find).toLowerCase();
    const hit = n => n.toLowerCase().includes(q);
    const attachments = new Set();
    for (const skin of data.skins) for (const e of skin.getAttachments()) if (hit(e.name)) attachments.add(`${data.slots[e.slotIndex].name} > ${e.name}`);
    out.found = {
      bones: data.bones.map(b => b.name).filter(hit), slots: data.slots.map(s => s.name).filter(hit),
      attachments: [...attachments], animations: data.animations.map(a => a.name).filter(hit),
      constraints: [...data.ikConstraints, ...data.transformConstraints, ...data.pathConstraints, ...data.physicsConstraints].map(c => c.name).filter(hit),
      events: data.events.map(e => e.name).filter(hit), skins: data.skins.map(s => s.name).filter(hit),
    };
    for (const [kind, names] of Object.entries(out.found)) if (names.length) lines.push(`${kind}: ${names.join(', ')}`);
    if (!lines.length) lines.push(`Nothing is named like "${options.find}".`);
    return { text: lines.join('\n'), data: out };
  }

  if (options.anim) {
    const animation = data.findAnimation(options.anim);
    if (!animation) throw unknown('animation', options.anim, data.animations.map(a => a.name));
    const timelines = animation.timelines.map(t => describeTimeline(t, data));
    const filter = options.bones ? new Set(pick(options.bones, data.bones.map(b => b.name), 'bone')) : null;
    lines.push(`animation ${animation.name}: ${round(animation.duration, 4)} s, ${timelines.length} timelines`);
    const byTarget = new Map();
    for (const t of timelines) {
      if (filter && !(t.kind === 'bone' && filter.has(t.target))) continue;
      const key = `${t.kind} ${t.target}`.trim();
      if (!byTarget.has(key)) byTarget.set(key, []);
      byTarget.get(key).push(t);
    }
    const allTimes = new Set();
    for (const [target, list] of byTarget) {
      if (filter || options.keys) {
        lines.push(target);
        for (const t of list) {
          lines.push(`  ${t.property}:`);
          t.times.forEach((time, i) => lines.push(`    t=${num(time, 7, 3)}  ${t.values ? t.values[i].join(', ') : ''}${t.curves?.[i] ? '   -> ' + t.curves[i] : ''}`));
        }
      } else {
        lines.push(`  ${pad(target, 34)} ` + list.map(t => `${t.property}(${t.times.length})`).join(' '));
      }
      for (const t of list) for (const time of t.times) allTimes.add(round(time, 4));
    }
    lines.push(`distinct key times: ${allTimes.size}`);
    out.animation = { name: animation.name, duration: animation.duration, timelines: timelines.filter(t => !filter || (t.kind === 'bone' && filter.has(t.target))) };
    return { text: lines.join('\n'), data: out };
  }

  const parentOf = b => b.parent?.name ?? null;
  if (options.bones) {
    const depth = new Map();
    lines.push('bones (setup pose; x y rotation are relative to the parent, length is along the bone):');
    out.bones = [];
    for (const b of data.bones) {
      const d = b.parent ? depth.get(b.parent.name) + 1 : 0;
      depth.set(b.name, d);
      const extra = [];
      if (b.scaleX !== 1 || b.scaleY !== 1) extra.push(`scale ${round(b.scaleX, 3)},${round(b.scaleY, 3)}`);
      if (b.inherit !== spine.Inherit.Normal) extra.push(`inherit ${spine.Inherit[b.inherit]}`);
      if (b.skinRequired) extra.push('skin bone');
      lines.push(`${pad('  '.repeat(d) + b.name, 40)} x${num(b.x, 8, 1)} y${num(b.y, 8, 1)} rot${num(b.rotation, 8, 1)} len${num(b.length, 7, 1)}${extra.length ? '  ' + extra.join(' ') : ''}`);
      out.bones.push({ name: b.name, parent: parentOf(b), x: round(b.x), y: round(b.y), rotation: round(b.rotation), length: round(b.length), scaleX: b.scaleX, scaleY: b.scaleY });
    }
    return { text: lines.join('\n'), data: out };
  }
  if (options.slots) {
    lines.push('slots, back to front (index: slot [bone] shown drawing | other drawings):');
    out.slots = [];
    data.slots.forEach((s, i) => {
      const names = new Set();
      for (const skin of data.skins) for (const e of skin.getAttachments()) if (e.slotIndex === i) names.add(e.name);
      const others = [...names].filter(n => n !== s.attachmentName);
      const blend = s.blendMode ? `  blend ${spine.BlendMode[s.blendMode].toLowerCase()}` : '';
      lines.push(`${String(i).padStart(3)}: ${pad(s.name, 30)} [${s.boneData.name}] ${s.attachmentName ?? '(nothing)'}${others.length ? ' | ' + others.join(', ') : ''}${blend}`);
      out.slots.push({ index: i, name: s.name, bone: s.boneData.name, attachment: s.attachmentName, others, blend: spine.BlendMode[s.blendMode] });
    });
    return { text: lines.join('\n'), data: out };
  }
  if (options.constraints) {
    out.constraints = { ik: [], transform: [], path: [], physics: [] };
    for (const c of data.ikConstraints) {
      const row = { name: c.name, bones: c.bones.map(b => b.name), target: c.target.name, mix: c.mix, bendPositive: c.bendDirection > 0, stretch: c.stretch, compress: c.compress, softness: c.softness };
      out.constraints.ik.push(row);
      lines.push(`ik ${c.name}: ${row.bones.join(' -> ')} reaches for ${row.target}  mix ${c.mix} bend ${row.bendPositive ? '+' : '-'}${c.stretch ? ' stretch' : ''}`);
    }
    for (const c of data.transformConstraints) {
      const row = { name: c.name, bones: c.bones.map(b => b.name), target: c.target.name, mixRotate: c.mixRotate, mixX: c.mixX, mixY: c.mixY, mixScaleX: c.mixScaleX, mixScaleY: c.mixScaleY, local: c.local, relative: c.relative };
      out.constraints.transform.push(row);
      lines.push(`transform ${c.name}: ${row.bones.join(', ')} follow ${row.target}  rotate ${c.mixRotate} x ${c.mixX} y ${c.mixY} scale ${c.mixScaleX},${c.mixScaleY}${c.local ? ' local' : ''}${c.relative ? ' relative' : ''}`);
    }
    for (const c of data.pathConstraints) {
      const row = { name: c.name, bones: c.bones.map(b => b.name), target: c.target.name };
      out.constraints.path.push(row);
      lines.push(`path ${c.name}: ${row.bones.join(', ')} along slot ${row.target}`);
    }
    for (const c of data.physicsConstraints) {
      const row = { name: c.name, bone: c.bone.name, x: c.x, y: c.y, rotate: c.rotate, scaleX: c.scaleX, shearX: c.shearX, inertia: c.inertia, strength: c.strength, damping: c.damping, mass: round(1 / c.massInverse, 3), wind: c.wind, gravity: c.gravity, mix: c.mix };
      out.constraints.physics.push(row);
      const what = ['x', 'y', 'rotate', 'scaleX', 'shearX'].filter(k => c[k]).map(k => `${k} ${c[k]}`).join(' ');
      lines.push(`physics ${pad(c.name, 28)} bone ${pad(c.bone.name, 26)} ${what}  inertia ${c.inertia} strength ${c.strength} damping ${c.damping} gravity ${c.gravity} wind ${c.wind}`);
    }
    if (!lines.length) lines.push('No constraints.');
    return { text: lines.join('\n'), data: out };
  }

  // overview
  const b = setupBounds(rig);
  Object.assign(out, {
    setupBounds: { x0: b[0], y0: b[1], x1: b[2], y1: b[3] },
    counts: { bones: data.bones.length, slots: data.slots.length, ik: data.ikConstraints.length, transform: data.transformConstraints.length, path: data.pathConstraints.length, physics: data.physicsConstraints.length },
    skins: data.skins.map(s => s.name), events: data.events.map(e => e.name),
    animations: data.animations.map(a => {
      const kinds = {};
      const times = new Set();
      for (const t of a.timelines) {
        const d = describeTimeline(t, data);
        kinds[d.kind] = (kinds[d.kind] ?? 0) + 1;
        for (const time of d.times) times.add(round(time, 4));
      }
      const events = a.timelines.filter(t => t instanceof spine.EventTimeline).flatMap(t => t.events.map(e => `${e.data.name}@${round(e.time, 3)}`));
      return { name: a.name, duration: round(a.duration, 4), timelines: a.timelines.length, keyTimes: times.size, kinds, events };
    }),
  });
  if (rig.missing.length) out.missingPictures = rig.missing;
  lines.push(`${rig.file}`);
  lines.push(`Spine ${rig.version}; pictures: ${rig.pictures}${rig.picturesFrom ? ' (' + rig.picturesFrom + ')' : ''}${rig.missing.length ? `; ${rig.missing.length} pictures missing (drawn as boxes)` : ''}`);
  lines.push(`setup pose covers x ${b[0]}..${b[2]}, y ${b[1]}..${b[3]} (world units, y up)`);
  lines.push(`bones ${data.bones.length}, slots ${data.slots.length}, constraints: ik ${data.ikConstraints.length}, transform ${data.transformConstraints.length}, path ${data.pathConstraints.length}, physics ${data.physicsConstraints.length}`);
  lines.push(`skins: ${out.skins.join(', ') || '(none)'}`);
  if (out.events.length) lines.push(`events: ${out.events.join(', ')}`);
  lines.push('animations (seconds, timelines, distinct key times, events):');
  for (const a of out.animations) lines.push(`  ${pad(a.name, 26)} ${num(a.duration, 7, 3)}  ${String(a.timelines).padStart(4)}  ${String(a.keyTimes).padStart(4)}  ${a.events.join(' ')}`);
  lines.push('more: --bones (tree), --slots (draw order), --constraints, --anim NAME [--keys | --bones a,b], --find TEXT');
  return { text: lines.join('\n'), data: out };
}

function ikReach(skeleton) {
  return skeleton.ikConstraints.map(c => {
    const first = c.bones[0];
    const total = c.bones.reduce((sum, b) => sum + b.data.length * Math.abs(b.getWorldScaleX()), 0);
    const dist = Math.hypot(c.target.worldX - first.worldX, c.target.worldY - first.worldY);
    return {
      name: c.data.name, bones: c.bones.map(b => b.data.name), target: c.target.data.name, mix: round(c.mix, 3),
      bendPositive: c.bendDirection > 0, active: c.active, limbLength: round(total, 1), targetDistance: round(dist, 1),
      reach: round(dist / (total || 1), 3),
    };
  });
}

/** Where things are at one or more moments. */
export function pose(rig, options = {}) {
  const playback = new Playback(rig, options);
  const names = options.bones ? pick(options.bones, rig.data.bones.map(b => b.name), 'bone') : rig.data.bones.map(b => b.name);
  const times = timeList(options, playback.duration);
  const lines = [], out = { animation: options.anim ?? null, duration: round(playback.duration, 4), poses: [] };
  lines.push('world units, y up; rotations in degrees, counter-clockwise; "applied" = after IK / constraints / physics');
  for (const time of times) {
    const skeleton = playback.seek(time);
    const bones = names.map(n => measureBone(skeleton.findBone(n)));
    const entry = { time: round(time, 4), bones };
    lines.push(`--- ${options.anim ?? 'setup pose'} t=${round(time, 4)}`);
    lines.push(`${pad('bone', 28)}${'world x'.padStart(9)}${'y'.padStart(9)}${'rot'.padStart(9)}${'tip x'.padStart(9)}${'tip y'.padStart(9)}  |${'local rot'.padStart(10)}${'x'.padStart(9)}${'y'.padStart(9)}  |${'applied rot'.padStart(12)}`);
    for (const b of bones) {
      const differs = Math.abs(b.applied.rotation - b.local.rotation) > 0.05;
      lines.push(`${pad(b.name, 28)}${num(b.world.x)}${num(b.world.y)}${num(b.world.rotation)}${num(b.world.tipX)}${num(b.world.tipY)}  |${num(b.local.rotation, 10)}${num(b.local.x)}${num(b.local.y)}  |${differs ? num(b.applied.rotation, 12) : ''.padStart(12)}${b.active === false ? '  (inactive)' : ''}`);
    }
    if (options.slots) {
      entry.drawOrder = skeleton.drawOrder.map((s, i) => ({ index: i, slot: s.data.name, attachment: s.getAttachment()?.name ?? null, alpha: round(s.color.a, 3) }));
      lines.push('draw order, back to front (slot > drawing):');
      for (const s of entry.drawOrder) lines.push(`${String(s.index).padStart(4)}: ${s.slot}${s.attachment ? (s.attachment === s.slot ? '' : ' > ' + s.attachment) : ' (nothing)'}${s.alpha < 1 ? ` alpha ${s.alpha}` : ''}`);
    }
    if (options.ik) {
      entry.ik = ikReach(skeleton);
      lines.push('ik (reach = target distance / limb length; above 1 the limb is fully straight and cannot get there):');
      for (const c of entry.ik) lines.push(`  ${pad(c.name, 24)} ${c.bones.join(' -> ')} -> ${c.target}  mix ${c.mix} bend ${c.bendPositive ? '+' : '-'} reach ${c.reach}`);
    }
    out.poses.push(entry);
  }
  return { text: lines.join('\n'), data: out };
}

const FIELD = {
  wx: b => b.worldX, wy: b => b.worldY, wrot: b => b.getWorldRotationX(),
  tipx: b => b.worldX + b.a * b.data.length, tipy: b => b.worldY + b.c * b.data.length,
  rot: b => b.arotation, x: b => b.ax, y: b => b.ay, sx: b => b.ascaleX, sy: b => b.ascaleY,
};

/** How chosen values move over a clip: a table sampled at fps, and per column the range, extremes and fastest moment. */
export function sample(rig, options = {}) {
  const playback = new Playback(rig, options);
  const names = pick(options.bones ?? (() => { throw new Fail('sample needs --bones a,b,...'); })(), rig.data.bones.map(b => b.name), 'bone');
  const fields = options.fields ?? ['wx', 'wy', 'wrot'];
  for (const f of fields) if (!FIELD[f]) throw new Fail(`Unknown field "${f}". Fields: ${Object.keys(FIELD).join(', ')} (w* = world, tip* = end of the bone, others = local after constraints)`);
  const fps = options.fps ?? 30;
  const times = timeList({ ...options, fps: options.frames ? undefined : fps }, playback.duration);
  const columns = names.flatMap(n => fields.map(f => ({ name: `${n}.${f}`, bone: n, field: f, values: [] })));
  for (const time of times) {
    const skeleton = playback.seek(time);
    for (const c of columns) {
      let v = FIELD[c.field](skeleton.findBone(c.bone));
      if (c.field.endsWith('rot') && c.values.length) {            // keep rotation continuous across +-180
        const prev = c.values.at(-1);
        v += Math.round((prev - v) / 360) * 360;
      }
      c.values.push(v);
    }
  }
  const summary = columns.map(c => {
    let lo = 0, hi = 0, fast = 0, speed = 0;
    c.values.forEach((v, i) => {
      if (v < c.values[lo]) lo = i;
      if (v > c.values[hi]) hi = i;
      if (i) { const s = Math.abs(v - c.values[i - 1]) / (times[i] - times[i - 1]); if (s > speed) { speed = s; fast = i; } }
    });
    return {
      column: c.name, start: round(c.values[0]), end: round(c.values.at(-1)), min: round(c.values[lo]), minAt: round(times[lo], 3),
      max: round(c.values[hi]), maxAt: round(times[hi], 3), range: round(c.values[hi] - c.values[lo]), peakSpeed: round(speed, 1), peakSpeedAt: round(times[fast], 3),
    };
  });
  const lines = [`${options.anim ?? 'setup pose'}: ${times.length} samples, ${round(times[0], 3)}..${round(times.at(-1), 3)} s`];
  lines.push(`${pad('column', 34)}${'start'.padStart(9)}${'end'.padStart(9)}${'min'.padStart(9)}${'@t'.padStart(7)}${'max'.padStart(9)}${'@t'.padStart(7)}${'range'.padStart(9)}${'peak/s'.padStart(9)}${'@t'.padStart(7)}`);
  for (const s of summary) lines.push(`${pad(s.column, 34)}${num(s.start)}${num(s.end)}${num(s.min)}${num(s.minAt, 7)}${num(s.max)}${num(s.maxAt, 7)}${num(s.range)}${num(s.peakSpeed, 9, 1)}${num(s.peakSpeedAt, 7)}`);
  if (options.table) {
    lines.push('time,' + columns.map(c => c.name).join(','));
    times.forEach((t, i) => lines.push(round(t, 4) + ',' + columns.map(c => round(c.values[i])).join(',')));
  }
  return { text: lines.join('\n'), data: { animation: options.anim ?? null, fps, times: times.map(t => round(t, 4)), summary, columns: options.table ? columns.map(c => ({ name: c.name, values: c.values.map(v => round(v)) })) : undefined } };
}
