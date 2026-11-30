#!/usr/bin/env node
// spine-agent: see, measure, edit and check Spine 4.2 skeletons from a shell. Run with no arguments for help.
import { COMMANDS } from './lib/commands.mjs';
import { Fail } from './lib/load.mjs';

function help(name) {
  const lines = [];
  if (name && COMMANDS[name]) {
    const c = COMMANDS[name];
    lines.push(`spine-agent ${name} ${c.args.map(a => `<${a}>`).join(' ')} [options]`, '', c.summary, '');
    for (const [key, [type, text]] of Object.entries(c.options)) {
      const shape = { boolean: '', string: ' TEXT', number: ' N', list: ' a,b,c', numbers: ' 1,2,3', names: ' [a,b*]', multi: ' TEXT (repeatable)' }[type];
      lines.push(`  --${(key + shape).padEnd(26)} ${text}`);
    }
    lines.push('', '  --json                     Print the result as JSON instead of text');
    if (c.more) lines.push('', c.more);
  } else {
    lines.push('spine-agent <command> <rig> [options]      rig = .json, .skel or .atlas (Spine 4.2)', '');
    for (const [key, c] of Object.entries(COMMANDS)) lines.push(`  ${key.padEnd(9)} ${c.summary}`);
    lines.push('', 'spine-agent help <command> lists its options. Units: seconds, world units with y up, degrees counter-clockwise.');
  }
  return lines.join('\n');
}

export function parseArgs(command, argv) {
  const spec = COMMANDS[command];
  const options = {}, positional = [];
  for (let i = 0; i < argv.length; i++) {
    const token = argv[i];
    if (!token.startsWith('--') && !(token === '-o')) { positional.push(token); continue; }
    const key = token === '-o' ? 'out' : token.slice(2).replace(/-([a-z])/g, (_, c) => c.toUpperCase());
    if (key === 'json') { options.json = true; continue; }
    const kind = spec.options[key]?.[0];
    if (!kind) throw new Fail(`Unknown option ${token} for "${command}". Options: ${Object.keys(spec.options).map(k => '--' + k).join(' ')}`);
    const next = argv[i + 1];
    const hasValue = next !== undefined && (!next.startsWith('--') || /^--?\d/.test(next)) && next !== '-o';
    if (kind === 'boolean') { options[key] = true; continue; }
    if (kind === 'names' && !hasValue) { options[key] = true; continue; }
    if (key === 'grid' && !hasValue) { options[key] = true; continue; }
    if (!hasValue) throw new Fail(`${token} needs a value.`);
    i++;
    if (kind === 'number') {
      options[key] = Number(next);
      if (!Number.isFinite(options[key])) throw new Fail(`${token} needs a number, got "${next}".`);
    } else if (kind === 'numbers') {
      options[key] = next.split(',').map(Number);
      if (options[key].some(v => !Number.isFinite(v))) throw new Fail(`${token} needs numbers like 0,0.5,1 - got "${next}".`);
    } else if (kind === 'list' || kind === 'names') options[key] = next.split(',').map(s => s.trim()).filter(Boolean);
    else if (kind === 'multi') (options[key] ??= []).push(next);
    else options[key] = next;
  }
  spec.args.forEach((name, i) => { if (positional[i] !== undefined) options[name] = positional[i]; });
  if (positional.length > spec.args.length) throw new Fail(`Too many arguments: ${positional.slice(spec.args.length).join(' ')}`);
  return options;
}

async function main() {
  const [command, ...rest] = process.argv.slice(2);
  if (!command || command === 'help' || command === '--help' || command === '-h') { console.log(help(rest[0])); return; }
  if (!COMMANDS[command]) throw new Fail(`Unknown command "${command}".\n\n${help()}`);
  if (rest.includes('--help') || rest.includes('-h')) { console.log(help(command)); return; }
  const options = parseArgs(command, rest);
  const result = await COMMANDS[command].run(options);
  console.log(options.json ? JSON.stringify(result.data, null, 1) : result.text);
}

main().catch(error => {
  if (error instanceof Fail) console.error(`spine-agent: ${error.message}`);
  else console.error(`spine-agent: internal error\n${error.stack}`);
  process.exitCode = 1;
});
