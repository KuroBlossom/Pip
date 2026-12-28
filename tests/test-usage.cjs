'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');
const { randomUUID } = require('node:crypto');
const { DatabaseSync } = require('node:sqlite');
const fs = require('node:fs');
const path = require('node:path');
const { openCounter, createServer } = require('../src/Usage');
const install = () => ({ id: randomUUID(), version: '0.6.6' });
const temp = t => {
  const dir = fs.mkdtempSync(path.join(require('node:os').tmpdir(), 'pip-counter-'));
  t.after(() => fs.rmSync(dir, { recursive: true, force: true }));
  return dir;
};

test('UTC windows include today, deduplicate, expire and reactivate installs', t => {
  const dir = temp(t);
  const start = Date.parse('2026-12-31T23:59:59Z');
  let now = start;
  const c = openCounter(':memory:', () => now);
  t.after(() => c.close());
  const a = install();
  assert.ok(c.record(a));
  c.record(a);
  assert.equal(c.publish(dir).installs, 1);
  c.record(a);
  assert.equal(c.publish(dir), undefined);
  now += 1000;
  assert.equal(c.publish(dir).today, 0);
  c.record(install());
  for (const [age, week, month] of [[6,2,2],[7,1,2],[8,0,2],[29,0,2],[30,0,1],[31,0,0]]) {
    now = start + age * 86400000;
    const s = c.summary();
    assert.deepEqual([s.installs, s.active7, s.active30, s.newToday], [2,week,month,0]);
    assert.equal(s.daily.reduce((n, d) => n + d.count, 0), month);
  }
  c.record(a);
  assert.equal(c.summary().today, 1);
  assert.equal(c.summary().newToday, 0);
  c.publish(dir);
  for (const f of ['summary.json','dashboard.html']) assert.ok(!fs.readFileSync(path.join(dir, f),'utf8').includes(a.id));
});

test('Old registration migrates once and keeps original day and version across restarts', t => {
  const filename = path.join(temp(t),'counter.sqlite');
  const a = install();
  const old = new DatabaseSync(filename);
  old.exec('CREATE TABLE pip_installations(pip_id TEXT PRIMARY KEY, registered_day TEXT NOT NULL, first_version TEXT NOT NULL) WITHOUT ROWID');
  old.prepare('INSERT INTO pip_installations VALUES (?,?,?)').run(a.id,'2026-01-01','0.6.5-local');
  old.close();
  let now = Date.parse('2026-12-28');
  const c = openCounter(filename, () => now);
  assert.equal(c.summary().active30, 0);
  c.record(a);
  now -= 86400000;
  c.record(a);
  c.close();
  const again = openCounter(filename, () => now + 86400000);
  assert.equal(again.summary().today, 1);
  again.close();
  const db = new DatabaseSync(filename);
  assert.deepEqual({...db.prepare('SELECT * FROM pip_installations').get()}, {
    pip_id:a.id, registered_day:'2026-01-01', first_version:'0.6.5-local', last_active_day:'2026-12-28'
  });
  db.close();
});

test('Only strict write-only registration and health are public', async t => {
  const c = openCounter(':memory:'), server = createServer(c);
  t.after(() => { server.close(); c.close(); });
  await new Promise(ok => server.listen(0,'127.0.0.1',ok));
  const url = 'http://127.0.0.1:' + server.address().port;
  const send = (payload,extra={}) => fetch(url+'/v1/activations',{method:'POST',
    headers:{'Content-Type':'application/json',...extra},body:JSON.stringify(payload)});
  const a = install();
  for (const bad of [null, [], {}, {...a,place:'s11'}, {...a,name:'pilot'}, {...a,id:'bad'},
    {...a,version:'invalid'}, {...a,last_active_day:'2026-01-01'}]) assert.equal((await send(bad)).status,400);
  assert.equal((await send(a,{origin:'https://example.org'})).status,415);
  assert.equal((await send('x'.repeat(256))).status,413);
  assert.equal(c.summary().installs,0);
  assert.equal((await fetch(url+'/health')).status,200);
  for (const path of ['/v1/activations','/v1/activity','/data/dashboard.html','/data/summary.json','/data/usage.sqlite'])
    assert.equal((await fetch(url+path)).status,404);
  const results = await Promise.all([send(a),send(a)]);
  for (const r of results) { assert.equal(r.status,204); assert.equal(await r.text(),''); }
  assert.equal(c.summary().installs,1);
});
