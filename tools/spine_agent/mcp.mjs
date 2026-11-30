#!/usr/bin/env node
// spine-agent as an MCP server (stdio, newline-delimited JSON-RPC). The tools are the command table, one to one,
// so anything the command line can do an MCP client can do, and pictures come back inline.
import fs from 'node:fs';
import readline from 'node:readline';
import { COMMANDS } from './lib/commands.mjs';
import { Fail } from './lib/load.mjs';
import { OPS_HELP } from './lib/ops_help.mjs';

const INSTRUCTIONS = [
  'Spine 4.2 skeletons (.json, .skel with its .atlas) for agents: look, measure, edit, check. Paths are absolute.',
  'Units: seconds; world units with y up; degrees counter-clockwise. Key values are relative to the setup pose, as in Spine.',
  'Typical loop: spine_info -> spine_parts / spine_render (with labels or grid) -> spine_pose or spine_sample for numbers',
  '-> spine_edit (a list of operations, written to a new JSON) -> spine_render the result -> spine_check with baseline.',
  'Always look at a render before calling a motion done: numbers do not show whether it looks right.',
  'Editing needs JSON; spine_editor converts .skel <-> .json <-> .spine through the installed Spine editor.',
].join('\n');

const TYPES = {
  string: () => ({ type: 'string' }), number: () => ({ type: 'number' }), boolean: () => ({ type: 'boolean' }),
  list: () => ({ type: 'array', items: { type: 'string' } }), numbers: () => ({ type: 'array', items: { type: 'number' } }),
  names: () => ({ type: 'array', items: { type: 'string' }, description: 'names, * wildcards allowed; ["all"] for everything' }),
  multi: () => ({ type: 'array', items: { type: 'string' } }),
};

function toolList() {
  return Object.entries(COMMANDS).map(([name, c]) => {
    const properties = {}, required = [];
    for (const arg of c.args) {
      if (name === 'edit' && arg === 'ops') properties.ops = { type: 'array', items: { type: 'object' }, description: 'The operations, in order. See the tool description.' };
      else if (name === 'editor' && arg === 'action') properties.action = { type: 'string', enum: ['convert', 'unpack', 'pack'] };
      else properties[arg] = { type: 'string', description: arg === 'rig' ? 'Absolute path of a .json, .skel or .atlas file' : `Absolute path (${arg})` };
      required.push(arg);
    }
    for (const [key, [type, text]] of Object.entries(c.options)) {
      const schema = TYPES[type]();
      properties[key] = { ...schema, description: schema.description ? `${text} (${schema.description})` : text };
    }
    if (properties.grid) properties.grid = { type: ['boolean', 'number'], description: c.options.grid[1] };
    let description = c.summary;
    if (name === 'edit') description += '\n\n' + OPS_HELP;
    else if (c.more) description += '\n' + c.more;
    return { name: `spine_${name}`, description, inputSchema: { type: 'object', properties, required } };
  });
}

async function call(name, args) {
  const command = COMMANDS[name.replace(/^spine_/, '')];
  if (!command) return { isError: true, content: [{ type: 'text', text: `Unknown tool ${name}` }] };
  try {
    const options = { ...args };
    for (const [key, [type]] of Object.entries(command.options)) {
      if (type === 'names' && options[key] === true) continue;
      if ((type === 'names' || type === 'list') && typeof options[key] === 'string') options[key] = options[key].split(',').map(s => s.trim());
    }
    const result = await command.run(options);
    const content = [{ type: 'text', text: result.text }];
    for (const file of (result.images ?? []).slice(0, 3)) {
      if (fs.existsSync(file) && fs.statSync(file).size < 3_000_000) content.push({ type: 'image', data: fs.readFileSync(file).toString('base64'), mimeType: 'image/png' });
    }
    return { content, structuredContent: result.data && typeof result.data === 'object' && !Array.isArray(result.data) ? JSON.parse(JSON.stringify(result.data)) : undefined };
  } catch (error) {
    return { isError: true, content: [{ type: 'text', text: error instanceof Fail ? error.message : `Internal error: ${error.stack}` }] };
  }
}

const send = message => process.stdout.write(JSON.stringify(message) + '\n');
const rl = readline.createInterface({ input: process.stdin });
let chain = Promise.resolve();
rl.on('line', line => {
  if (!line.trim()) return;
  let message;
  try { message = JSON.parse(line); } catch { return send({ jsonrpc: '2.0', id: null, error: { code: -32700, message: 'Parse error' } }); }
  const { id, method, params } = message;
  if (id === undefined) return;                                  // a notification: nothing to answer
  chain = chain.then(async () => {
    if (method === 'initialize') {
      send({ jsonrpc: '2.0', id, result: { protocolVersion: params?.protocolVersion ?? '2024-11-05', capabilities: { tools: {} }, serverInfo: { name: 'spine-agent', version: '0.1.0' }, instructions: INSTRUCTIONS } });
    } else if (method === 'ping') send({ jsonrpc: '2.0', id, result: {} });
    else if (method === 'tools/list') send({ jsonrpc: '2.0', id, result: { tools: toolList() } });
    else if (method === 'tools/call') send({ jsonrpc: '2.0', id, result: await call(params?.name ?? '', params?.arguments ?? {}) });
    else send({ jsonrpc: '2.0', id, error: { code: -32601, message: `Method not found: ${method}` } });
  });
});
