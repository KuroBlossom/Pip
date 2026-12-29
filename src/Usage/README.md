# Pip installation counts

Starting with Pip 0.6.9, pilots must opt in before Pip reports to the dedicated HTTPS service. Existing opt-outs stay off. Earlier builds with default sharing enabled can still report until updated. Historical counts include those builds. The service uses Node.js 24 and built-in SQLite. It has no access to the game or the Community database.

## Reading the dashboard

In the hosting panel, open the counter’s **Files → data** and download **dashboard.html**. Open it locally. It contains the latest aggregate snapshot and a 30-day chart of first registrations. Download a fresh copy for newer numbers. **summary.json** has the same data. The console also shows a summary at startup, on changes and at UTC rollover. Reports refresh within a minute. Keep this folder private.

- **First launches** counts distinct random Pip IDs ever received. A first registration can happen later than a first launch. An installation first appears when its first report succeeds. Pilots who decline sharing in 0.6.9 may still have an earlier record.
- **New today** counts IDs first received today. **Active today** includes returning installs.
- **Active in 7 days** includes today and the previous six UTC dates. **Active in 30 days** includes today and the previous 29. These are overlapping windows. An ID counts once per window, including when Pip stays open across midnight.
- Activity means Pip was running. Multiple Windows accounts, ID replacements, opt-outs, offline sessions and sessions shorter than the startup delay affect the count. A public client cannot prove uniqueness. Requests can be fabricated. Never treat an ID as a credential or use these estimates to grant privileges.

## Operations

Run `node src/Usage/index.js` locally with PORT and SERVER_PORT unset for loopback port 38472. On Bot-Hosting deploy only index.js and LICENSE to a separate Node 24 application. Use the assigned SERVER_PORT behind HTTPS. Keep a single instance and preserve data/usage.sqlite across updates. Back it up privately with the service stopped. Never expose the data folder through a static site. The service writes no request or IP logs. Hosting infrastructure can see network addresses.

GET /health returns 200. POST /v1/activations accepts a lowercase UUIDv4 in `id` and a three-part Pip version in `version` as JSON, returning 204 for both first and repeat submissions. The database uses server UTC dates. It stores the first version and registration day, then advances only the last active day. There is no remote lookup or dashboard route. Only the operator can inspect the private database. To honor a removal request, turn off reporting on the client, delete that ID's row from pip_installations privately and restart the service to refresh the snapshot. Account for any retained backups.

Run `node tests/test-usage.cjs` for synthetic tests. The desktop checks use loopback with fresh test IDs. Avoid production test submissions because they count as installs.
