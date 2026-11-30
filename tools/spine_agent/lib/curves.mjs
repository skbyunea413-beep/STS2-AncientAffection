// Keys and curves in Spine 4.2 JSON. A "channel" is one animated number: a list of keys
// {time, value, curve} where curve is absent (linear), "stepped", or [cx1, cy1, cx2, cy2] (absolute time and value).
import { Fail } from './load.mjs';

const EPS = 1e-6;
export const T = k => k.time ?? 0;

// channel name -> [JSON timeline, value when absent, combined timeline it may be stored in, field in the combined one]
export const BONE_CHANNELS = {
  rotate: ['rotate', 0, null, null],
  x: ['translatex', 0, 'translate', 'x'], y: ['translatey', 0, 'translate', 'y'],
  scaleX: ['scalex', 1, 'scale', 'x'], scaleY: ['scaley', 1, 'scale', 'y'],
  shearX: ['shearx', 0, 'shear', 'x'], shearY: ['sheary', 0, 'shear', 'y'],
};
const ALIASES = { rotation: 'rotate', rot: 'rotate', translateX: 'x', translateY: 'y', scalex: 'scaleX', scaley: 'scaleY', shearx: 'shearX', sheary: 'shearY', sx: 'scaleX', sy: 'scaleY' };
export function channelName(name) {
  const n = ALIASES[name] ?? name;
  if (!BONE_CHANNELS[n]) throw new Fail(`Unknown bone channel "${name}". Channels: ${Object.keys(BONE_CHANNELS).join(', ')}`);
  return n;
}

// Named shapes for the stretch of curve that ARRIVES at a key, as fractions of that stretch (like CSS cubic-bezier).
export const EASES = {
  linear: null, stepped: 'stepped', hold: 'stepped',
  ease: [0.3, 0, 0.7, 1], smooth: [0.3, 0, 0.7, 1],
  easeIn: [0.45, 0, 0.9, 0.75], slowStart: [0.45, 0, 0.9, 0.75],
  easeOut: [0.1, 0.25, 0.5, 1], slowEnd: [0.1, 0.25, 0.5, 1],
  snap: [0.05, 0.75, 0.3, 1],                       // nearly there almost at once, then settles
  overshoot: [0.3, 0.2, 0.55, 1.35],                // goes past the value and comes back to it
  anticipate: [0.35, -0.3, 0.75, 0.6],              // backs away first
};

function resolveEase(ease, t0, v0, t1, v1) {
  if (ease == null || ease === 'linear') return undefined;
  if (ease === 'stepped' || ease === 'hold') return 'stepped';
  const shape = Array.isArray(ease) ? ease : EASES[ease];
  if (!Array.isArray(shape) || shape.length !== 4 || shape.some(v => typeof v !== 'number')) {
    throw new Fail(`Unknown ease ${JSON.stringify(ease)}. Use ${Object.keys(EASES).join(', ')} or [x1, y1, x2, y2] as fractions.`);
  }
  const dt = t1 - t0, dv = v1 - v0;
  const x1 = Math.min(1, Math.max(0, shape[0])), x2 = Math.min(1, Math.max(0, shape[2]));
  return [t0 + x1 * dt, v0 + shape[1] * dv, t0 + x2 * dt, v0 + shape[3] * dv];
}

/** Take a bone's timelines apart so that every channel is its own list of {time, value, curve}. */
export function splitCombined(track) {
  for (const [combined, def] of [['translate', 0], ['scale', 1], ['shear', 0]]) {
    if (!track[combined]) continue;
    const keys = track[combined];
    delete track[combined];
    for (const [axis, at] of [['x', 0], ['y', 4]]) {
      const name = combined + axis;
      if (track[name]) throw new Fail(`Both "${combined}" and "${name}" timelines on one bone.`);
      const out = keys.map(k => {
        const key = {};
        if (k.time) key.time = k.time;
        if ((k[axis] ?? def) !== def) key.value = k[axis];
        if (Array.isArray(k.curve)) key.curve = k.curve.slice(at, at + 4);
        else if (k.curve) key.curve = k.curve;
        return key;
      });
      // a channel that never leaves its setup value needs no timeline
      if (out.some(k => (k.value ?? def) !== def)) track[name] = out;
    }
  }
  return track;
}

/** The value of a channel at a time, as the runtime sees it: the setup value before the first key. */
export function evaluate(keys, time, def = 0) {
  if (!keys?.length || time < T(keys[0]) - EPS) return def;
  let i = keys.length - 1;
  while (i > 0 && T(keys[i]) > time + EPS) i--;
  const a = keys[i], va = a.value ?? def;
  if (i === keys.length - 1 || a.curve === 'stepped') return va;
  const b = keys[i + 1], vb = b.value ?? def, ta = T(a), tb = T(b);
  if (tb - ta < EPS) return vb;
  if (!Array.isArray(a.curve)) return va + (vb - va) * (time - ta) / (tb - ta);
  const [x1, y1, x2, y2] = a.curve;
  let lo = 0, hi = 1;
  for (let n = 0; n < 40; n++) {
    const s = (lo + hi) / 2, r = 1 - s;
    const x = r * r * r * ta + 3 * r * r * s * x1 + 3 * r * s * s * x2 + s * s * s * tb;
    if (x < time) lo = s; else hi = s;
  }
  const s = (lo + hi) / 2, r = 1 - s;
  return r * r * r * va + 3 * r * r * s * y1 + 3 * r * s * s * y2 + s * s * s * vb;
}

const mix = (p, q, s) => [p[0] + (q[0] - p[0]) * s, p[1] + (q[1] - p[1]) * s];

/** Make sure there is a key at `time` without changing the motion; returns its index. */
export function insertKey(keys, time, def = 0) {
  let i = 0;
  while (i < keys.length && T(keys[i]) < time - EPS) i++;
  if (i < keys.length && Math.abs(T(keys[i]) - time) <= EPS) return i;
  const key = { time };
  if (i === 0) {
    // before the first key the bone sits in its setup value, then jumps to the first key's value
    if (keys.length && (keys[0].value ?? def) !== def) key.curve = 'stepped';
  } else {
    const a = keys[i - 1], va = a.value ?? def;
    if (i === keys.length || a.curve === 'stepped') {
      if (va !== def) key.value = va;
      if (i < keys.length) key.curve = 'stepped';
    } else {
      const b = keys[i], ta = T(a), tb = T(b), vb = b.value ?? def;
      if (Array.isArray(a.curve)) {
        const P = [[ta, va], [a.curve[0], a.curve[1]], [a.curve[2], a.curve[3]], [tb, vb]];
        let lo = 0, hi = 1;
        for (let n = 0; n < 45; n++) {
          const s = (lo + hi) / 2, r = 1 - s;
          const x = r * r * r * ta + 3 * r * r * s * P[1][0] + 3 * r * s * s * P[2][0] + s * s * s * tb;
          if (x < time) lo = s; else hi = s;
        }
        const s = (lo + hi) / 2;
        const p = mix(P[0], P[1], s), q = mix(P[1], P[2], s), r = mix(P[2], P[3], s);
        const pq = mix(p, q, s), qr = mix(q, r, s), mid = mix(pq, qr, s);
        a.curve = [p[0], p[1], pq[0], pq[1]];
        key.curve = [qr[0], qr[1], r[0], r[1]];
        key.value = mid[1];
      } else key.value = va + (vb - va) * (time - ta) / (tb - ta);
      if (key.value === def) delete key.value;
    }
  }
  if (!time) delete key.time;
  keys.splice(i, 0, key);
  return i;
}

/**
 * Set the value at a time. The curve handles next to the key move with it, so the shape around it is kept.
 * ease: undefined = leave curves alone; a name or [x1, y1, x2, y2] = shape of the stretch arriving at this key;
 * 'auto' = ease the straight stretches on both sides of the key, keep any curve that is already there.
 */
export function setKey(keys, time, value, def = 0, ease = undefined) {
  const i = insertKey(keys, time, def);
  const key = keys[i], delta = value - (key.value ?? def);
  if (value === def) delete key.value; else key.value = value;
  if (delta) {
    if (i > 0 && Array.isArray(keys[i - 1].curve)) keys[i - 1].curve[3] += delta;
    if (Array.isArray(key.curve)) key.curve[1] += delta;
  }
  if (ease === 'auto') {
    // shape only what has no shape yet: straight stretches next to the key become eases, existing curves are kept
    const next = keys[i + 1];
    if (next && key.curve === undefined) {
      const curve = resolveEase('ease', time, value, T(next), next.value ?? def);
      if (curve) key.curve = curve;
    }
    ease = i > 0 && keys[i - 1].curve === undefined ? 'ease' : undefined;
  }
  if (ease !== undefined && i > 0) {
    const a = keys[i - 1];
    const curve = resolveEase(ease, T(a), a.value ?? def, time, value);
    if (curve === undefined) delete a.curve; else a.curve = curve;
  }
  return i;
}

/** Remove the keys in [from, to]. */
export function deleteKeys(keys, from = -Infinity, to = Infinity) {
  let removed = 0;
  for (let i = keys.length - 1; i >= 0; i--) {
    if (T(keys[i]) >= from - EPS && T(keys[i]) <= to + EPS) { keys.splice(i, 1); removed++; }
  }
  if (keys.length) delete keys[keys.length - 1].curve;
  return removed;
}

/**
 * Add a keyed offset on top of a channel ("layering"). envelope: [[time, amount, ease?], ...]; outside it nothing
 * changes as long as it starts and ends at 0. Existing keys inside move by the envelope's value at their time.
 */
export function addOffset(keys, envelope, def = 0) {
  const env = [];
  envelope.forEach(([time, amount, ease], i) => setKey(env, time, amount, 0, i ? (ease ?? 'ease') : undefined));
  const first = T(env[0]), last = T(env[env.length - 1]);
  const e = t => evaluate(env, Math.max(first, Math.min(last, t)), 0);
  const slope = t => (e(Math.min(last, t + 1e-4)) - e(Math.max(first, t - 1e-4))) / (Math.min(last, t + 1e-4) - Math.max(first, t - 1e-4) || 1);
  for (const k of env) insertKey(keys, T(k), def);
  for (let i = 0; i < keys.length; i++) {
    const k = keys[i], t = T(k);
    if (t < first - EPS || t > last + EPS) continue;
    const next = keys[i + 1];
    // a "stepped" stretch between two equal values is only a hold: it can carry a smooth offset like any other
    if (next && k.curve === 'stepped' && Math.abs((k.value ?? def) - (next.value ?? def)) < 1e-9) delete k.curve;
    if (next && t < last - EPS && k.curve !== 'stepped') {
      const tn = T(next), va = k.value ?? def, vn = next.value ?? def;
      if (!Array.isArray(k.curve)) k.curve = [t + (tn - t) / 3, va + (vn - va) / 3, tn - (tn - t) / 3, vn - (vn - va) / 3];
      // each handle moves by the offset at its key plus the offset's slope there, so tangents add up exactly
      k.curve[1] += e(t) + slope(t + 1e-4) * (k.curve[0] - t);
      k.curve[3] += e(tn) - slope(tn - 1e-4) * (tn - k.curve[2]);
    }
    const value = (k.value ?? def) + e(t);
    if (value === def) delete k.value; else k.value = value;
  }
  return keys;
}

/** Stretch the values of a channel away from (factor > 1) or towards (factor < 1) a middle value. */
export function amplify(keys, factor, about, def = 0, from = -Infinity, to = Infinity) {
  for (const k of keys) {
    const t = T(k);
    if (t < from - EPS || t > to + EPS) continue;
    const value = about + ((k.value ?? def) - about) * factor;
    if (value === def) delete k.value; else k.value = value;
    if (Array.isArray(k.curve)) { k.curve[1] = about + (k.curve[1] - about) * factor; k.curve[3] = about + (k.curve[3] - about) * factor; }
  }
}

/**
 * Turn dense samples [[time, value], ...] into few bezier keys that stay within `tolerance` of every sample.
 * Each stretch is a cubic with its handles at the thirds; tangents at the keys come from the samples, so it is smooth.
 */
export function fit(samples, tolerance = 0.5, def = 0) {
  const n = samples.length;
  if (n < 2) return n ? [key(samples[0][0], samples[0][1], def)] : [];
  const slope = i => {
    const a = Math.max(0, i - 1), b = Math.min(n - 1, i + 1);
    return (samples[b][1] - samples[a][1]) / ((samples[b][0] - samples[a][0]) || 1);
  };
  const out = [];
  const cubic = (i, j) => {
    const [t0, v0] = samples[i], [t1, v1] = samples[j], dt = t1 - t0;
    return [t0 + dt / 3, v0 + slope(i) * dt / 3, t1 - dt / 3, v1 - slope(j) * dt / 3];
  };
  const worst = (i, j, curve) => {
    const a = { time: samples[i][0], value: samples[i][1], curve }, b = { time: samples[j][0], value: samples[j][1] };
    let at = -1, err = 0;
    for (let k = i + 1; k < j; k++) {
      const e = Math.abs(evaluate([a, b], samples[k][0], 0) - samples[k][1]);
      if (e > err) { err = e; at = k; }
    }
    return [err, at];
  };
  const span = (i, j) => {
    const flat = Math.abs(samples[i][1] - samples[j][1]) < 1e-9 && worst(i, j, undefined)[0] <= Math.min(tolerance, 1e-6);
    const curve = flat ? undefined : cubic(i, j);
    const [err, at] = flat ? [0, -1] : worst(i, j, curve);
    if (err > tolerance && j - i > 1) { span(i, at); span(at, j); return; }
    const k = key(samples[i][0], samples[i][1], def);
    if (curve) k.curve = curve;
    out.push(k);
  };
  span(0, n - 1);
  out.push(key(samples[n - 1][0], samples[n - 1][1], def));
  return out;
}

function key(time, value, def) {
  const k = {};
  if (time) k.time = time;
  if (value !== def) k.value = value;
  return k;
}

/** Every list of keys in an animation: yields { kind, target, name, keys, owner, field } (owner[field] is the list). */
export function* timelines(animation) {
  for (const [bone, track] of Object.entries(animation.bones ?? {})) for (const name of Object.keys(track)) yield { kind: 'bone', target: bone, name, keys: track[name], owner: track, field: name };
  for (const [slot, track] of Object.entries(animation.slots ?? {})) for (const name of Object.keys(track)) yield { kind: 'slot', target: slot, name, keys: track[name], owner: track, field: name };
  for (const group of ['ik', 'transform']) for (const name of Object.keys(animation[group] ?? {})) yield { kind: group, target: name, name: group, keys: animation[group][name], owner: animation[group], field: name };
  for (const group of ['path', 'physics']) for (const [target, track] of Object.entries(animation[group] ?? {})) for (const name of Object.keys(track)) yield { kind: group, target, name, keys: track[name], owner: track, field: name };
  for (const [skin, slots] of Object.entries(animation.attachments ?? {})) for (const [slot, atts] of Object.entries(slots)) for (const [att, track] of Object.entries(atts)) for (const name of Object.keys(track)) yield { kind: 'attachment', target: `${skin}/${slot}/${att}`, name, keys: track[name], owner: track, field: name };
  if (animation.drawOrder) yield { kind: 'drawOrder', target: '', name: 'drawOrder', keys: animation.drawOrder, owner: animation, field: 'drawOrder' };
  if (animation.events) yield { kind: 'event', target: '', name: 'events', keys: animation.events, owner: animation, field: 'events' };
}

/** Move every time in a list of keys (key times and the time parts of bezier handles) through a function. */
export function remapTimes(keys, fn) {
  for (const k of keys) {
    const t = fn(T(k));
    if (t) k.time = t; else delete k.time;
    if (Array.isArray(k.curve)) for (let i = 0; i < k.curve.length; i += 2) k.curve[i] = fn(k.curve[i]);
  }
  keys.sort((a, b) => T(a) - T(b));
}

export function animationDuration(animation) {
  let d = 0;
  for (const t of timelines(animation)) for (const k of t.keys) d = Math.max(d, T(k));
  return d;
}
