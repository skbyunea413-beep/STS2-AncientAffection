// The command table. The command line and the MCP server are both generated from it, so they cannot drift apart.
import { loadRig, Fail } from './load.mjs';
import { info, pose, sample } from './inspect.mjs';
import fs from 'node:fs';
import { render, parts, video } from './look.mjs';
import { edit } from './edit.mjs';
import { OPS_HELP } from './ops_help.mjs';
import { check, diff } from './check.mjs';
import { convert, unpack, pack } from './editor.mjs';

// option types: string, number, boolean, list (a,b,c), numbers (1,2,3), names (flag, or a,b,c with * wildcards), multi (repeatable)
const RIG = {
  atlas: ['string', 'Atlas file to take pictures from (default: the .atlas next to the rig)'],
  images: ['string', 'Folder of loose PNGs to take pictures from (default: the rig\'s own images folder)'],
};
const PLAY = {
  anim: ['string', 'Animation name; leave out for the setup pose'],
  skin: ['string', 'Skin name'],
  loop: ['boolean', 'Loop the clip (default: only when its name ends with "loop")'],
  physics: ['string', '"sim" (default): physics constraints simulated from time 0; "none": switched off'],
  layer: ['multi', 'Another clip on a higher track: NAME[@startSeconds][+add]. Repeatable'],
  set: ['multi', 'Try a local change on top of the clip without editing anything: bone.field=value or bone.field+=value (fields: rotation x y scaleX scaleY shearX shearY). Repeatable'],
};
const WHEN = {
  time: ['number', 'One moment, seconds'],
  times: ['numbers', 'Several moments, seconds'],
  frames: ['number', 'This many moments spread evenly over the clip (or over --from..--to)'],
  fps: ['number', 'A moment every 1/fps seconds'],
  from: ['number', 'Start of the span, seconds'],
  to: ['number', 'End of the span, seconds'],
};

function playOptions(o) {
  const tweaks = (o.set ?? []).map(text => {
    const m = /^(.+)\.(\w+)(\+?=)(-?[\d.]+(?:e-?\d+)?)$/.exec(text);
    if (!m) throw new Fail(`Cannot read --set "${text}". Write bone.field=value or bone.field+=value.`);
    return { bone: m[1], field: m[2], add: m[3] === '+=', value: Number(m[4]) };
  });
  const layers = (o.layer ?? []).map(text => {
    const m = /^(.+?)(?:@(-?[\d.]+))?(\+add)?$/.exec(text);
    return { anim: m[1], start: m[2] ? Number(m[2]) : 0, add: !!m[3] };
  });
  if (o.physics && !['sim', 'none'].includes(o.physics)) throw new Fail('--physics is "sim" or "none".');
  return { ...o, tweaks, layers };
}

const rigOf = o => loadRig(o.rig ?? (() => { throw new Fail('Which rig? Give a .json, .skel or .atlas file.'); })(), o);

export const COMMANDS = {
  info: {
    summary: 'What a rig is made of: animations, bones, slots and drawings, constraints. Start here.',
    args: ['rig'],
    options: {
      ...RIG,
      bones: ['names', 'Without --anim: the bone tree with setup values. With --anim: every key of these bones'],
      slots: ['boolean', 'Slots back to front, with the drawing each shows and its alternatives'],
      constraints: ['boolean', 'IK, transform, path and physics constraints with their settings'],
      anim: ['string', 'What one animation keys: per bone/slot/constraint, which properties and how many keys'],
      keys: ['boolean', 'With --anim: list every key (time, value, curve type)'],
      find: ['string', 'Search bone, slot, drawing, animation, constraint and event names for this text'],
    },
    run: o => info(rigOf(o), o),
  },
  pose: {
    summary: 'Measure a pose: world position, direction and tip of bones, their local values, draw order, IK reach.',
    args: ['rig'],
    options: {
      ...RIG, ...PLAY, ...WHEN,
      bones: ['names', 'Bones to measure (default all)'],
      slots: ['boolean', 'Also list the draw order with the drawing each slot shows at that moment'],
      ik: ['boolean', 'Also list IK constraints and whether each limb can reach its target'],
    },
    run: o => pose(rigOf(o), playOptions(o)),
  },
  sample: {
    summary: 'How bones move through a clip: range, extremes and peak speed per value; optionally the whole table.',
    args: ['rig'],
    options: {
      ...RIG, ...PLAY, ...WHEN,
      bones: ['names', 'Bones to follow'],
      fields: ['list', 'Values per bone: wx wy wrot (world), tipx tipy (end of the bone), rot x y sx sy (local). Default wx,wy,wrot'],
      table: ['boolean', 'Print every sample as CSV, not just the summary'],
    },
    run: o => sample(rigOf(o), playOptions(o)),
  },
  render: {
    summary: 'Draw the rig to a PNG without the editor: one pose, a strip of a clip, or ghosts of several moments.',
    args: ['rig'],
    options: {
      ...RIG, ...PLAY, ...WHEN,
      out: ['string', 'PNG to write (default render.png)'],
      size: ['number', 'Longest side of one frame in pixels (default 640, or 300 per frame in a strip)'],
      scale: ['number', 'Pixels per world unit, instead of --size'],
      view: ['numbers', 'World rectangle to show: x0,y0,x1,y1 (default: everything that is drawn in any of the frames)'],
      bg: ['string', 'Background: rrggbb, or "transparent"'],
      bones: ['names', 'Draw bones (all, or names / wildcards)'],
      labels: ['names', 'Draw these bones with their names'],
      grid: ['string', 'World-unit grid with numbers on the edges, to read coordinates off the picture; optional step'],
      trail: ['names', 'Draw the path these bones travel over the span'],
      outline: ['names', 'Draw the triangles of these slots'],
      highlight: ['names', 'Dim every slot except these'],
      only: ['names', 'Draw only these slots'],
      onion: ['boolean', 'All moments as ghosts in one frame instead of a strip'],
      cols: ['number', 'Columns in the strip'],
      separate: ['boolean', 'One file per moment instead of a strip'],
    },
    images: true,
    run: o => {
      const r = render(rigOf(o), { ...playOptions(o), grid: o.grid === undefined ? undefined : o.grid === true || o.grid === '' ? true : Number(o.grid) });
      return { text: describeRender(r), data: r, images: r.files };
    },
  },
  video: {
    summary: 'Film a clip to .mp4, .gif or .webm for a person to watch (needs ffmpeg). Agents should look at "render" strips.',
    args: ['rig'],
    options: {
      ...RIG, ...PLAY,
      from: ['number', 'Start, seconds'], to: ['number', 'End, seconds'],
      out: ['string', 'File to write: .mp4 (default video.mp4), .gif or .webm'],
      fps: ['number', 'Frames per second (default 30)'],
      repeat: ['number', 'Play the span this many times (loops)'],
      size: ['number', 'Longest side in pixels (default 480)'],
      scale: ['number', 'Pixels per world unit, instead of --size'],
      view: ['numbers', 'World rectangle to show: x0,y0,x1,y1'],
      bg: ['string', 'Background: rrggbb'],
      bones: ['names', 'Draw bones'], labels: ['names', 'Draw these bones with their names'],
      grid: ['string', 'World-unit grid; optional step'],
    },
    run: async o => {
      const r = await video(rigOf(o), { ...playOptions(o), grid: o.grid === undefined ? undefined : o.grid === true || o.grid === '' ? true : Number(o.grid) });
      return { text: `${r.files[0]} (${r.size.join('x')} px, ${r.frames} frames at ${r.fps} fps, ${r.seconds} s)`, data: r };
    },
  },
  parts: {
    summary: 'A catalogue picture of every drawing in the rig with its slot, attachment and bone name.',
    args: ['rig'],
    options: {
      ...RIG,
      out: ['string', 'PNG to write (default parts.png)'],
      slots: ['names', 'Only these slots'],
      cell: ['number', 'Tile size in pixels (default 132)'],
      cols: ['number', 'Tiles per row'],
    },
    images: true,
    run: o => {
      const r = parts(rigOf(o), o);
      const text = [`${r.parts.length} drawings -> ${r.files[0]} (${r.size.join('x')})`, r.legend,
        ...r.parts.map(p => `${String(p.index).padStart(3)}: ${p.slot}${p.attachment === p.slot ? '' : ' > ' + p.attachment} [${p.bone}] ${p.kind} ${p.size.join('x')}${p.shownInSetup ? '' : '  (alternative)'}`)].join('\n');
      return { text, data: r, images: r.files };
    },
  },
  edit: {
    summary: 'Change a JSON rig with a list of operations: keys, poses, world-space goals, timing, draw order, new parts.',
    args: ['rig', 'ops'],
    options: {
      ...RIG,
      out: ['string', 'JSON to write'],
      inPlace: ['boolean', 'Overwrite the source file'],
      dry: ['boolean', 'Check the operations and report, write nothing'],
      look: ['string', 'Also draw a strip of the result to this PNG'],
      anim: ['string', 'Animation for --look (default: the one the last operation touched)'],
      frames: ['number', 'Frames in the --look strip (default 8)'],
      labels: ['names', 'Bone names to show in the --look strip'],
    },
    more: '<ops> is a JSON file (or - for stdin) holding the list of operations.\n\n' + OPS_HELP,
    images: true,
    run: o => {
      if (!o.rig || o.ops === undefined) throw new Fail('Usage: spine-agent edit <rig.json> <ops.json | -> -o <out.json>');
      let ops = o.ops;
      if (typeof ops === 'string') {
        const text = ops === '-' ? fs.readFileSync(0, 'utf8') : fs.existsSync(ops) ? fs.readFileSync(ops, 'utf8') : ops;
        try { ops = JSON.parse(text.charCodeAt(0) === 0xfeff ? text.slice(1) : text); } catch (error) { throw new Fail(`The operations are not valid JSON: ${error.message}`); }
      }
      const r = edit(o.rig, ops, o);
      const lines = r.report.map((entry, i) => `${i + 1}. ${entry.text}`);
      lines.push(r.out ? `written: ${r.out}` : 'dry run: nothing written');
      const images = [];
      if (o.look && r.out) {
        const list = Array.isArray(ops) ? ops : ops.ops;
        const anim = o.anim ?? [...list].reverse().find(op => op.anim || op.name)?.anim ?? [...list].reverse().find(op => op.op === 'new_anim')?.name;
        const shot = render(loadRig(r.out, o), { anim, frames: o.frames ?? 8, out: o.look, labels: o.labels, physics: 'sim' });
        lines.push(describeRender(shot));
        images.push(...shot.files);
        r.look = shot;
      }
      return { text: lines.join('\n'), data: r, images };
    },
  },
  check: {
    summary: 'Find mechanical trouble: loop seams, limbs out of reach, missing drawings, long-way turns, pops, stiffness.',
    args: ['rig'],
    options: {
      ...RIG,
      anim: ['string', 'Only this animation (default: all)'],
      loop: ['boolean', 'Treat the animation as a loop even if its name does not end with "loop"'],
      baseline: ['string', 'Another rig (the one before your edit): report only trouble that it does not already have'],
      all: ['boolean', 'List every finding instead of the first few of each kind'],
    },
    run: o => check(rigOf(o), { ...o, baselineRig: o.baseline ? loadRig(o.baseline, { noImages: true }) : null }),
  },
  diff: {
    summary: 'Compare two rigs: what was added or removed, and in each shared animation which bones move differently and when.',
    args: ['rig', 'other'],
    options: {
      ...RIG,
      anim: ['string', 'Only this animation'],
      all: ['boolean', 'List every changed bone'],
      tolerance: ['number', 'Ignore differences up to this many units and degrees (default: about 0.4% of the rig size and 1.5 degrees)'],
    },
    run: o => {
      if (!o.other) throw new Fail('Usage: spine-agent diff <before> <after>');
      return diff(rigOf({ ...o, noImages: true }), loadRig(o.other, { noImages: true }), o);
    },
  },
  editor: {
    summary: 'File formats, through the installed Spine editor (no window): convert .skel/.json/.spine, unpack or pack an atlas.',
    args: ['action', 'input', 'output'],
    options: {
      version: ['string', 'Spine editor version to run (default: the version the input was saved with, else 4.2.43)'],
      name: ['string', 'pack: name of the atlas (default: the folder name)'],
      scale: ['number', 'pack: scale of the packed pictures, e.g. 0.5'],
    },
    more: 'spine-agent editor convert <in> <out>     .skel, .json or .spine in and out, chosen by extension\n'
      + 'spine-agent editor unpack <file.atlas> <folder>\n'
      + 'spine-agent editor pack <folder of PNGs> <output folder> [--name N] [--scale 0.5]\n'
      + 'Only this command needs the editor (set SPINE_EDITOR if it is not in its default place).',
    run: o => {
      if (!o.action || !o.input || !o.output) throw new Fail('Usage: spine-agent editor convert|unpack|pack <input> <output>');
      if (o.action === 'convert') {
        const r = convert(o.input, o.output, o);
        return { text: `${r.output} written (${r.bytes} bytes, Spine ${r.spineVersion})`, data: r };
      }
      if (o.action === 'unpack') {
        const r = unpack(o.input, o.output, o);
        return { text: `${r.pictures} pictures in ${r.output}\n${r.note}`, data: r };
      }
      if (o.action === 'pack') {
        const r = pack(o.input, o.output, o);
        return { text: `${r.atlas} with ${r.pages.length} page(s)`, data: r };
      }
      throw new Fail(`Unknown editor action "${o.action}". Actions: convert, unpack, pack.`);
    },
  },
};

function describeRender(r) {
  const lines = [`${r.files.length === 1 ? r.files[0] : r.files.length + ' files: ' + r.files[0] + ' ...'} (${r.size.join('x')} px)`];
  lines.push(`${r.animation ?? 'setup pose'}${r.animation ? `, ${r.duration} s` : ''}; times: ${r.times.join(', ')}`);
  lines.push(`view: x ${r.view.x0}..${r.view.x1}, y ${r.view.y0}..${r.view.y1} at ${r.view.pixelsPerUnit} px per unit${r.gridStep ? `; grid every ${r.gridStep} units` : ''}`);
  if (r.sheet) lines.push(`strip: ${r.sheet.columns} columns x ${r.sheet.rows} rows of ${r.sheet.cell.join('x')} px, ${r.sheet.order}`);
  for (const t of r.trails ?? []) lines.push(`trail ${t.bone}: from (${t.from[1]}, ${t.from[2]}) to (${t.to[1]}, ${t.to[2]}), ${t.travelled} units travelled`);
  if (r.missingPictures) lines.push(`pictures missing (drawn as flat boxes): ${r.missingPictures.join(', ')}`);
  return lines.join('\n');
}
