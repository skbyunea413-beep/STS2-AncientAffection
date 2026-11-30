#!/usr/bin/env node
// Install spine-agent as a skill for the agents on this computer.
//   node install_skill.mjs                 into every skills folder that exists (Claude Code, Codex, Antigravity/Gemini)
//   node install_skill.mjs <skills folder> into that folder only (a folder that holds one sub-folder per skill)
//   node install_skill.mjs --list          show where it would go, change nothing
// Each agent gets its own copy at <skills folder>/spine-agent with the two npm packages installed, and a SKILL.md
// whose commands carry the real path, so an agent that is not told where its skills live can still run them.
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const NAME = 'spine-agent';
const PAYLOAD = ['cli.mjs', 'mcp.mjs', 'install_skill.mjs', 'package.json', 'package-lock.json', 'SKILL.md', 'README.md', 'lib', 'test'];
const KNOWN = [
  ['Claude Code', path.join(os.homedir(), '.claude', 'skills')],
  ['Codex', path.join(os.homedir(), '.codex', 'skills')],
  ['Antigravity / Gemini', path.join(os.homedir(), '.gemini', 'config', 'skills')],
  ['Gemini CLI', path.join(os.homedir(), '.gemini', 'skills')],
  ['shared agents folder', path.join(os.homedir(), '.agents', 'skills')],
];

const args = process.argv.slice(2);
const listOnly = args.includes('--list');
const given = args.filter(a => !a.startsWith('--'));
const targets = given.length ? given.map(dir => ['given', path.resolve(dir)]) : KNOWN.filter(([, dir]) => fs.existsSync(dir));
if (!targets.length) {
  console.error('No skills folder found. Give one: node install_skill.mjs <skills folder>');
  process.exit(1);
}

let failed = 0;
for (const [agent, skills] of targets) {
  const dest = path.join(skills, NAME);
  if (listOnly) { console.log(`${agent}: ${dest}${fs.existsSync(dest) ? ' (installed; would be replaced)' : ''}`); continue; }
  if (!fs.existsSync(skills)) { console.error(`${agent}: ${skills} does not exist`); failed++; continue; }
  if (path.resolve(dest) === path.resolve(here)) { console.log(`${agent}: ${dest} is this folder; nothing to copy`); continue; }
  // replace the program, keep nothing stale; node_modules is rebuilt from the lock file
  for (const item of [...PAYLOAD, 'node_modules']) fs.rmSync(path.join(dest, item), { recursive: true, force: true });
  fs.mkdirSync(dest, { recursive: true });
  for (const item of PAYLOAD) fs.cpSync(path.join(here, item), path.join(dest, item), { recursive: true });
  const skill = path.join(dest, 'SKILL.md');
  fs.writeFileSync(skill, fs.readFileSync(skill, 'utf8').split('<this folder>').join(dest.replace(/\\/g, '/')));
  const npm = spawnSync('npm ci --omit=dev --no-audit --no-fund', { cwd: dest, shell: true, encoding: 'utf8' });
  const probe = npm.status === 0 ? spawnSync(process.execPath, [path.join(dest, 'cli.mjs'), 'help'], { encoding: 'utf8' }) : null;
  if (npm.status !== 0 || probe.status !== 0 || !/render/.test(probe.stdout)) {
    console.error(`${agent}: installing into ${dest} failed\n${(npm.stderr || probe?.stderr || '').trim().split('\n').slice(-5).join('\n')}`);
    failed++;
    continue;
  }
  console.log(`${agent}: ${dest}`);
}
process.exitCode = failed ? 1 : 0;
