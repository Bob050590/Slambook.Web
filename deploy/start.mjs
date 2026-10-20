import { spawn } from 'node:child_process';
import { setTimeout as delay } from 'node:timers/promises';

const origin = process.env.SLAMBOOK_PUBLIC_URL || process.env.RENDER_EXTERNAL_URL;
if (!origin || new URL(origin).protocol !== 'https:') throw new Error('Set SLAMBOOK_PUBLIC_URL to the HTTPS staging origin.');
process.env.SLAMBOOK_PUBLIC_URL = new URL(origin).origin;
if (!process.env.ConnectionStrings__Slambook && !process.env.DATABASE_URL) throw new Error('Configure a staging database.');

const children = new Set(); let stopping = false;
function start(command, args, cwd) {
  const child = spawn(command, args, { cwd, env: process.env, stdio: 'inherit' }); children.add(child);
  child.on('error', error => { console.error('Service could not start:', error.message); shutdown(1); });
  return child;
}
function shutdown(code) {
  if (stopping) return; stopping = true;
  for (const child of children) child.kill('SIGTERM');
  const timer = setTimeout(() => { for (const child of children) child.kill('SIGKILL'); process.exit(code); }, 5000);
  Promise.all([...children].map(child => new Promise(resolve => child.exitCode !== null || child.signalCode ? resolve() : child.once('exit', resolve)))).then(() => { clearTimeout(timer); process.exit(code); });
}
process.on('SIGTERM', () => shutdown(0)); process.on('SIGINT', () => shutdown(0));
// Production migrations must be reviewed and executed in a separate release step.
if (process.env.ASPNETCORE_ENVIRONMENT !== 'Production') {
  const migration = start('dotnet', ['/app/api/Slambook.Api.dll', '--MigrateOnly=true'], '/app/api');
  const migrated = await new Promise(resolve => migration.once('exit', code => { children.delete(migration); resolve(code === 0); }));
  if (!migrated) { console.error('Database migration failed; staging was not started.'); process.exit(1); }
}
const api = start('dotnet', ['/app/api/Slambook.Api.dll'], '/app/api'); api.on('exit', () => shutdown(1));
let ready = false;
for (let i = 0; i < 60; i++) {
  if (stopping) break;
  try { if ((await fetch('http://127.0.0.1:5100/health/ready', { signal: AbortSignal.timeout(2000) })).ok) { ready = true; break; } } catch { /* wait for Kestrel */ }
  await delay(1000);
}
if (!ready) { console.error('API did not become ready.'); shutdown(1); }
else { const web = start('node', ['server.js'], '/app/web'); web.on('exit', () => shutdown(1)); }
