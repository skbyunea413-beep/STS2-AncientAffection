// Pictures for an agent to look at: one pose, a strip of a whole clip, ghosts of several moments in one frame,
// with optional bones, names, a world-unit grid and the path a bone travels. Also a catalogue of every drawing.
import path from 'node:path';
import fs from 'node:fs';
import { spawn } from 'node:child_process';
import { spine, Fail, unknown } from './load.mjs';
import { Playback, timeList, round } from './pose.mjs';
import { drawList, boundsOf, makeView, Image, paint, parseColor, textWidth, TEXT_HEIGHT } from './render.mjs';

const BACKGROUND = [58, 61, 66, 255];
const PLATE = [0, 0, 0, 170];

/** Names matching patterns ("arm_*", exact names, or "all"). */
export function pick(patterns, names, kind) {
  if (!patterns || patterns === true || patterns === 'all' || (Array.isArray(patterns) && patterns[0] === 'all')) return [...names];
  const out = [];
  for (const pattern of [].concat(patterns)) {
    if (pattern.includes('*')) {
      const re = new RegExp('^' + pattern.split('*').map(s => s.replace(/[.+?^${}()|[\]\\]/g, '\\$&')).join('.*') + '$');
      const hits = names.filter(n => re.test(n));
      if (!hits.length) throw new Fail(`No ${kind} matches "${pattern}".`);
      out.push(...hits);
    } else if (names.includes(pattern)) out.push(pattern);
    else throw unknown(kind, pattern, names);
  }
  return [...new Set(out)];
}

function niceStep(span, lines = 8) {
  const raw = span / lines, mag = 10 ** Math.floor(Math.log10(raw));
  for (const m of [1, 2, 2.5, 5, 10]) if (raw <= m * mag) return m * mag;
  return 10 * mag;
}

function snapshotBones(skeleton) {
  return skeleton.bones.map(b => ({
    name: b.data.name, x: b.worldX, y: b.worldY, tx: b.worldX + b.a * b.data.length, ty: b.worldY + b.c * b.data.length,
    length: b.data.length, active: b.active,
  }));
}

function drawGrid(image, view, step) {
  step ||= niceStep(Math.max(view.x1 - view.x0, view.y1 - view.y0));
  const X = x => (x - view.x0) * view.scale, Y = y => (view.y1 - y) * view.scale;
  for (let x = Math.ceil(view.x0 / step) * step; x <= view.x1; x += step) {
    image.rect(X(x), 0, X(x) + 1, image.height, Math.abs(x) < 1e-9 ? [255, 255, 255, 120] : [255, 255, 255, 38]);
    image.text(X(x) + 3, 2, String(round(x)), [210, 220, 235, 255]);
  }
  for (let y = Math.ceil(view.y0 / step) * step; y <= view.y1; y += step) {
    image.rect(0, Y(y), image.width, Y(y) + 1, Math.abs(y) < 1e-9 ? [255, 255, 255, 120] : [255, 255, 255, 38]);
    image.text(3, Y(y) + 2, String(round(y)), [210, 220, 235, 255]);
  }
  return step;
}

function drawBones(image, view, bones, shown, labelled) {
  const X = x => (x - view.x0) * view.scale, Y = y => (view.y1 - y) * view.scale;
  const placed = [];
  for (const b of bones) {
    if (!shown.has(b.name) || !b.active) continue;
    const strong = labelled.has(b.name);
    const color = strong ? [255, 214, 64, 255] : [120, 220, 255, 200];
    if (b.length > 0) image.line(X(b.x), Y(b.y), X(b.tx), Y(b.ty), color, strong ? 2.2 : 1.4);
    image.circle(X(b.x), Y(b.y), strong ? 3.5 : 2.2, [20, 20, 20, 255]);
    image.circle(X(b.x), Y(b.y), strong ? 2.5 : 1.4, color);
  }
  for (const b of bones) {
    if (!labelled.has(b.name) || !b.active) continue;
    const w = textWidth(b.name) + 4, h = TEXT_HEIGHT + 2;
    let lx = X(b.x) + 7, ly = Y(b.y) - h / 2;
    lx = Math.max(2, Math.min(image.width - w - 2, lx));
    for (let tries = 0; tries < 40 && placed.some(p => lx < p[0] + p[2] && lx + w > p[0] && ly < p[1] + h && ly + h > p[1]); tries++) ly += h;
    ly = Math.max(1, Math.min(image.height - h - 1, ly));
    placed.push([lx, ly, w]);
    if (Math.abs(ly + h / 2 - Y(b.y)) > h) image.line(X(b.x), Y(b.y), lx, ly + h / 2, [255, 214, 64, 150], 1);
    image.text(lx + 2, ly + 1, b.name, [255, 236, 150, 255], PLATE);
  }
}

function drawTrails(image, view, trails, now) {
  const X = x => (x - view.x0) * view.scale, Y = y => (view.y1 - y) * view.scale;
  for (const trail of trails) {
    const p = trail.points;
    for (let i = 1; i < p.length; i++) {
      const k = i / (p.length - 1);
      image.line(X(p[i - 1][1]), Y(p[i - 1][2]), X(p[i][1]), Y(p[i][2]), [80 + 175 * k, 200 - 120 * k, 255 - 200 * k, 230], 1.6);
    }
    for (const q of p) image.circle(X(q[1]), Y(q[2]), 1.3, [255, 255, 255, 200]);
    if (now != null) {
      const near = p.reduce((best, q) => Math.abs(q[0] - now) < Math.abs(best[0] - now) ? q : best, p[0]);
      image.circle(X(near[1]), Y(near[2]), 4.5, [255, 60, 60, 255], 2);
    }
  }
}

function drawOutlines(image, view, items, names) {
  const X = x => (x - view.x0) * view.scale, Y = y => (view.y1 - y) * view.scale;
  for (const item of items) {
    if (!names.has(item.slot)) continue;
    const v = item.verts, t = item.tris;
    for (let i = 0; i < t.length; i += 3) {
      const pts = [];
      for (let k = 0; k < 3; k++) pts.push(X(v[t[i + k] * 2]), Y(v[t[i + k] * 2 + 1]));
      image.polygon(pts, [255, 90, 220, 200], 1);
    }
  }
}

/**
 * options: anim, skin, loop, physics, layers, tweaks (see Playback); time | times | frames | fps, from, to;
 *   out (png), size (longest side of one frame, px), scale (px per unit), view [x0, y0, x1, y1], bg,
 *   bones (patterns | true), labels (patterns | true), grid (true | step), trail (bone patterns), outline (slot patterns),
 *   highlight (slot patterns: others are dimmed), only (slot patterns), onion (bool), cols, separate (bool), caption (default true).
 */
export function render(rig, options) {
  const playback = new Playback(rig, options);
  const boneNames = rig.data.bones.map(b => b.name), slotNames = rig.data.slots.map(s => s.name);
  const times = timeList(options, playback.duration);
  const shown = new Set(options.bones ? pick(options.bones, boneNames, 'bone') : []);
  const labelled = new Set(options.labels ? pick(options.labels, boneNames, 'bone') : []);
  for (const n of labelled) shown.add(n);
  const trailBones = options.trail ? pick(options.trail, boneNames, 'bone') : [];
  const outline = new Set(options.outline ? pick(options.outline, slotNames, 'slot') : []);
  const paintOptions = {
    only: options.only ? new Set(pick(options.only, slotNames, 'slot')) : null,
    dim: options.highlight ? new Set(pick(options.highlight, slotNames, 'slot')) : null,
  };

  // the path of the trail bones over the whole span, 30 samples a second
  const trails = trailBones.map(name => ({ bone: name, points: [] }));
  if (trails.length) {
    const start = options.from ?? Math.min(...times), end = options.to ?? (times.length > 1 ? Math.max(...times) : playback.duration);
    for (let t = start; t <= end + 1e-9; t += 1 / 30) {
      const sk = playback.seek(t);
      for (const trail of trails) { const b = sk.findBone(trail.bone); trail.points.push([t, b.worldX, b.worldY]); }
    }
  }

  const frames = [];
  const bounds = [Infinity, Infinity, -Infinity, -Infinity];
  for (const time of [...times].sort((a, b) => a - b)) {
    const skeleton = playback.seek(time);
    const items = drawList(skeleton);
    boundsOf(paintOptions.only ? items.filter(i => paintOptions.only.has(i.slot)) : items, bounds);
    frames.push({ time, items, bones: shown.size ? snapshotBones(skeleton) : null });
  }
  for (const trail of trails) for (const [, x, y] of trail.points) {
    bounds[0] = Math.min(bounds[0], x); bounds[1] = Math.min(bounds[1], y); bounds[2] = Math.max(bounds[2], x); bounds[3] = Math.max(bounds[3], y);
  }
  const many = frames.length > 1 && !options.onion;
  const view = options.view
    ? makeView(options.view, { scale: options.scale, fit: options.size ?? (many ? 300 : 640), pad: 0 })
    : makeView(bounds, { scale: options.scale, fit: options.size ?? (many ? 300 : 640) });
  const bg = parseColor(options.bg, BACKGROUND);
  const samples = view.width * view.height > 1500 * 1500 ? 1 : 2;

  const decorate = (image, frame) => {
    let step = null;
    if (options.grid) step = drawGrid(image, view, options.grid === true ? 0 : Number(options.grid));
    if (outline.size) drawOutlines(image, view, frame.items, outline);
    if (trails.length) drawTrails(image, view, trails, options.onion ? null : frame.time);
    if (frame.bones) drawBones(image, view, frame.bones, shown, labelled);
    return step;
  };
  const body = frame => {
    const image = new Image(view.width * samples, view.height * samples);
    paint(image, frame.items, view, samples, paintOptions);
    return image.shrink(samples);
  };

  const out = path.resolve(options.out ?? 'render.png');
  fs.mkdirSync(path.dirname(out), { recursive: true });
  const result = {
    animation: options.anim ?? null, duration: round(playback.duration, 4),
    view: { x0: round(view.x0), y0: round(view.y0), x1: round(view.x1), y1: round(view.y1), pixelsPerUnit: round(view.scale, 4) },
    note: 'world x = x0 + px / pixelsPerUnit, world y = y1 - py / pixelsPerUnit (inside one frame)',
  };
  if (rig.missing.length) result.missingPictures = rig.missing;
  let gridStep = null;

  if (options.onion && frames.length > 1) {
    const image = new Image(view.width, view.height);
    frames.forEach((frame, i) => {
      const ghost = body(frame), k = 0.3 + 0.7 * i / (frames.length - 1);
      if (i < frames.length - 1) for (let j = 0; j < ghost.data.length; j++) ghost.data[j] *= k;
      image.paste(ghost, 0, 0);
    });
    image.backdrop(bg);
    gridStep = decorate(image, frames[frames.length - 1]);
    image.text(6, image.height - TEXT_HEIGHT - 5, `${options.anim ?? 'setup'}  ghosts at ${frames.map(f => round(f.time)).join(', ')} s (latest is solid)`, [255, 255, 255, 255], PLATE);
    result.files = [image.save(out)]; result.size = [image.width, image.height]; result.times = frames.map(f => round(f.time, 4));
  } else if (!many || options.separate) {
    result.files = []; result.times = [];
    frames.forEach((frame, i) => {
      const image = body(frame).backdrop(bg);
      gridStep = decorate(image, frame);
      if (options.caption !== false) image.text(6, image.height - TEXT_HEIGHT - 5, `${options.anim ?? 'setup pose'}  t=${round(frame.time, 3)}`, [255, 255, 255, 255], PLATE);
      const file = many ? out.replace(/\.png$/i, '') + `_${String(i).padStart(3, '0')}.png` : out;
      result.files.push(image.save(file)); result.times.push(round(frame.time, 4)); result.size = [image.width, image.height];
    });
  } else {
    const cols = options.cols ?? Math.min(frames.length, Math.max(1, Math.round(Math.sqrt(frames.length * view.height / view.width * 1.6))));
    const rows = Math.ceil(frames.length / cols), gap = 4;
    const sheet = new Image(cols * view.width + (cols + 1) * gap, rows * view.height + (rows + 1) * gap).fill([20, 21, 24, 255]);
    frames.forEach((frame, i) => {
      const image = body(frame).backdrop(bg);
      gridStep = decorate(image, frame);
      image.text(5, 4, `#${i}  t=${round(frame.time, 3)}`, [255, 255, 255, 255], PLATE);
      sheet.paste(image, gap + (i % cols) * (view.width + gap), gap + Math.floor(i / cols) * (view.height + gap));
    });
    result.files = [sheet.save(out)]; result.size = [sheet.width, sheet.height];
    result.sheet = { columns: cols, rows, cell: [view.width, view.height], gap, order: 'left to right, top to bottom' };
    result.times = frames.map(f => round(f.time, 4));
  }
  if (gridStep) result.gridStep = gridStep;
  if (trails.length) result.trails = trails.map(t => ({
    bone: t.bone, from: t.points[0].map(v => round(v)), to: t.points.at(-1).map(v => round(v)),
    travelled: round(t.points.reduce((sum, p, i) => i ? sum + Math.hypot(p[1] - t.points[i - 1][1], p[2] - t.points[i - 1][2]) : 0, 0)),
  }));
  return result;
}

/** A catalogue: every drawing of every slot, alone, with its slot / attachment / bone names. Back to front. */
export function parts(rig, options) {
  const data = rig.data;
  const skeleton = new spine.Skeleton(data);
  skeleton.setToSetupPose();
  skeleton.updateWorldTransform(spine.Physics.none);
  const wanted = options.slots ? new Set(pick(options.slots, data.slots.map(s => s.name), 'slot')) : null;
  const entries = [];
  for (const slot of skeleton.slots) {
    if (wanted && !wanted.has(slot.data.name)) continue;
    const seen = new Set();
    for (const skin of data.skins) {
      for (const entry of skin.getAttachments()) {
        if (entry.slotIndex !== slot.data.index || seen.has(entry.name)) continue;
        if (!(entry.attachment instanceof spine.RegionAttachment || entry.attachment instanceof spine.MeshAttachment)) continue;
        seen.add(entry.name);
        const before = slot.getAttachment();
        slot.setAttachment(entry.attachment);
        const item = drawList(skeleton).find(i => i.slot === slot.data.name);
        slot.setAttachment(before);
        if (!item) continue;
        entries.push({
          slot: slot.data.name, attachment: entry.name, bone: slot.bone.data.name, skin: skin.name,
          shownInSetup: slot.data.attachmentName === entry.name, kind: entry.attachment instanceof spine.MeshAttachment ? 'mesh' : 'region',
          item, bounds: boundsOf([item]),
        });
      }
    }
  }
  if (!entries.length) throw new Fail('No drawings found (no skins with region or mesh attachments).');
  const cell = options.cell ?? 132, textH = TEXT_HEIGHT * 3 + 8, gap = 4;
  const cols = options.cols ?? Math.max(1, Math.min(entries.length, Math.floor((options.width ?? 1100) / (cell + gap))));
  const rows = Math.ceil(entries.length / cols);
  const sheet = new Image(cols * (cell + gap) + gap, rows * (cell + textH + gap) + gap).fill([20, 21, 24, 255]);
  const bg = parseColor(options.bg, BACKGROUND);
  entries.forEach((entry, i) => {
    const view = makeView(entry.bounds, { fit: cell, pad: 0.04 });
    const image = new Image(view.width * 2, view.height * 2);
    paint(image, [{ ...entry.item, light: [1, 1, 1, 1], blend: 0 }], view, 2);
    const tile = new Image(cell, cell + textH).fill(bg);
    tile.paste(image.shrink(2), Math.floor((cell - view.width) / 2), Math.floor((cell - view.height) / 2));
    const clip = s => { while (textWidth(s) > cell - 4 && s.length > 3) s = s.slice(0, -2); return s; };
    tile.rect(0, cell, cell, cell + textH, [0, 0, 0, 150]);
    tile.text(3, cell + 2, clip(`${i} ${entry.slot}`), entry.shownInSetup ? [255, 255, 255, 255] : [255, 200, 120, 255]);
    tile.text(3, cell + 2 + TEXT_HEIGHT, clip(entry.attachment === entry.slot ? `(${entry.kind})` : `> ${entry.attachment}`), [190, 225, 255, 255]);
    tile.text(3, cell + 2 + TEXT_HEIGHT * 2, clip(`bone ${entry.bone}`), [170, 170, 170, 255]);
    sheet.paste(tile, gap + (i % cols) * (cell + gap), gap + Math.floor(i / cols) * (cell + textH + gap));
  });
  const out = path.resolve(options.out ?? 'parts.png');
  fs.mkdirSync(path.dirname(out), { recursive: true });
  return {
    files: [sheet.save(out)], size: [sheet.width, sheet.height],
    legend: 'tiles are back to front; white title = shown in the setup pose, orange = an alternative drawing of that slot',
    parts: entries.map((e, i) => ({
      index: i, slot: e.slot, attachment: e.attachment, bone: e.bone, kind: e.kind, shownInSetup: e.shownInSetup,
      ...(data.skins.length > 1 ? { skin: e.skin } : {}),
      size: [round(e.bounds[2] - e.bounds[0], 0), round(e.bounds[3] - e.bounds[1], 0)],
    })),
  };
}

/**
 * A video for a person to watch (agents look at strips): frames go straight to ffmpeg.
 * options: as render, plus fps (30), repeat (times to play the span), out (.mp4, .gif or .webm).
 */
export async function video(rig, options) {
  const playback = new Playback(rig, options);
  const fps = options.fps ?? 30, start = options.from ?? 0, end = options.to ?? playback.duration;
  if (!(end > start)) throw new Fail('Nothing to film: the span has no length (give --anim, or --from and --to).');
  const count = Math.max(1, Math.round((end - start) * (options.repeat ?? 1) * fps));
  const boneNames = rig.data.bones.map(b => b.name);
  const shown = new Set(options.bones ? pick(options.bones, boneNames, 'bone') : []);
  const labelled = new Set(options.labels ? pick(options.labels, boneNames, 'bone') : []);
  for (const n of labelled) shown.add(n);
  const frames = [], bounds = [Infinity, Infinity, -Infinity, -Infinity];
  for (let i = 0; i < count; i++) {
    const skeleton = playback.seek(start + i / fps);
    const items = drawList(skeleton);
    boundsOf(items, bounds);
    frames.push({ time: start + i / fps, items, bones: shown.size ? snapshotBones(skeleton) : null });
  }
  const view = options.view ? makeView(options.view, { scale: options.scale, fit: options.size ?? 480, pad: 0 }) : makeView(bounds, { scale: options.scale, fit: options.size ?? 480 });
  view.width += view.width % 2; view.height += view.height % 2;                // video codecs want even sizes
  const out = path.resolve(options.out ?? 'video.mp4'), ext = path.extname(out).toLowerCase();
  fs.mkdirSync(path.dirname(out), { recursive: true });
  const codec = ext === '.gif' ? ['-vf', 'split[a][b];[a]palettegen[p];[b][p]paletteuse']
    : ext === '.webm' ? ['-c:v', 'libvpx-vp9', '-pix_fmt', 'yuv420p', '-crf', '30', '-b:v', '0']
    : ['-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-crf', '18', '-movflags', '+faststart'];
  const ffmpeg = spawn(process.env.FFMPEG ?? 'ffmpeg', ['-y', '-loglevel', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgba', '-s', `${view.width}x${view.height}`, '-r', String(fps), '-i', '-', ...codec, out], { stdio: ['pipe', 'ignore', 'pipe'], windowsHide: true });
  let errors = '';
  ffmpeg.stderr.on('data', chunk => { errors += chunk; });
  const done = new Promise((resolve, reject) => {
    ffmpeg.on('error', error => reject(new Fail(`Could not start ffmpeg (${error.message}). Install it or set FFMPEG to its path; "render" strips need no ffmpeg.`)));
    ffmpeg.on('close', code => code === 0 ? resolve() : reject(new Fail(`ffmpeg failed: ${errors.trim().split('\n').slice(-3).join(' | ')}`)));
  });
  ffmpeg.stdin.on('error', () => {});                                          // the close handler reports it
  const bg = parseColor(options.bg, BACKGROUND);
  if (bg[3] !== 255) bg[3] = 255;
  for (const frame of frames) {
    const image = new Image(view.width * 2, view.height * 2);
    paint(image, frame.items, view, 2);
    const small = image.shrink(2).backdrop(bg);
    if (options.grid) drawGrid(small, view, options.grid === true ? 0 : Number(options.grid));
    if (frame.bones) drawBones(small, view, frame.bones, shown, labelled);
    if (options.caption !== false) small.text(6, small.height - TEXT_HEIGHT - 5, `${options.anim ?? 'setup pose'}  t=${round(frame.time % (playback.duration || Infinity), 2).toFixed(2)}`, [255, 255, 255, 255], PLATE);
    if (!ffmpeg.stdin.write(Buffer.from(small.data.buffer, small.data.byteOffset, small.data.byteLength))) await new Promise(resolve => ffmpeg.stdin.once('drain', resolve));
  }
  ffmpeg.stdin.end();
  await done;
  return { files: [out], size: [view.width, view.height], frames: count, fps, seconds: round(count / fps, 3), animation: options.anim ?? null };
}
