// World-space goals on a live skeleton: "put this point there", "point this bone at that", "turn it to this angle".
// The answers are local bone values, which the editor then writes as keys.
import { spine, Fail, unknown } from './load.mjs';

const DEG = 180 / Math.PI;
const refresh = skeleton => skeleton.updateWorldTransform(spine.Physics.pose);
const wrap = d => d - 360 * Math.round(d / 360);

export function findBone(skeleton, name) {
  const bone = skeleton.findBone(name);
  if (!bone) throw unknown('bone', name, skeleton.data.bones.map(b => b.name));
  return bone;
}

/** A world point from [x, y] or { bone, point: 'origin' | 'tip', offset: [dx, dy] }. */
export function worldPoint(skeleton, target) {
  if (Array.isArray(target) && target.length === 2 && target.every(Number.isFinite)) return target;
  if (target && typeof target === 'object' && target.bone) {
    const b = findBone(skeleton, target.bone), [dx, dy] = target.offset ?? [0, 0];
    const tip = target.point === 'tip' ? b.data.length : 0;
    return [b.worldX + b.a * tip + dx, b.worldY + b.c * tip + dy];
  }
  throw new Fail(`A target is [x, y] in world units or {"bone": name, "point": "origin"|"tip", "offset": [dx, dy]}; got ${JSON.stringify(target)}`);
}

function pointOf(bone, point) {
  const along = point === 'tip' ? bone.data.length : 0;
  return [bone.worldX + bone.a * along, bone.worldY + bone.c * along];
}

/** +1 when turning the bone's local rotation up turns it counter-clockwise in the world, -1 when mirrored. */
function turnSign(skeleton, bone) {
  const p = bone.parent;
  const det = p ? p.a * p.d - p.b * p.c : skeleton.scaleX * skeleton.scaleY;
  return det < 0 ? -1 : 1;
}

function guardIk(skeleton, bones) {
  for (const c of skeleton.ikConstraints) {
    if (!c.active || c.mix <= 0) continue;
    const hit = bones.find(b => c.bones.includes(b));
    if (hit) throw new Fail(`Bone "${hit.data.name}" is driven by IK constraint "${c.data.name}", so turning it has no effect. Move the IK target instead: {"op": "place", "bone": "${c.target.data.name}", "to": [x, y]}`);
  }
}

/**
 * Turn the bones of `chain` (parent first) so that `point` of bone `end` lands on the target.
 * bend: '+' or '-' picks the side a two-bone limb bends to (counter-clockwise or clockwise at the middle joint).
 * Returns { error, rotations: {bone: local rotation} }.
 */
export function reach(skeleton, { chain, end, point = 'origin', target, bend, tolerance = 0.05, start }) {
  const bones = chain.map(n => findBone(skeleton, n));
  const tipBone = findBone(skeleton, end);
  for (let i = 1; i < bones.length; i++) {
    let p = bones[i].parent;
    while (p && p !== bones[i - 1]) p = p.parent;
    if (!p) throw new Fail(`"${chain[i]}" is not below "${chain[i - 1]}" in the bone tree; list the chain from parent to child.`);
  }
  let p = tipBone;
  while (p && p !== bones[bones.length - 1]) p = p.parent;
  if (!p) throw new Fail(`"${end}" is not "${chain.at(-1)}" or below it.`);
  if (point === 'origin' && tipBone === bones[0] && bones.length === 1) throw new Fail(`Turning "${end}" cannot move its own origin. Reach with its tip ("point": "tip"), add its parent to the chain, or use "place".`);
  guardIk(skeleton, bones);
  const [tx, ty] = worldPoint(skeleton, target);
  if (start) for (const b of bones) if (start[b.data.name] !== undefined) b.rotation = start[b.data.name];

  let error = Infinity;
  const miss = () => { refresh(skeleton); const [ex, ey] = pointOf(tipBone, point); return Math.hypot(ex - tx, ey - ty); };
  if (bones.length === 2) {
    // a two-bone limb has an exact answer (a triangle), and a choice: which way the middle joint bends
    refresh(skeleton);
    const [sx, sy] = [bones[0].worldX, bones[0].worldY], [mx, my] = pointOf(bones[1], 'origin'), [ex, ey] = pointOf(tipBone, point);
    const l1 = Math.hypot(mx - sx, my - sy), l2 = Math.hypot(ex - mx, ey - my);
    if (l1 > 1e-6 && l2 > 1e-6) {
      const cross = (mx - sx) * (ey - my) - (my - sy) * (ex - mx);
      const side = bend === '+' ? 1 : bend === '-' ? -1 : cross < 0 ? -1 : 1;      // unsaid: the way it bends now
      const d = Math.min(l1 + l2, Math.max(Math.abs(l1 - l2), Math.hypot(tx - sx, ty - sy)));
      const base = Math.atan2(ty - sy, tx - sx);
      const corner = Math.acos(Math.max(-1, Math.min(1, (l1 * l1 + d * d - l2 * l2) / (2 * l1 * d || 1))));
      const upper = base - side * corner;                        // direction shoulder -> middle joint
      bones[0].rotation += wrap((upper - Math.atan2(my - sy, mx - sx)) * DEG) * turnSign(skeleton, bones[0]);
      refresh(skeleton);
      const [nx, ny] = pointOf(bones[1], 'origin'), [fx, fy] = pointOf(tipBone, point);
      const goalX = sx + d * Math.cos(base), goalY = sy + d * Math.sin(base);
      bones[1].rotation += wrap((Math.atan2(goalY - ny, goalX - nx) - Math.atan2(fy - ny, fx - nx)) * DEG) * turnSign(skeleton, bones[1]);
      error = miss();
      // exact unless the target is out of reach (then this is the closest the limb gets) or something else moves the bones
      if (error <= tolerance || Math.hypot(tx - sx, ty - sy) > l1 + l2 || Math.hypot(tx - sx, ty - sy) < Math.abs(l1 - l2)) {
        return { error, target: [tx, ty], rotations: Object.fromEntries(bones.map(b => [b.data.name, b.rotation])) };
      }
    }
  }

  for (let iteration = 0; iteration < 80; iteration++) {
    for (let i = bones.length - 1; i >= 0; i--) {
      const b = bones[i];
      refresh(skeleton);
      const [ex, ey] = pointOf(tipBone, point);
      if (Math.hypot(ex - b.worldX, ey - b.worldY) < 1e-6) continue;
      const turn = wrap((Math.atan2(ty - b.worldY, tx - b.worldX) - Math.atan2(ey - b.worldY, ex - b.worldX)) * DEG);
      b.rotation += turn * turnSign(skeleton, b);
    }
    refresh(skeleton);
    const [ex, ey] = pointOf(tipBone, point);
    error = Math.hypot(ex - tx, ey - ty);
    if (error <= tolerance) break;
  }
  return { error, target: [tx, ty], rotations: Object.fromEntries(bones.map(b => [b.data.name, b.rotation])) };
}

/** Turn one bone so that it points at the target (or, with `angle`, so that its world direction is that angle). */
export function aim(skeleton, { bone, target, angle }) {
  const b = findBone(skeleton, bone);
  guardIk(skeleton, [b]);
  let error = 0, goal = angle;
  for (let i = 0; i < 6; i++) {
    refresh(skeleton);
    if (angle === undefined) { const [tx, ty] = worldPoint(skeleton, target); goal = Math.atan2(ty - b.worldY, tx - b.worldX) * DEG; }
    error = wrap(goal - b.getWorldRotationX());
    if (Math.abs(error) < 0.005) break;
    b.rotation += error * turnSign(skeleton, b);
  }
  refresh(skeleton);
  return { error: Math.abs(wrap(goal - b.getWorldRotationX())), worldRotation: goal, rotations: { [bone]: b.rotation } };
}

/** Move one bone (by its own x and y) so that its origin is at the target. For IK targets, roots, props. */
export function place(skeleton, { bone, target }) {
  const b = findBone(skeleton, bone);
  const [tx, ty] = worldPoint(skeleton, target);
  let error = Infinity;
  for (let i = 0; i < 6; i++) {
    refresh(skeleton);
    error = Math.hypot(b.worldX - tx, b.worldY - ty);
    if (error < 0.005) break;
    // the world step, seen in the parent's space
    const dx = tx - b.worldX, dy = ty - b.worldY, p = b.parent;
    if (p) {
      const det = p.a * p.d - p.b * p.c;
      if (Math.abs(det) < 1e-9) throw new Fail(`The parent of "${bone}" is scaled to nothing here; it cannot be placed.`);
      b.x += (p.d * dx - p.b * dy) / det; b.y += (p.a * dy - p.c * dx) / det;
    } else { b.x += dx / skeleton.scaleX; b.y += dy / skeleton.scaleY; }
  }
  return { error, target: [tx, ty], position: { [bone]: [b.x, b.y] } };
}
