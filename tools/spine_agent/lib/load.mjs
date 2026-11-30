// Loading a rig: Spine JSON or binary .skel, with pictures from an atlas, a folder of loose PNGs, or none at all.
// Nothing here needs the Spine editor.
import fs from 'node:fs';
import path from 'node:path';
import { PNG } from 'pngjs';
import * as spine from '@esotericsoftware/spine-core';

export { spine };
export const RUNTIME = '4.2';

export class Fail extends Error {}                    // a mistake in the request; printed without a stack

/** A picture decoded on first use, kept as premultiplied RGBA. */
class Picture {
  constructor(file, premultiplied) { this.file = file; this.premultiplied = premultiplied; this.pixels = null; }
  load() {
    if (this.pixels) return this;
    const png = PNG.sync.read(fs.readFileSync(this.file));
    const d = png.data;
    if (!this.premultiplied) {
      for (let i = 0; i < d.length; i += 4) {
        const a = d[i + 3];
        if (a === 255) continue;
        d[i] = (d[i] * a + 127) / 255 | 0; d[i + 1] = (d[i + 1] * a + 127) / 255 | 0; d[i + 2] = (d[i + 2] * a + 127) / 255 | 0;
      }
    }
    this.width = png.width; this.height = png.height; this.pixels = d;
    return this;
  }
}

class Tex extends spine.Texture {
  setFilters() {} setWraps() {} dispose() {}
}

export function pngSize(file) {
  const fd = fs.openSync(file, 'r');
  try {
    const head = Buffer.alloc(24);
    fs.readSync(fd, head, 0, 24, 0);
    if (head.readUInt32BE(0) !== 0x89504e47) throw new Fail(`Not a PNG: ${file}`);
    return { width: head.readUInt32BE(16), height: head.readUInt32BE(20) };
  } finally { fs.closeSync(fd); }
}

/** Finds pictures for attachments: atlas region first, then a loose PNG, then a placeholder that is drawn as a box. */
class PictureLoader {
  constructor(atlases, imagesDir) {
    this.atlases = atlases; this.imagesDir = imagesDir; this.loose = new Map(); this.missing = new Set();
  }
  region(regionPath) {
    for (const atlas of this.atlases) {
      const found = atlas.findRegion(regionPath);
      if (found) return found;
    }
    if (this.loose.has(regionPath)) return this.loose.get(regionPath);
    const region = new spine.TextureRegion();
    region.u = 0; region.v = 0; region.u2 = 1; region.v2 = 1;
    const file = this.imagesDir && path.join(this.imagesDir, regionPath + '.png');
    if (file && fs.existsSync(file)) {
      const size = pngSize(file);
      region.width = region.originalWidth = size.width; region.height = region.originalHeight = size.height;
      region.texture = new Tex(new Picture(file, false));
    } else {
      region.width = region.originalWidth = 1; region.height = region.originalHeight = 1;
      region.texture = null;                          // the renderer draws a flat box for it
      this.missing.add(regionPath);
    }
    this.loose.set(regionPath, region);
    return region;
  }
  attach(attachment, regionPath, sequence) {
    if (sequence) {
      for (let i = 0; i < sequence.regions.length; i++) sequence.regions[i] = this.region(sequence.getPath(regionPath, i));
    } else attachment.region = this.region(regionPath);
    return attachment;
  }
  newRegionAttachment(skin, name, p, sequence) { return this.attach(new spine.RegionAttachment(name, p), p, sequence); }
  newMeshAttachment(skin, name, p, sequence) { return this.attach(new spine.MeshAttachment(name, p), p, sequence); }
  newBoundingBoxAttachment(skin, name) { return new spine.BoundingBoxAttachment(name); }
  newPathAttachment(skin, name) { return new spine.PathAttachment(name); }
  newPointAttachment(skin, name) { return new spine.PointAttachment(name); }
  newClippingAttachment(skin, name) { return new spine.ClippingAttachment(name); }
}

function readAtlas(file) {
  const atlas = new spine.TextureAtlas(fs.readFileSync(file, 'utf8'));
  for (const page of atlas.pages) {
    const image = path.join(path.dirname(file), page.name);
    if (!fs.existsSync(image)) throw new Fail(`Atlas page image not found: ${image}`);
    page.setTexture(new Tex(new Picture(image, page.pma)));
  }
  return atlas;
}

/** The atlas with the rig's own name; failing that, every atlas in its folder (a rig may be spread over several). */
function findAtlases(file) {
  const dir = path.dirname(file);
  const same = path.join(dir, path.basename(file, path.extname(file)) + '.atlas');
  if (fs.existsSync(same)) return [same];
  return fs.readdirSync(dir).filter(n => n.endsWith('.atlas')).sort().map(n => path.join(dir, n));
}

function findImages(file, json) {
  const dir = path.dirname(file);
  const named = json?.skeleton?.images;
  for (const candidate of [named && path.resolve(dir, named), path.join(dir, 'images')]) {
    if (candidate && fs.existsSync(candidate) && fs.statSync(candidate).isDirectory()) return candidate;
  }
  return null;
}

function checkVersion(version, file) {
  if (!version) throw new Fail(`${file}: no Spine version in the data (is it a complete skeleton export?)`);
  if (!version.startsWith(RUNTIME + '.')) {
    throw new Fail(`${file} is Spine ${version}; this tool reads ${RUNTIME}.x data. Re-export it from Spine ${RUNTIME} (spine-agent editor export).`);
  }
}

/**
 * Load a rig. `file` is a .json or .skel; options: atlas (file), images (folder), noImages.
 * Returns { file, kind, json (for .json), data (SkeletonData), version, pictures: 'atlas' | 'images' | 'none', missing }.
 */
export function loadRig(file, options = {}) {
  file = path.resolve(file);
  if (!fs.existsSync(file)) throw new Fail(`File not found: ${file}`);
  const ext = path.extname(file).toLowerCase();
  if (ext === '.atlas') {
    const base = file.slice(0, -6);
    const partner = ['.skel', '.json'].map(e => base + e).find(fs.existsSync);
    if (!partner) throw new Fail(`No .skel or .json next to ${file}`);
    return loadRig(partner, { ...options, atlas: file });
  }
  if (ext === '.spine') throw new Fail(`${file} is an editor project. Export it first: spine-agent editor export "${file}" out.json`);
  let json = null;
  if (ext === '.json') json = readJson(file);
  else if (ext !== '.skel') throw new Fail(`Expected a .json or .skel file: ${file}`);
  return buildRig(file, json, options);
}

/** Build runtime data from an (edited) JSON document, finding pictures the way loadRig does for `file`. */
export function buildRig(file, json, options = {}) {
  let atlasFiles = [], imagesDir = null;
  if (!options.noImages) {
    imagesDir = options.images ? path.resolve(options.images) : null;
    if (imagesDir && !fs.existsSync(imagesDir)) throw new Fail(`Images folder not found: ${imagesDir}`);
    if (!imagesDir) {
      atlasFiles = options.atlas ? [path.resolve(options.atlas)] : findAtlases(file);
      if (!atlasFiles.length) imagesDir = findImages(file, json);
    }
  }
  const loader = new PictureLoader(atlasFiles.map(readAtlas), imagesDir);
  let data;
  if (json) {
    checkVersion(json.skeleton?.spine, file);
    data = new spine.SkeletonJson(loader).readSkeletonData(json);
  } else {
    try {
      data = new spine.SkeletonBinary(loader).readSkeletonData(new Uint8Array(fs.readFileSync(file)));
    } catch (error) {
      throw new Fail(`${file}: could not read the binary skeleton (${error.message}). It must be Spine ${RUNTIME}.x data.`);
    }
    checkVersion(data.version, file);
  }
  return {
    file, kind: json ? 'json' : 'skel', json, data, version: data.version,
    pictures: atlasFiles.length ? 'atlas' : imagesDir ? 'images' : 'none',
    picturesFrom: atlasFiles.length ? atlasFiles.join(', ') : imagesDir, missing: [...loader.missing].sort(),
  };
}

export function readJson(file) {
  const text = fs.readFileSync(file, 'utf8');
  try { return JSON.parse(text.charCodeAt(0) === 0xfeff ? text.slice(1) : text); }
  catch (error) { throw new Fail(`${file} is not valid JSON: ${error.message}`); }
}

/** Closest names, for "did you mean". */
export function suggest(name, names, limit = 5) {
  const lower = name.toLowerCase();
  const scored = names.map(n => {
    const m = n.toLowerCase();
    let score = m.includes(lower) || lower.includes(m) ? 0 : Math.min(editDistance(lower, m), ...m.split(/[_\-. ]/).filter(Boolean).map(part => editDistance(lower, part) + 0.5));
    return [score, n];
  }).filter(([s]) => s <= Math.max(2.5, lower.length / 2)).sort((a, b) => a[0] - b[0] || a[1].localeCompare(b[1]));
  return scored.slice(0, limit).map(([, n]) => n);
}

function editDistance(a, b) {
  const row = Array.from({ length: b.length + 1 }, (_, i) => i);
  for (let i = 1; i <= a.length; i++) {
    let prev = row[0]; row[0] = i;
    for (let j = 1; j <= b.length; j++) {
      const keep = row[j];
      row[j] = Math.min(row[j] + 1, row[j - 1] + 1, prev + (a[i - 1] === b[j - 1] ? 0 : 1));
      prev = keep;
    }
  }
  return row[b.length];
}

export function unknown(kind, name, names) {
  const near = suggest(String(name), names);
  return new Fail(`Unknown ${kind} "${name}".` + (near.length ? ` Did you mean: ${near.join(', ')}?` : ` There are ${names.length} ${kind}s; list them with "info".`));
}
