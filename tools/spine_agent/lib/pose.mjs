// Putting a rig in a pose: the official runtime plays the clip (constraints and physics included) up to a time.
import { spine, Fail, unknown } from './load.mjs';

export const BONE_FIELDS = ['rotation', 'x', 'y', 'scaleX', 'scaleY', 'shearX', 'shearY'];

/**
 * options: anim (name or null for the setup pose), loop (default: the name ends with "loop"), skin,
 *   physics ('sim' = simulated from time 0 in 1/60 s steps, 'none' = physics constraints off),
 *   layers [{anim, loop, track, start}] (more clips on higher tracks, e.g. a gesture over an idle),
 *   tweaks [{bone, field, value, add}] (local changes applied on top of the clip every step: "what if" poses).
 */
export class Playback {
  constructor(rig, options = {}) {
    this.rig = rig;
    this.options = options;
    const data = rig.data;
    this.skeleton = new spine.Skeleton(data);
    if (options.skin) {
      if (!data.findSkin(options.skin)) throw unknown('skin', options.skin, data.skins.map(s => s.name));
      this.skeleton.setSkinByName(options.skin);
    }
    this.state = new spine.AnimationState(new spine.AnimationStateData(data));
    this.tracks = [];
    if (options.anim) this.tracks.push({ anim: options.anim, loop: options.loop, track: 0, start: 0 });
    for (const layer of options.layers ?? []) this.tracks.push({ track: this.tracks.length, start: 0, ...layer });
    for (const t of this.tracks) {
      t.animation = data.findAnimation(t.anim);
      if (!t.animation) throw unknown('animation', t.anim, data.animations.map(a => a.name));
      t.loop ??= /loop$/i.test(t.anim);
    }
    this.duration = Math.max(0, ...this.tracks.map(t => t.start + t.animation.duration));
    this.tweaks = (options.tweaks ?? []).map(tweak => {
      const bone = this.skeleton.findBone(tweak.bone);
      if (!bone) throw unknown('bone', tweak.bone, data.bones.map(b => b.name));
      if (!BONE_FIELDS.includes(tweak.field)) throw new Fail(`Unknown bone field "${tweak.field}". Use one of: ${BONE_FIELDS.join(', ')}`);
      return { ...tweak, bone };
    });
    this.physics = options.physics === 'none' ? spine.Physics.none : spine.Physics.update;
    this.step = options.step ?? 1 / 60;
    this.reset();
  }

  reset() {
    const { skeleton, state } = this;
    skeleton.setToSetupPose();
    for (const tweak of this.tweaks) tweak.base = undefined;
    state.clearTracks();
    this.pending = this.tracks.filter(t => t.start > 0);
    for (const t of this.tracks) if (t.start <= 0) this.begin(t);
    this.time = 0;
    this.pose();
    skeleton.updateWorldTransform(this.physics === spine.Physics.none ? spine.Physics.none : spine.Physics.reset);
  }

  begin(t) {
    const entry = this.state.setAnimationWith(t.track, t.animation, t.loop);
    if (t.add) entry.mixBlend = spine.MixBlend.add;                // keys are added to the tracks below instead of replacing them
  }

  pose() {
    // a value no key touches stays as it was left, so take the last tweak off before putting it on again
    for (const tweak of this.tweaks) if (tweak.base !== undefined) tweak.bone[tweak.field] = tweak.base;
    this.state.apply(this.skeleton);
    for (const tweak of this.tweaks) {
      tweak.base = tweak.bone[tweak.field];
      tweak.bone[tweak.field] = tweak.add ? tweak.base + tweak.value : tweak.value;
    }
  }

  /** Move to `time` seconds. Going backwards replays from the start (physics has a history). */
  seek(time) {
    // A hair past the asked time: the runtime stores key times as 32-bit floats, so "exactly at a key" can fall just
    // before it, and a stepped or first key would then show the pose from before the key.
    time += 2e-6 + time * 1e-6;
    if (time < this.time - 1e-9) this.reset();
    const { skeleton, state } = this;
    while (this.time < time - 1e-9) {
      let delta = Math.min(this.physics === spine.Physics.none && !this.pending.length ? Infinity : this.step, time - this.time);
      for (const t of this.pending) if (t.start > this.time + 1e-9) delta = Math.min(delta, t.start - this.time);
      state.update(delta);
      this.time += delta;
      this.pending = this.pending.filter(t => {
        if (t.start > this.time + 1e-9) return true;
        this.begin(t);
        return false;
      });
      this.pose();
      skeleton.update(delta);
      skeleton.updateWorldTransform(this.physics);
    }
    return skeleton;
  }
}

export function round(value, digits = 2) {
  const f = 10 ** digits;
  return Math.round(value * f) / f;
}

/** One bone, measured: where it is in the world and what its own (local) values are. */
export function measureBone(bone, digits = 2) {
  const r = v => round(v, digits);
  const length = bone.data.length;
  return {
    name: bone.data.name,
    parent: bone.parent?.data.name ?? null,
    world: {
      x: r(bone.worldX), y: r(bone.worldY), rotation: r(bone.getWorldRotationX()),
      scaleX: r(bone.getWorldScaleX(), 3), scaleY: r(bone.getWorldScaleY(), 3),
      tipX: r(bone.worldX + bone.a * length), tipY: r(bone.worldY + bone.c * length),
    },
    // "local" is what the keys say; "applied" is what it ended up as after IK, transform and physics constraints
    local: { rotation: r(bone.rotation), x: r(bone.x), y: r(bone.y), scaleX: r(bone.scaleX, 3), scaleY: r(bone.scaleY, 3) },
    applied: { rotation: r(bone.arotation), x: r(bone.ax), y: r(bone.ay), scaleX: r(bone.ascaleX, 3), scaleY: r(bone.ascaleY, 3) },
    length: r(length),
    ...(bone.active ? {} : { active: false }),
  };
}

/** Times to look at: explicit list, or evenly spread over [from, to]. */
export function timeList({ time, times, frames, fps, from, to }, duration) {
  if (times?.length) return times;
  if (time != null) return [time];
  const start = from ?? 0, end = to ?? duration;
  if (fps) {
    const out = [];
    for (let i = 0; start + i / fps <= end + 1e-9; i++) out.push(start + i / fps);
    return out;
  }
  if (frames && frames > 1) return Array.from({ length: frames }, (_, i) => start + (end - start) * i / (frames - 1));
  return [start];
}
