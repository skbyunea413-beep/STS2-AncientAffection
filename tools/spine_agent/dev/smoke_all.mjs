// Load, draw and check every rig under a folder laid out as <name>/<name>.skel (one level, no recursion).
// node dev/smoke_all.mjs <folder> [<folder> ...] -> out/smoke/*.png and a summary
import fs from 'node:fs';
import path from 'node:path';
import { loadRig, spine } from '../lib/load.mjs';
import { render } from '../lib/look.mjs';
import { check } from '../lib/check.mjs';
import { info } from '../lib/inspect.mjs';

const out = path.resolve('out/smoke');
fs.mkdirSync(out, { recursive: true });
let good = 0;
const bad = [], features = { clipping: 0, path: 0, physics: 0, skins: 0, sequence: 0, blend: 0, dark: 0 };
const started = performance.now();
for (const folder of process.argv.slice(2)) {
  for (const name of fs.readdirSync(folder)) {
    const dir = path.join(folder, name);
    if (!fs.statSync(dir).isDirectory()) continue;
    for (const fileName of fs.readdirSync(dir).filter(n => n.endsWith('.skel'))) {
      const file = path.join(dir, fileName), label = `${path.basename(folder)}/${fileName}`;
      try {
        const rig = loadRig(file);
        const d = rig.data;
        if (d.pathConstraints.length) features.path++;
        if (d.physicsConstraints.length) features.physics++;
        if (d.skins.length > 1) features.skins++;
        if (d.slots.some(s => s.blendMode)) features.blend++;
        if (d.slots.some(s => s.darkColor)) features.dark++;
        let clip = false, seq = false;
        for (const skin of d.skins) for (const e of skin.getAttachments()) { if (e.attachment instanceof spine.ClippingAttachment) clip = true; if (e.attachment.sequence) seq = true; }
        if (clip) features.clipping++;
        if (seq) features.sequence++;
        info(rig);
        const anim = (d.animations.find(a => /idle/i.test(a.name)) ?? d.animations[0])?.name;
        const skin = d.skins.find(s => s.name !== 'default')?.name;
        const duration = anim ? d.findAnimation(anim).duration : 0;
        const r = render(rig, { anim, skin, time: duration * 0.4, size: 220, out: path.join(out, fileName.replace('.skel', '.png')) });
        if (anim) check(rig, { anim });
        if (rig.missing.length) bad.push(`${label}: ${rig.missing.length} pictures missing`);
        else good++;
      } catch (error) {
        bad.push(`${label}: ${String(error.message).split('\n')[0].slice(0, 160)}`);
      }
    }
  }
}
console.log(`${good} rigs fine, ${bad.length} with trouble, ${((performance.now() - started) / 1000).toFixed(1)} s`);
console.log('rigs using:', JSON.stringify(features));
for (const line of bad) console.log('  ' + line);
