# Pip Community preview

## Try it on one PC

1. Quit any running Pip from the tray. This preview shares the existing Pip profile and pairing. It skips public updates.
2. Extract the Windows bundle to a writable folder. The local server and the optional setup helper need [Node.js 24](https://nodejs.org/). There are no npm dependencies.
3. Double-click **Start Community.cmd**, then choose **Turn on Community**. A small server runs on this PC at 127.0.0.1 port 38471. Keep its minimized console open. Close that console to stop the server. Other pilots cannot see these visits.
4. Type a name, select the suggestion, then click **Check in**. Pip also accepts voice commands with the microphone enabled. No game connection is needed to check in or browse totals. If the panel is closed, right-click Pip and choose **Community**.

## Share a private test on Bot-Hosting

Use a separate [Application running Node.js 24](https://bot-hosting.net/docs/deployments/types-and-runtimes). Leave any existing bot's files, entry point and port alone. Check the plan's costs, uptime and storage terms before creating it. Do not enable a public file browser or use a static site.

1. In your application open [Domains](https://bot-hosting.net/docs/guides/link-a-domain) and click **Activate domains**. Copy the canonical HTTPS address ending in .apps.bot-hosting.cloud. Check that it belongs to your deployment.
2. In the Windows preview folder, with Pip closed, double-click **Set up Bot-Hosting.cmd** and paste that address. The helper runs locally. It creates **CommunityServer.txt** next to Pip.exe and a **Private upload** folder. The new private code is stored in both locations. Keep these files out of Git, screenshots and shared ZIPs.
3. Upload **the three files inside Private upload** to the deployment root. Check that index.js, places.txt and access-code.txt are side by side. Use index.js as the startup file. Start the app. It uses the assigned SERVER_PORT and listens on 0.0.0.0. You should see a listening message. A node:sqlite experimental warning on Node 24 is expected.
4. Open Pip.exe and choose **Community** from the tray. Check the server address before turning it on. Once you have configured a server, Start Community.cmd also opens this panel without starting a local server. Refresh to verify it connects. The shared database starts empty. Local trial visits stay on your PC.
5. To invite a trusted tester, give them the clean preview ZIP and send CommunityServer.txt privately. They place it next to Pip.exe before launching. All holders can read counts and submit visits. There are no individual accounts. To withdraw access, change the shared code on the host and in the clients, then restart both. A shared code and basic request limits are for private testing only.

**Manual setup with the server ZIP**. Extract index.js and places.txt directly into the Node app root. Generate a random 64-character hex code with a password manager. Put the code on a single line in access-code.txt there or set PIP_ACCESS_CODE on the host. The environment variable takes priority. On the PC, create CommunityServer.txt beside Pip.exe. Its first line is the HTTPS origin only, its second line is the same private code. Use this for a custom HTTPS domain too. No URL paths, queries, redirects or plain HTTP hosts.

If the server is offline, check the application console, Node version, address and matching code. A normal browser visit to the root will not show a dashboard. Pip reads the protected API. To return to this PC only, turn off Community, quit Pip, move CommunityServer.txt to a safe place outside the preview folder and run Start Community.cmd again.

## Ask Pip

- “Pip, check in.” Say a location when prompted.
- “Pip, check in at Grim HEX.” Say “confirm” or “cancel” within 30 seconds. For ambiguous matches choose “first” or “second” and confirm the name. A location is never supplied from telemetry.
- “Pip, what's the busiest station right now?” More recent check-ins carry more weight. Ages under five minutes count four points, five to under fifteen count two, and fifteen to under thirty count one. Ties are called out.
- “Pip, what's the busiest city in the last fifteen minutes?” Explicit 5, 15 and 30 minute questions use raw counts. Pick the corresponding table column to sort it.
- “Pip, what's the busiest outpost today?” Also try “over the last seven days”, “over the last thirty days” or “of all time”.
- “Pip, any Pippers around Hurston?” or “Pip, any Pippers nearby?” Nearby needs an exact local match from fresh in-game data. Optional arrival alerts use the same downloaded board in Verbose mode.

## Counts and privacy

Community is off by default. Turning it on saves the choice for this server on this Windows account and refreshes the same whole board about every 45 seconds. Clicking Refresh or asking for a count also loads the board. Times use the server clock. Recent displays the last refresh and last visit in local time, rounded down to the minute for visits. History shows today, the last 7 or 30 UTC dates including today, and lifetime totals. Its chart always covers all places. Hover over bars to see daily counts. Columns sort by the period selected.

Only voluntary check-ins count. These numbers cannot measure unique users, online population, a specific shard or actual time spent. One visit does not end a different visit. There is no check-out. The same running client reuses a random retry code for a place for 30 minutes. A restart can count a new visit. A shared code authorizes the connection. Each visit body contains only a catalog ID and its random retry code. No pilot name, game identity, location reading, voice, transcript or telemetry is submitted. The hosting provider can see IP addresses and may keep network logs or backups.

The server removes visits from recent answers at 30 minutes. It clears expired per-second counts and separate retry hashes on reads, submissions, startup and about every 15 seconds while running. A stopped server can retain expired rows until it starts. Hourly place totals persist. Sparse counts can reveal a visit to someone who already knows the pilot's plans. Turning off Community stops polling and clears the local board. Resetting Pip does not remove server totals or the separately managed connection file.

## Pip ID

Pip creates a random UUID on first launch even when offline. Copy ID and Copy for support are in Settings → Memory. The second option includes the current version. Neither contacts the server. Activation is measured at first confirmed registration, which can be later than the download or first launch.

Registration is a one-time action with its own confirmation. For a local test, start the included Community server, then select Register in Memory. To use a private deployment, first configure the HTTPS origin and shared code as above and restart Pip. Registration works independently of the Community switch. No background requests carry the ID.

The server adds the pip_installations table and activation_report view on startup without clearing existing history. Back up data before upgrading. For an existing private server, update index.js and places.txt together, preserve the data directory and existing access code, then restart. POST /v1/activations accepts just a random UUIDv4 and a Pip version. First registration wins. It records the UTC registration date, not a history of launches. There is no HTTP lookup or list of IDs. The ID is never attached to a visit.

Use these commands in the server folder with access to the private database.

- `node index.js --activations` shows registered IDs counted by day and first version. This count excludes unregistered copies. It does not measure active users or downloads.
- `node index.js --lookup <pip-id>` shows the first registered version and day for a support case. Replace the placeholder with the full lowercase ID. Keep IDs out of shared consoles, chat logs and public issues.
- For a removal request, handle it privately. The operator can remove that ID's entry from pip_installations using a database editor. Local reset, uninstall and turning off Community do not erase it. Consider backup retention separately.

Use IDs only to correlate reports. A copied ID proves no ownership and must never grant account access, items or privileges.

## Keep the data

The server creates data/visits.sqlite beside index.js. Keep this folder across upgrades and never replace it with test data. Use one running instance per file. Before moving it, stop the service cleanly and back up the whole data folder privately. Only add locations with fresh catalog IDs. IDs must keep the same meaning across versions.

Use **History** in the app or inspect the **visit_report** view in the SQLite file in Bot-Hosting's Files tab. It contains hour_utc, location, system, planet, moon and visits. With a local copy, run `node index.js --report` in the server directory for rankings, or `node index.js --export` for data/visits-hourly.csv. The CSV contains hourly totals only. The station, city and outpost names come from a fixed [UEX terminal catalog](https://uexcorp.space/api/documentation/) with common pilot aliases. It is a subset of locations in the game.
