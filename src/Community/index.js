'use strict';
// Pip Community. Node 24, no packages. This service never reads game data.
const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const { DatabaseSync } = require('node:sqlite');
const { createHash, timingSafeEqual } = require('node:crypto');
const catalog = fs.readFileSync(path.join(__dirname, 'places.txt'), 'utf8').trim().split(/\r?\n/).map(s => s.split('|'));
const places = new Set(catalog.map(row => row[0]));
if (catalog.length !== places.size || catalog.some(r => r.length !== 5 || !/^[sco]\d+$/.test(r[0]))) throw Error('Invalid catalog');
const digest = text => createHash('sha256').update(text).digest();
const utc = () => Math.floor(Date.now() / 1000);

function store(filename, clock = utc) {
  const db = new DatabaseSync(filename);
  db.exec("PRAGMA busy_timeout=3000; PRAGMA secure_delete=ON; PRAGMA foreign_keys=ON;");
  db.exec([
    'CREATE TABLE IF NOT EXISTS places(id TEXT PRIMARY KEY,name TEXT,system TEXT,planet TEXT,moon TEXT)',
    'CREATE TABLE IF NOT EXISTS hourly(place TEXT REFERENCES places(id),hour INTEGER,visits INTEGER NOT NULL, PRIMARY KEY(place,hour)) WITHOUT ROWID',
    'CREATE TABLE IF NOT EXISTS recent(place TEXT REFERENCES places(id),at INTEGER,visits INTEGER NOT NULL, PRIMARY KEY(at,place)) WITHOUT ROWID',
    'CREATE TABLE IF NOT EXISTS retries(hash BLOB PRIMARY KEY,expiry INTEGER NOT NULL) WITHOUT ROWID',
    'CREATE INDEX IF NOT EXISTS expiry_index ON retries(expiry)',
    "CREATE VIEW IF NOT EXISTS visit_report AS SELECT datetime(h.hour,'unixepoch') AS hour_utc,p.name AS location,p.system,p.planet,p.moon,h.visits FROM hourly h JOIN places p ON p.id=h.place"
  ].join(';\n'));
  const addPlace = db.prepare('INSERT INTO places VALUES(?,?,?,?,?) ON CONFLICT(id) DO UPDATE SET name=excluded.name,system=excluded.system,planet=excluded.planet,moon=excluded.moon');
  db.exec('BEGIN IMMEDIATE');
  for (const row of catalog) addPlace.run(...row);
  db.exec('COMMIT');
  const clearVisits = db.prepare('DELETE FROM recent WHERE at<=?');
  const clearTokens = db.prepare('DELETE FROM retries WHERE expiry<=?');
  function purge(now = clock()) { clearVisits.run(now - 1800); clearTokens.run(now); }
  purge();
  const token = db.prepare('INSERT OR IGNORE INTO retries VALUES(?,?)');
  const live = db.prepare('INSERT INTO recent VALUES(?,?,1) ON CONFLICT(at,place) DO UPDATE SET visits=visits+1');
  const hour = db.prepare('INSERT INTO hourly VALUES(?,?,1) ON CONFLICT(place,hour) DO UPDATE SET visits=visits+1');
  const rows = db.prepare('SELECT place,sum(visits) visits,sum((at>?) * visits) last5,sum((at>?) * visits) last15,max(at)/60*60 latest FROM recent GROUP BY place');
  const history = db.prepare('SELECT place,sum((hour>=?)*visits) day,sum((hour>=?)*visits) week,sum((hour>=?)*visits) month,sum(visits) total FROM hourly GROUP BY place');
  const days = db.prepare("SELECT date(hour,'unixepoch') date,sum(visits) visits FROM hourly WHERE hour>=? GROUP BY date ORDER BY date");
  function activity(input) {
    const now = clock(), today = now - now % 86400, month = today - 29 * 86400;
    let duplicate = false;
    if (input !== undefined) {
      if (!input || typeof input !== 'object' || Object.keys(input).sort().join(',') !== 'place,token' ||
          typeof input.token !== 'string' || !/^[0-9a-f]{64}$/.test(input.token) || !places.has(input.place))
        throw new TypeError('Invalid visit');
      db.exec('BEGIN IMMEDIATE');
      try {
        purge(now);
        duplicate = token.run(digest(input.token), now + 1800).changes === 0;
        if (!duplicate) {
          live.run(input.place, now);
          hour.run(input.place, now - now % 3600);
        }
        db.exec('COMMIT');
      } catch (err) { db.exec('ROLLBACK'); throw err; }
    } else purge(now);
    return { now, rows: rows.all(now - 300, now - 900), history: history.all(today, today - 6 * 86400, month), days: days.all(month), duplicate };
  }
  function exportHours(file) {
    const columns = ['hour_utc','location','system','planet','moon','visits'];
    const query = db.prepare('SELECT * FROM visit_report ORDER BY hour_utc,location');
    const output = fs.openSync(file, 'w', 0o600);
    try {
      fs.writeSync(output, columns.join(',') + '\r\n');
      for (const row of query.iterate()) {
        const values = columns.map(k => typeof row[k] === 'number' ? row[k] : '"' + row[k].replaceAll('"','""') + '"');
        fs.writeSync(output, values.join(',') + '\r\n');
      }
    } finally { fs.closeSync(output); }
  }
  return { activity, purge, exportHours, close: () => db.close() };
}

function serve(data, code = '') {
  let budget = 90, writes = 20, tick = 0;
  const server = http.createServer({ maxHeaderSize: 4096, requestTimeout: 10000, headersTimeout: 8000 }, async (req, res) => {
    const send = (status, data = {}) => {
      res.writeHead(status, {'Content-Type':'application/json', 'Cache-Control':'no-store', 'X-Content-Type-Options':'nosniff', ...(status === 200 ? {} : {Connection:'close'})});
      res.end(JSON.stringify(data));
    };
    if (req.headers.origin || req.headers['sec-fetch-site']) return send(403);
    if (code && !timingSafeEqual(digest(req.headers.authorization || ''),digest('Bearer ' + code))) return send(401);
    const read = req.method === 'GET' && req.url === '/v1/activity';
    if (!read && !(req.method === 'POST' && req.url === '/v1/checkin')) return send(404);
    const now = utc();
    if (now > tick) {
      budget = Math.min(90, budget + (now-tick)*10);
      writes = Math.min(20, writes + (now-tick)*2);
      tick = now;
    }
    if (budget <= 0 || (!read && writes <= 0)) return send(429);
    budget--;
    if (!read) writes--;
    let visit;
    if (read && (req.headers['transfer-encoding'] || +req.headers['content-length'] > 0)) return send(400);
    if (!read) {
      if (!/^application\/json(?:\s*;\s*charset=utf-8)?$/i.test(req.headers['content-type'] || '')) return send(415);
      if (+req.headers['content-length'] > 256) return send(413);
      try {
        let body = '';
        for await (const chunk of req) {
          if (body.length + chunk.length > 256) return send(413);
          body += chunk.toString('latin1');
        }
        visit = JSON.parse(body);
      } catch { return send(400); }
    }
    try { send(200, data.activity(visit)); }
    catch (err) { send(err instanceof TypeError ? 400 : 503); }
  });
  server.maxConnections = 100;
  server.setTimeout(12000);
  const sweep = setInterval(() => {
    try { data.purge(); } catch { console.error('Database cleanup failed. Check disk space.'); }
  }, 15000).unref();
  server.on('close', () => clearInterval(sweep));
  return server;
}

if (require.main === module) {
  const dir = process.env.PIP_DATA_DIR || path.join(__dirname, 'data');
  fs.mkdirSync(dir, { recursive: true, mode: 0o700 });
  const data = store(path.join(dir, 'visits.sqlite'));
  if (process.argv.includes('--report') || process.argv.includes('--init') || process.argv.includes('--export')) {
    if (process.argv.includes('--export')) data.exportHours(path.join(dir, 'visits-hourly.csv'));
    if (process.argv.includes('--report')) console.table(data.activity().history.sort((a,b)=>b.total-a.total)
      .map(row=>({...row, place:catalog.find(p=>p[0]===row.place)[1]})));
    data.close();
  } else {
    const hosted = !!process.env.SERVER_PORT;
    const port = Number(hosted ? process.env.SERVER_PORT : process.env.PIP_LOCAL_PORT || 38471);
    const codePath = path.join(__dirname, 'access-code.txt');
    const code = hosted ? (process.env.PIP_ACCESS_CODE || (fs.existsSync(codePath) ? fs.readFileSync(codePath, 'utf8').trim() : '')) : '';
    if (hosted && !/^[A-Za-z0-9_-]{32,128}$/.test(code)) throw Error('Set a private PIP_ACCESS_CODE or access-code.txt before hosting.');
    const server = serve(data, code);
    server.on('error', e => { console.error('Community could not listen on port ' + port + ' (' + e.code + ').'); process.exitCode = 1; });
    server.listen(port, hosted ? '0.0.0.0' : '127.0.0.1', () => console.log('Pip Community listening on port ' + port + (hosted ? ' (private)' : ' (this PC only)')));
    function finish() { server.close(()=>data.close()); }
    process.once('SIGTERM', finish);
    process.once('SIGINT', finish);
  }
}
module.exports = { store, serve };
