// A software renderer for Spine skeletons: textured triangles with tint, dark tint, blend modes and clipping.
// It exists so that an agent can look at any pose in a fraction of a second, with no editor and no GPU.
import fs from 'node:fs';
import { PNG } from 'pngjs';
import { spine } from './load.mjs';
import { FONT } from './font.mjs';

/** What the skeleton would draw right now, back to front, in world units (y up). */
export function drawList(skeleton) {
  const items = [];
  const clipper = new spine.SkeletonClipping();
  const quad = [0, 1, 2, 2, 3, 0];
  for (const slot of skeleton.drawOrder) {
    if (!slot.bone.active) { clipper.clipEndWithSlot(slot); continue; }
    const attachment = slot.getAttachment();
    let verts, uvs, tris, region, color;
    if (attachment instanceof spine.RegionAttachment) {
      verts = new Float32Array(8);
      attachment.computeWorldVertices(slot, verts, 0, 2);
      uvs = attachment.uvs; tris = quad; region = attachment.region; color = attachment.color;
    } else if (attachment instanceof spine.MeshAttachment) {
      verts = new Float32Array(attachment.worldVerticesLength);
      attachment.computeWorldVertices(slot, 0, attachment.worldVerticesLength, verts, 0, 2);
      uvs = attachment.uvs; tris = attachment.triangles; region = attachment.region; color = attachment.color;
    } else if (attachment instanceof spine.ClippingAttachment) {
      clipper.clipStart(slot, attachment);
      continue;
    } else { clipper.clipEndWithSlot(slot); continue; }
    const sk = skeleton.color, sc = slot.color;
    const alpha = sk.a * sc.a * color.a;
    const item = {
      slot: slot.data.name, attachment: attachment.name, bone: slot.bone.data.name,
      picture: region?.texture?.getImage() ?? null,
      light: [sk.r * sc.r * color.r, sk.g * sc.g * color.g, sk.b * sc.b * color.b, alpha],
      dark: slot.darkColor ? [slot.darkColor.r, slot.darkColor.g, slot.darkColor.b] : null,
      blend: slot.data.blendMode, verts, uvs, tris, outline: verts,
    };
    if (alpha > 0) {
      if (clipper.isClipping()) {
        clipper.clipTriangles(verts, tris, tris.length, uvs, spine.Color.WHITE, spine.Color.WHITE, false);
        const cv = clipper.clippedVertices, n = cv.length / 8;      // x, y, r, g, b, a, u, v
        item.verts = new Float32Array(n * 2); item.uvs = new Float32Array(n * 2);
        for (let i = 0; i < n; i++) {
          item.verts[i * 2] = cv[i * 8]; item.verts[i * 2 + 1] = cv[i * 8 + 1];
          item.uvs[i * 2] = cv[i * 8 + 6]; item.uvs[i * 2 + 1] = cv[i * 8 + 7];
        }
        item.tris = clipper.clippedTriangles.slice();
      }
      items.push(item);
    }
    clipper.clipEndWithSlot(slot);
  }
  clipper.clipEnd();
  return items;
}

export function boundsOf(items, into = null) {
  const b = into ?? [Infinity, Infinity, -Infinity, -Infinity];
  for (const item of items) {
    const v = item.verts;
    for (let i = 0; i < v.length; i += 2) {
      if (v[i] < b[0]) b[0] = v[i]; if (v[i] > b[2]) b[2] = v[i];
      if (v[i + 1] < b[1]) b[1] = v[i + 1]; if (v[i + 1] > b[3]) b[3] = v[i + 1];
    }
  }
  return b;
}

/** A camera: world rectangle [x0, y0, x1, y1] (y up) drawn at `scale` pixels per world unit. */
export function makeView(bounds, { scale, fit = 640, pad = 0.06, maxSize = 2400 } = {}) {
  let [x0, y0, x1, y1] = bounds;
  if (!isFinite(x0)) { x0 = -100; y0 = -100; x1 = 100; y1 = 100; }
  const margin = Math.max(x1 - x0, y1 - y0) * pad;
  x0 -= margin; y0 -= margin; x1 += margin; y1 += margin;
  if (!scale) scale = fit / Math.max(x1 - x0, y1 - y0);
  scale = Math.min(scale, maxSize / Math.max(x1 - x0, y1 - y0));
  return { x0, y0, x1, y1, scale, width: Math.max(1, Math.ceil((x1 - x0) * scale)), height: Math.max(1, Math.ceil((y1 - y0) * scale)) };
}

export class Image {
  /** Premultiplied RGBA. */
  constructor(width, height) {
    this.width = width; this.height = height; this.data = new Uint8ClampedArray(width * height * 4);
  }
  fill([r, g, b, a = 255]) {
    const d = this.data, pr = r * a / 255, pg = g * a / 255, pb = b * a / 255;
    for (let i = 0; i < d.length; i += 4) { d[i] = pr; d[i + 1] = pg; d[i + 2] = pb; d[i + 3] = a; }
    return this;
  }
  /** Put this image under everything already drawn: out = this over colour. */
  backdrop([r, g, b, a = 255]) {
    const d = this.data, pr = r * a / 255, pg = g * a / 255, pb = b * a / 255;
    for (let i = 0; i < d.length; i += 4) {
      const inv = 1 - d[i + 3] / 255;
      d[i] += pr * inv; d[i + 1] += pg * inv; d[i + 2] += pb * inv; d[i + 3] += a * inv;
    }
    return this;
  }
  paste(other, left, top) {
    for (let y = 0; y < other.height; y++) {
      const ty = top + y;
      if (ty < 0 || ty >= this.height) continue;
      for (let x = 0; x < other.width; x++) {
        const tx = left + x;
        if (tx < 0 || tx >= this.width) continue;
        const s = (y * other.width + x) * 4, t = (ty * this.width + tx) * 4;
        const inv = 1 - other.data[s + 3] / 255;
        for (let c = 0; c < 4; c++) this.data[t + c] = other.data[s + c] + this.data[t + c] * inv;
      }
    }
    return this;
  }
  /** Average blocks of n x n pixels. */
  shrink(n) {
    if (n === 1) return this;
    const out = new Image(Math.floor(this.width / n), Math.floor(this.height / n));
    const s = this.data, d = out.data, area = n * n;
    for (let y = 0; y < out.height; y++) for (let x = 0; x < out.width; x++) {
      let r = 0, g = 0, b = 0, a = 0;
      for (let j = 0; j < n; j++) {
        let i = ((y * n + j) * this.width + x * n) * 4;
        for (let k = 0; k < n; k++, i += 4) { r += s[i]; g += s[i + 1]; b += s[i + 2]; a += s[i + 3]; }
      }
      const o = (y * out.width + x) * 4;
      d[o] = r / area; d[o + 1] = g / area; d[o + 2] = b / area; d[o + 3] = a / area;
    }
    return out;
  }
  save(file) {
    const png = new PNG({ width: this.width, height: this.height });
    const s = this.data, d = png.data;
    for (let i = 0; i < s.length; i += 4) {
      const a = s[i + 3];
      if (a === 255 || a === 0) { d[i] = s[i]; d[i + 1] = s[i + 1]; d[i + 2] = s[i + 2]; }
      else { d[i] = Math.min(255, s[i] * 255 / a); d[i + 1] = Math.min(255, s[i + 1] * 255 / a); d[i + 2] = Math.min(255, s[i + 2] * 255 / a); }
      d[i + 3] = a;
    }
    fs.writeFileSync(file, PNG.sync.write(png, { colorType: 6, deflateLevel: 6 }));
    return file;
  }

  // ---- overlay drawing (anti-aliased by distance), colours are [r, g, b, a 0..255] ----
  dot(x, y, r, g, b, alpha) {
    if (x < 0 || y < 0 || x >= this.width || y >= this.height || alpha <= 0) return;
    const i = (y * this.width + x) * 4, d = this.data, inv = 1 - alpha;
    d[i] = r * alpha + d[i] * inv; d[i + 1] = g * alpha + d[i + 1] * inv; d[i + 2] = b * alpha + d[i + 2] * inv; d[i + 3] = 255 * alpha + d[i + 3] * inv;
  }
  rect(x0, y0, x1, y1, [r, g, b, a = 255]) {
    x0 = Math.max(0, Math.round(x0)); y0 = Math.max(0, Math.round(y0));
    x1 = Math.min(this.width, Math.round(x1)); y1 = Math.min(this.height, Math.round(y1));
    for (let y = y0; y < y1; y++) for (let x = x0; x < x1; x++) this.dot(x, y, r, g, b, a / 255);
  }
  line(x0, y0, x1, y1, [r, g, b, a = 255], width = 1) {
    const half = width / 2, dx = x1 - x0, dy = y1 - y0, len2 = dx * dx + dy * dy;
    const minX = Math.floor(Math.min(x0, x1) - half - 1), maxX = Math.ceil(Math.max(x0, x1) + half + 1);
    const minY = Math.floor(Math.min(y0, y1) - half - 1), maxY = Math.ceil(Math.max(y0, y1) + half + 1);
    for (let y = Math.max(0, minY); y <= Math.min(this.height - 1, maxY); y++) {
      for (let x = Math.max(0, minX); x <= Math.min(this.width - 1, maxX); x++) {
        const px = x + 0.5 - x0, py = y + 0.5 - y0;
        const t = len2 ? Math.max(0, Math.min(1, (px * dx + py * dy) / len2)) : 0;
        const dist = Math.hypot(px - t * dx, py - t * dy);
        this.dot(x, y, r, g, b, Math.max(0, Math.min(1, half + 0.5 - dist)) * a / 255);
      }
    }
  }
  circle(cx, cy, radius, [r, g, b, a = 255], width = 0) {
    const outer = radius + (width ? width / 2 : 0) + 1;
    for (let y = Math.max(0, Math.floor(cy - outer)); y <= Math.min(this.height - 1, Math.ceil(cy + outer)); y++) {
      for (let x = Math.max(0, Math.floor(cx - outer)); x <= Math.min(this.width - 1, Math.ceil(cx + outer)); x++) {
        const dist = Math.hypot(x + 0.5 - cx, y + 0.5 - cy);
        const cover = width ? width / 2 + 0.5 - Math.abs(dist - radius) : radius + 0.5 - dist;
        this.dot(x, y, r, g, b, Math.max(0, Math.min(1, cover)) * a / 255);
      }
    }
  }
  polygon(points, color, width = 1) {
    for (let i = 0; i < points.length; i += 2) {
      const j = (i + 2) % points.length;
      this.line(points[i], points[i + 1], points[j], points[j + 1], color, width);
    }
  }
  /** Text with its top-left corner at (x, y). plate: a colour for a box behind it. */
  text(x, y, string, [r, g, b, a = 255] = [255, 255, 255], plate = null) {
    x = Math.round(x); y = Math.round(y);
    if (plate) this.rect(x - 2, y - 1, x + textWidth(string) + 2, y + FONT.height + 1, plate);
    for (const ch of String(string)) {
      const glyph = FONT.glyphs[ch.charCodeAt(0)] ?? FONT.glyphs[63];
      for (let gy = 0; gy < FONT.height; gy++) for (let gx = 0; gx < glyph[1]; gx++) {
        const cover = FONT.alpha[gy * FONT.width + glyph[0] + gx];
        if (cover) this.dot(x + gx, y + gy, r, g, b, cover / 255 * a / 255);
      }
      x += glyph[1] - 1;
    }
  }
}

export function textWidth(string) {
  let w = 1;
  for (const ch of String(string)) w += (FONT.glyphs[ch.charCodeAt(0)] ?? FONT.glyphs[63])[1] - 1;
  return w;
}
export const TEXT_HEIGHT = FONT.height;

/** Draw a list onto an image through a view. samples: supersampling (the caller shrinks afterwards). */
export function paint(image, items, view, samples = 1, options = {}) {
  const s = view.scale * samples;
  for (const item of items) {
    if (options.only && !options.only.has(item.slot)) continue;
    const light = options.dim && !options.dim.has(item.slot) ? item.light.map((v, i) => i === 3 ? v * 0.25 : v) : item.light;
    const picture = item.picture?.load() ?? null;
    const { verts, uvs, tris } = item;
    for (let i = 0; i < tris.length; i += 3) {
      const a = tris[i] * 2, b = tris[i + 1] * 2, c = tris[i + 2] * 2;
      triangle(image, picture,
        (verts[a] - view.x0) * s, (view.y1 - verts[a + 1]) * s, uvs[a], uvs[a + 1],
        (verts[b] - view.x0) * s, (view.y1 - verts[b + 1]) * s, uvs[b], uvs[b + 1],
        (verts[c] - view.x0) * s, (view.y1 - verts[c + 1]) * s, uvs[c], uvs[c + 1],
        light, item.dark, item.blend, item.slot);
    }
  }
}

function hashColor(name) {
  let h = 2166136261;
  for (const ch of name) h = Math.imul(h ^ ch.charCodeAt(0), 16777619);
  return [90 + (h & 127), 90 + ((h >> 8) & 127), 90 + ((h >> 16) & 127)];
}

function triangle(image, picture, ax, ay, au, av, bx, by, bu, bv, cx, cy, cu, cv, light, dark, blend, name) {
  let area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
  if (Math.abs(area) < 1e-7) return;
  if (area < 0) {
    let t;
    t = bx; bx = cx; cx = t; t = by; by = cy; cy = t; t = bu; bu = cu; cu = t; t = bv; bv = cv; cv = t;
    area = -area;
  }
  const W = image.width, H = image.height, dst = image.data;
  const minX = Math.max(0, Math.floor(Math.min(ax, bx, cx))), maxX = Math.min(W - 1, Math.ceil(Math.max(ax, bx, cx)));
  const minY = Math.max(0, Math.floor(Math.min(ay, by, cy))), maxY = Math.min(H - 1, Math.ceil(Math.max(ay, by, cy)));
  if (minX > maxX || minY > maxY) return;
  // edge functions, with a consistent tie rule so that a shared edge is drawn exactly once
  const e0x = bx - ax, e0y = by - ay, e1x = cx - bx, e1y = cy - by, e2x = ax - cx, e2y = ay - cy;
  const bias0 = e0y < 0 || (e0y === 0 && e0x > 0) ? 0 : -1e-6;
  const bias1 = e1y < 0 || (e1y === 0 && e1x > 0) ? 0 : -1e-6;
  const bias2 = e2y < 0 || (e2y === 0 && e2x > 0) ? 0 : -1e-6;
  // texture coordinates are affine over the triangle
  const tw = picture ? picture.width : 1, th = picture ? picture.height : 1;
  const dudx = ((bu - au) * (cy - ay) - (cu - au) * (by - ay)) / area * tw, dudy = ((cu - au) * (bx - ax) - (bu - au) * (cx - ax)) / area * tw;
  const dvdx = ((bv - av) * (cy - ay) - (cv - av) * (by - ay)) / area * th, dvdy = ((cv - av) * (bx - ax) - (bv - av) * (cx - ax)) / area * th;
  const src = picture?.pixels;
  const la = light[3], lr = light[0] * la, lg = light[1] * la, lb = light[2] * la;
  const flat = picture ? null : hashColor(name);
  for (let y = minY; y <= maxY; y++) {
    const py = y + 0.5;
    let px = minX + 0.5;
    let w0 = e0x * (py - ay) - e0y * (px - ax) + bias0;
    let w1 = e1x * (py - by) - e1y * (px - bx) + bias1;
    let w2 = e2x * (py - cy) - e2y * (px - cx) + bias2;
    let u = au * tw + dudx * (px - ax) + dudy * (py - ay) - 0.5;
    let v = av * th + dvdx * (px - ax) + dvdy * (py - ay) - 0.5;
    let o = (y * W + minX) * 4;
    for (let x = minX; x <= maxX; x++, o += 4, w0 -= e0y, w1 -= e1y, w2 -= e2y, u += dudx, v += dvdx) {
      if (w0 < 0 || w1 < 0 || w2 < 0) continue;
      let r, g, b, a;
      if (src) {
        const uc = u < 0 ? 0 : u > tw - 1 ? tw - 1 : u, vc = v < 0 ? 0 : v > th - 1 ? th - 1 : v;
        const x0 = uc | 0, y0 = vc | 0, fx = uc - x0, fy = vc - y0;
        const x1 = x0 + 1 < tw ? x0 + 1 : x0, y1 = y0 + 1 < th ? y0 + 1 : y0;
        const i00 = (y0 * tw + x0) * 4, i10 = (y0 * tw + x1) * 4, i01 = (y1 * tw + x0) * 4, i11 = (y1 * tw + x1) * 4;
        const k00 = (1 - fx) * (1 - fy), k10 = fx * (1 - fy), k01 = (1 - fx) * fy, k11 = fx * fy;
        a = src[i00 + 3] * k00 + src[i10 + 3] * k10 + src[i01 + 3] * k01 + src[i11 + 3] * k11;
        if (a < 0.5) continue;
        r = src[i00] * k00 + src[i10] * k10 + src[i01] * k01 + src[i11] * k11;
        g = src[i00 + 1] * k00 + src[i10 + 1] * k10 + src[i01 + 1] * k01 + src[i11 + 1] * k11;
        b = src[i00 + 2] * k00 + src[i10 + 2] * k10 + src[i01 + 2] * k01 + src[i11 + 2] * k11;
      } else { a = 150; r = flat[0] * a / 255; g = flat[1] * a / 255; b = flat[2] * a / 255; }
      if (dark) {
        r = (a - r) * dark[0] * la + r * lr; g = (a - g) * dark[1] * la + g * lg; b = (a - b) * dark[2] * la + b * lb;
      } else { r *= lr; g *= lg; b *= lb; }
      a *= la;
      const inv = 1 - a / 255;
      if (blend === 0) {                                        // normal
        dst[o] = r + dst[o] * inv; dst[o + 1] = g + dst[o + 1] * inv; dst[o + 2] = b + dst[o + 2] * inv; dst[o + 3] = a + dst[o + 3] * inv;
      } else if (blend === 1) {                                 // additive
        dst[o] += r; dst[o + 1] += g; dst[o + 2] += b; dst[o + 3] += a;
      } else if (blend === 2) {                                 // multiply
        dst[o] = r * dst[o] / 255 + dst[o] * inv; dst[o + 1] = g * dst[o + 1] / 255 + dst[o + 1] * inv; dst[o + 2] = b * dst[o + 2] / 255 + dst[o + 2] * inv;
        dst[o + 3] = a + dst[o + 3] * inv;
      } else {                                                  // screen
        dst[o] = r + dst[o] * (1 - r / 255); dst[o + 1] = g + dst[o + 1] * (1 - g / 255); dst[o + 2] = b + dst[o + 2] * (1 - b / 255);
        dst[o + 3] = a + dst[o + 3] * inv;
      }
    }
  }
}

export function parseColor(text, fallback) {
  if (!text) return fallback;
  if (text === 'transparent' || text === 'none') return [0, 0, 0, 0];
  const hex = text.replace(/^#/, '');
  if (!/^[0-9a-f]{6}([0-9a-f]{2})?$/i.test(hex)) return fallback;
  return [0, 2, 4, 6].filter(i => i < hex.length).map(i => parseInt(hex.slice(i, i + 2), 16));
}
