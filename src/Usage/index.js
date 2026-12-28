'use strict';
// Pip usage counter. Node 24. The only public operations are a write and a health check.
const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const { DatabaseSync } = require('node:sqlite');
const day = ms => new Date(ms).toISOString().slice(0, 10);
const days = 86400000;

function openCounter(file, clock = Date.now) {
  const db = new DatabaseSync(file);
  db.exec(`PRAGMA busy_timeout=3000;
    CREATE TABLE IF NOT EXISTS pip_installations(
      pip_id TEXT PRIMARY KEY, registered_day TEXT NOT NULL, first_version TEXT NOT NULL,
      last_active_day TEXT NOT NULL) WITHOUT ROWID;`);
  if (!db.prepare('PRAGMA table_info(pip_installations)').all().some(c => c.name === 'last_active_day')) {
    // Upgrading a copy of the manual registration table.
    db.exec(`BEGIN IMMEDIATE;
      ALTER TABLE pip_installations ADD COLUMN last_active_day TEXT;
      UPDATE pip_installations SET last_active_day = registered_day;
      COMMIT;`);
  }
  const upsert = db.prepare(`INSERT INTO pip_installations(pip_id, registered_day, first_version, last_active_day)
      VALUES (?, ?, ?, ?) ON CONFLICT(pip_id) DO UPDATE SET last_active_day=excluded.last_active_day
      WHERE excluded.last_active_day > pip_installations.last_active_day OR pip_installations.last_active_day IS NULL`);
  const totals = db.prepare(`SELECT count(*) AS installs, count(*) FILTER (WHERE registered_day=?) AS newToday,
    count(*) FILTER (WHERE last_active_day=?) AS today,
    count(*) FILTER (WHERE last_active_day BETWEEN ? AND ?) AS active7,
    count(*) FILTER (WHERE last_active_day BETWEEN ? AND ?) AS active30 FROM pip_installations`);
  const series = db.prepare(`SELECT registered_day AS date, count(*) AS n FROM pip_installations
    WHERE registered_day BETWEEN ? AND ? GROUP BY registered_day`);
  let dirty = true, writtenDay;
  function record(input) {
    if (!input || typeof input !== 'object' || Object.keys(input).sort().join(',') !== 'id,version' ||
      typeof input.id !== 'string' || !/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/.test(input.id) ||
      typeof input.version !== 'string' || !/^\d{1,5}\.\d{1,5}\.\d{1,5}(?:-local)?$/.test(input.version)) return false;
    const today = day(clock());
    if (upsert.run(input.id, today, input.version, today).changes) dirty = true;
    return true;
  }
  function summary() {
    const now = clock(), today = day(now), first = day(now - 29 * days);
    const counts = new Map(series.all(first, today).map(row => [row.date, row.n]));
    const daily = Array.from({ length: 30 }, (_, i) => {
      const date = day(now - (29 - i) * days);
      return { date, count: counts.get(date) || 0 };
    });
    return { asOf: new Date(now).toISOString(), ...totals.get(today, today, day(now - 6 * days), today, first, today), daily };
  }
  function publish(dir) {
    if (!dirty && writtenDay === day(clock())) return;
    const data = summary();
    for (const [name, text] of [['summary.json', JSON.stringify(data, null, 2)], ['dashboard.html', render(data)]]) {
      const file = path.join(dir, name);
      fs.writeFileSync(file + '.tmp', text, { mode: 0o600 });
      fs.renameSync(file + '.tmp', file);
    }
    writtenDay = data.asOf.slice(0, 10);
    dirty = false;
    return data;
  }
  return { record, summary, publish, close: () => db.close() };
}

function render(data) {
  const max = Math.max(1, ...data.daily.map(d => d.count));
  const bars = data.daily.map(d => `<div title="${d.date} · ${d.count}" style="--bar:${d.count * 100 / max}%"><b>${d.count || ''}</b><i></i><small>${d.date.slice(-2)}</small></div>`).join('');
  const numbers = [['First launches', data.installs], ['New today', data.newToday], ['Active today', data.today],
    ['Active in 7 days', data.active7], ['Active in 30 days', data.active30]];
  return `<!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Pip · Installations</title><style>
*{box-sizing:border-box}body{background:#071623;color:#e3f3ff;font:16px/1.5 "Segoe UI",sans-serif;margin:8vh auto;padding:0 4%;max-width:1200px}
header{display:flex;align-items:center;gap:20px}svg,strong{color:#72dfff}strong{display:block;font-size:clamp(26px,3.5vw,48px);line-height:1.2}
section{display:grid;grid-template-columns:repeat(auto-fit,minmax(145px,1fr));gap:12px;margin:28px 0}
article,figure{border:1px solid #254459;background:#0e2333;border-radius:12px;padding:18px}p,small,article{color:#a6c5da}
figure{margin:0;overflow:auto}main{display:flex;gap:4px;min-width:700px;height:242px;padding-top:32px}
main div{flex:1;display:flex;flex-direction:column;align-items:center;justify-content:flex-end;font-size:13px}
i{background:#62cff5;width:78%;height:var(--bar);flex:none;border-radius:3px 3px 0 0}small{padding-top:6px}
</style><header><svg width="60" height="46" viewBox="0 0 60 46" fill="none" stroke="currentColor" stroke-width="6" stroke-linecap="round"><path d="M9 9v12 M44 15l9 -3 M20 33q10 11 20 0"/></svg>
<h1>Pip installations</h1></header><section>${numbers.map(([label, n]) => `<article>${label}<strong>${n}</strong></article>`).join('')}</section>
<h2>First launches by day</h2><figure><main>${bars}</main><p>${data.daily[0].date} to ${data.daily[29].date} UTC</p></figure>
<p>Last change or daily refresh at ${data.asOf.slice(0, 19).replace('T',' ')} UTC. Each active total counts distinct Pip IDs through today. Windows overlap.</p>
<p>First launch means the first successful report. Offline installs and pilots who opt out can be missing. A new ID counts again.</p></html>`;
}

function createServer(counter) {
  let tokens = 120, last = performance.now();
  const server = http.createServer({ maxHeaderSize: 8192, requestTimeout: 10000, headersTimeout: 8000,
    connectionsCheckingInterval: 3000 }, async (req, res) => {
    const send = code => { res.writeHead(code, { 'Cache-Control': 'no-store', Connection: 'close' }); res.end(); };
    if (req.method === 'GET' && req.url === '/health') return send(200);
    if (req.method !== 'POST' || req.url !== '/v1/activations') return send(404);
    if (req.headers.origin || req.headers['content-encoding'] ||
        !/^application\/json(?:;\s*charset=utf-8)?$/i.test(req.headers['content-type'] || '')) return send(415);
    if (Number(req.headers['content-length']) > 256) return send(413);
    const now = performance.now();
    tokens = Math.min(120, tokens + (now - last) / 50);
    last = now;
    if (tokens < 1) return send(429);
    tokens--;
    let input;
    try {
      let body = '', size = 0;
      for await (const chunk of req.iterator({ destroyOnReturn: false })) {
        if ((size += chunk.length) > 256) return send(413);
        body += chunk.toString('utf8');
      }
      input = JSON.parse(body);
    } catch { return send(400); }
    try { send(counter.record(input) ? 204 : 400); }
    catch { send(503); }
  });
  server.maxConnections = 128;
  server.setTimeout(10000);
  return server;
}

if (require.main === module) {
  const dir = path.join(__dirname, 'data');
  fs.mkdirSync(dir, { recursive: true, mode: 0o700 });
  const counter = openCounter(path.join(dir, 'usage.sqlite'));
  function refresh() {
    try {
      const s = counter.publish(dir);
      if (s) console.log(s.asOf, 'Installs', s.installs, 'New today', s.newToday, 'Active today', s.today, '7d', s.active7, '30d', s.active30);
    } catch { console.error('Dashboard refresh failed. Check disk space and permissions.'); }
  }
  refresh();
  const timer = setInterval(refresh, 60000);
  const server = createServer(counter);
  server.listen(Number(process.env.SERVER_PORT || process.env.PORT || 38472),
    process.env.SERVER_PORT || process.env.PORT ? '0.0.0.0' : '127.0.0.1', () => console.log('Pip counter listening on', server.address().port));
  function shutdown() {
    clearInterval(timer);
    server.close(() => { refresh(); counter.close(); });
  }
  process.once('SIGINT', shutdown);
  process.once('SIGTERM', shutdown);
}
module.exports = { openCounter, createServer, render };
