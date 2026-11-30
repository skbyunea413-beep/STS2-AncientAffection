// The one thing that needs the Spine editor: changing file formats (.skel, .json, .spine) and atlases.
// The editor is started without a window, pinned to the version of the data, one job per launch.
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { Fail, readJson } from './load.mjs';

const DEFAULTS = {
  win32: ['C:\\Program Files\\Spine\\Spine.com', 'C:\\Program Files (x86)\\Spine\\Spine.com'],
  darwin: ['/Applications/Spine.app/Contents/MacOS/Spine'],
  linux: [path.join(os.homedir(), 'Spine', 'Spine.sh'), '/opt/Spine/Spine.sh'],
};

export function findEditor() {
  const candidates = [process.env.SPINE_EDITOR, ...(DEFAULTS[process.platform] ?? [])].filter(Boolean);
  const found = candidates.find(fs.existsSync);
  if (!found) throw new Fail(`The Spine editor was not found (${candidates.join(', ') || 'no default for this system'}). Set SPINE_EDITOR to its command-line executable. Everything except "editor" works without it.`);
  return found;
}

/** The Spine version a data file was saved with, or null. */
export function versionOf(file) {
  const ext = path.extname(file).toLowerCase();
  try {
    if (ext === '.json') return readJson(file).skeleton?.spine ?? null;
    if (ext === '.skel') {
      const bytes = fs.readFileSync(file);
      const length = bytes[8] - 1;                              // 8 bytes of hash, then a short string
      const text = bytes.subarray(9, 9 + length).toString('utf8');
      return /^\d+\.\d+\.\d+/.test(text) ? text : null;
    }
  } catch { /* fall through */ }
  return null;
}

function run(args, version) {
  const exe = findEditor();
  const result = spawnSync(exe, ['-u', version, ...args], { encoding: 'utf8', timeout: 15 * 60 * 1000, windowsHide: true, stdio: ['ignore', 'pipe', 'pipe'] });
  if (result.error) throw new Fail(`Could not start the Spine editor: ${result.error.message}`);
  const output = `${result.stdout ?? ''}\n${result.stderr ?? ''}`;
  // the banner names the licence holder: never pass it on, only lines that report a problem
  const problems = output.split(/\r?\n/).map(l => l.trim()).filter(l => /error|exception|not found|unable|invalid|failed/i.test(l));
  if (result.status !== 0 || problems.some(l => /error|exception/i.test(l))) {
    throw new Fail(`The Spine editor reported a problem:\n${problems.slice(-6).join('\n') || 'exit code ' + result.status}`);
  }
  return problems;
}

const temp = () => fs.mkdtempSync(path.join(os.tmpdir(), 'spine-agent-'));

function single(dir, ext) {
  const files = fs.readdirSync(dir).filter(n => n.toLowerCase().endsWith(ext));
  if (files.length !== 1) throw new Fail(`The editor was expected to write one ${ext} file and wrote ${files.length}.`);
  return path.join(dir, files[0]);
}

/**
 * Change format by file extension: .skel / .json / .spine in, .skel / .json / .spine out.
 * Going between .skel and .json takes two launches (through a project), about ten seconds each.
 */
export function convert(input, output, options = {}) {
  input = path.resolve(input); output = path.resolve(output);
  if (!fs.existsSync(input)) throw new Fail(`File not found: ${input}`);
  const from = path.extname(input).toLowerCase(), to = path.extname(output).toLowerCase();
  const kinds = ['.skel', '.json', '.spine'];
  if (!kinds.includes(from) || !kinds.includes(to) || from === to) throw new Fail('convert goes between .skel, .json and .spine (different extensions in and out).');
  if (input === output) throw new Fail('Input and output are the same file.');
  const version = options.version ?? versionOf(input) ?? process.env.SPINE_VERSION ?? '4.2.43';
  fs.mkdirSync(path.dirname(output), { recursive: true });
  const work = temp();
  try {
    let project = input;
    if (from !== '.spine') {
      project = to === '.spine' ? output : path.join(work, path.basename(input, from) + '.spine');
      run(['-i', input, '-o', project, '-r'], version);
      if (!fs.existsSync(project)) throw new Fail('The editor did not write a project. Is the input a complete skeleton export?');
    }
    if (to !== '.spine') {
      const outDir = path.join(work, 'out');
      fs.mkdirSync(outDir);
      run(['-i', project, '-o', outDir, '-e', to === '.json' ? 'json' : 'binary'], version);
      const written = single(outDir, to);
      if (to === '.json') {
        // the export points at pictures relative to the project; make that hold for where the file ends up
        const json = readJson(written), meta = json.skeleton ?? {};
        for (const f of ['images', 'audio']) {
          const base = from === '.json' ? readJson(input).skeleton?.[f] : meta[f];
          if (base) meta[f] = path.relative(path.dirname(output), path.resolve(path.dirname(input), base)).replace(/\\/g, '/') + '/';
        }
        fs.writeFileSync(written, JSON.stringify(json));
      }
      fs.copyFileSync(written, output);
    }
  } finally { fs.rmSync(work, { recursive: true, force: true }); }
  return { input, output, spineVersion: version, bytes: fs.statSync(output).size };
}

/** Cut an atlas back into loose PNGs, one per region, into a folder. */
export function unpack(atlas, outDir, options = {}) {
  atlas = path.resolve(atlas); outDir = path.resolve(outDir);
  if (!fs.existsSync(atlas) || path.extname(atlas).toLowerCase() !== '.atlas') throw new Fail(`Expected an .atlas file: ${atlas}`);
  fs.mkdirSync(outDir, { recursive: true });
  run(['-i', path.dirname(atlas), '-o', outDir, '-c', atlas], options.version ?? process.env.SPINE_VERSION ?? '4.2.43');
  const count = fs.readdirSync(outDir).filter(n => n.toLowerCase().endsWith('.png')).length;
  return { atlas, output: outDir, pictures: count, note: 'pictures are at the size they have in the atlas; the atlas may have been packed smaller than the rig' };
}

/** Pack a folder of PNGs into an atlas. settings: texture packer settings (scale, maxWidth, premultiplyAlpha, ...). */
export function pack(imagesDir, outDir, options = {}) {
  imagesDir = path.resolve(imagesDir); outDir = path.resolve(outDir);
  if (!fs.existsSync(imagesDir)) throw new Fail(`Folder not found: ${imagesDir}`);
  fs.mkdirSync(outDir, { recursive: true });
  const name = options.name ?? path.basename(imagesDir);
  const args = ['-i', imagesDir, '-o', outDir, '-n', name];
  const work = temp();
  try {
    const settings = { ...(options.settings ?? {}) };
    if (options.scale) settings.scale = [options.scale];
    if (Object.keys(settings).length) {
      const file = path.join(work, 'pack.json');
      fs.writeFileSync(file, JSON.stringify(settings));
      args.push('-p', file);
    }
    run(args, options.version ?? process.env.SPINE_VERSION ?? '4.2.43');
  } finally { fs.rmSync(work, { recursive: true, force: true }); }
  const atlas = path.join(outDir, name + '.atlas');
  if (!fs.existsSync(atlas)) throw new Fail('The editor did not write an atlas.');
  return { atlas, pages: fs.readdirSync(outDir).filter(n => n.startsWith(name) && n.toLowerCase().endsWith('.png')) };
}
