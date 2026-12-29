# Flying with Pip

## I can’t find him

Right-click Pip’s system tray icon and choose **Bring to main monitor**. Pip reappears at the bottom right of your main display, saves that spot and turns off click-through. **Move to corner** keeps him on his current display. If the game hides the overlay, try borderless or windowed mode and turn on **Stay on top**.

## Pip is waiting for the game

Start Star Citizen on the same PC. Under **Options → Comms, FOIP, VR & Head Tracking**, set **Local Services Access** to **Local Only** and enable **Game Telemetry**. Leave **Game Telemetry Actions** off.

Right-click Pip, choose **Star Citizen → Connect to Star Citizen** and enter the current **Game Telemetry Passphrase**. Never enter your account password. Use **Save & connect** for automatic reconnection while Pip runs. For one session, uncheck the remember option. If the game’s passphrase changes, use **Forget passphrase** before pairing again.

## I can see Pip but there’s no timer

- Under **Settings → Companion**, choose **Verbose** or **Non-verbose**. **Face only** hides the instruments. **Alerts only** limits the quantum countdown to the final seconds.
- Under **Flight HUD**, set **Quantum HUD** to **Live timer**. If Star Citizen omits the ETA, Pip shows how long he has observed the jump.
- Track a contract in the game and choose **Pinned** under **Tracked mission** to keep its objective on screen. Only the current tracked contract is available. Some details arrive a little later.

## Voice and names

Set or clear **Pilot name** in **Companion**. Pip uses it out loud and on screen. In **Companion → Custom sayings**, use `{name}` to include your name. It falls back to “pilot” when blank. Start a voice request with “Pip”. Trading also supports short follow-ups without the wake word.

**Hearing Pip.** Relay is on by default. Try **Settings → Voice & Mic → Hear Pip**. Check **Let Pip speak**, the **Voice volume** slider (0% mutes speech), your Windows audio output and the **Companion** speech setting. **Face only** hides automatic messages and silences speech. You can mute **Spoken voice** independently of sound effects. The first line can take a moment to load. Speech is generated locally, and unusual names may sound different than expected.

**Talking to Pip.** The microphone starts off. Enable **Settings → Voice & Mic → Microphone** and save. Check the status there and verify Windows microphone access and local English speech recognition. Wait for Pip to finish speaking and say the whole phrase together. Expand **Voice commands and custom phrases** for shortcuts. Try `jump time = are we there yet` and say “Pip, jump time”. Pip does not send game controls. Say “Pip, stop listening” or use the tray menu to turn listening off.

## Trade desk

**If Pip mishears a name.** Pip compares common pronunciations and spelling slips against the market list on your PC. A short name like “quant” can mean Quantainium or Quantum Fuel. If he asks which one, say the name, “first” or “second”. For one suggestion, answer “yes” or “no”. You have 35 seconds to answer. He keeps the rest of the question while you decide. If he already quoted the wrong single material, try “No, I meant Taranite”. For a mixed load, remove the incorrect item and add the right one.

**First question.** Right-click **Trade desk** to type or enable **Microphone** and say “Pip, where’s the closest place to sell RMC?” Say R, M and C separately. Voice uses a local English grammar with supported phrasings. After a trading answer you have 35 seconds for follow-ups. When the desk has focus, a complete sale question can also work without “Pip”. Check the cargo and numbers in the desk if recognition sounds wrong.

**Location.** Pip uses a recent game location when available. If he can’t place you, answer with a city or enter a location and click **Set**. The override lasts until **Live**, **New trip** or quit. The closest match uses reported orbital distances and prefers a matching city within the same orbit. Flight times assume 0.15 GM/s and four minutes per system crossing. Takeoff, local travel and landing are extra. A safer suggestion filters to UEE city terminals in Stanton. Pip cannot detect threats.

**Cargo.** Say “I have 32 SCU of RMC and 8 of gold”. Compare up to eight materials at a single terminal. Enter your amounts because Pip cannot see your cargo grid. Best fit weighs price, estimated demand, report age and travel. Ask for “highest price”, “freshest report”, “avoid Pyro” or “clear filters”. Click a buyer or say “the second one” to focus follow-ups. Gross assumes a full sale. “I paid 5000” is per SCU. “I paid 100000 total” applies to the current amount. Profit excludes fees and fuel.

**Price watch.** Try “let me know when RMC hits 8000”. A new watch replaces the previous one. It checks immediately and roughly every 30 minutes while Pip runs, including with the desk closed. It alerts once for a matching price with enough forecast demand and a report less than 24 hours old. Say “stop watching” or choose **Cancel watch** to stop. Zero or missing demand is unconfirmed. The oldest record determines age for a mix. Check the terminal before committing.

## Accessories

Use **Settings → Appearance → Try on**. Select an item to see a preview and any remaining requirements. Choose an earned accessory and save. To take it off, click **Remove accessory** in Appearance or select **None** in Try on. Click **Save settings**. Your unlocks stay with you. Time together includes existing game time plus new visible, awake desktop time. The two clocks never double count. You can earn everything without connecting to the game. Pats have a 60-second cooldown across clicks and voice commands. Look under Memory for the countdown. Snacks earn credit every three minutes.

Pip stores your earned items, selection and extra desktop time with your profile. They stay local, independent of Community. Resetting Pip clears them along with the rest of his memories. Earlier builds may discard these new fields when saving.

## Earlier weather studies

Pip 0.5.3 retires the Weather tab and stops recording. Upgrading leaves existing files in `%LOCALAPPDATA%\PipFace\Nyx-I`. To erase just those readings, quit Pip and remove `readings.csv` and `observations.csv` from that folder.

### Public eyewitness survey

GitHub hosts a separate [blank survey](https://github.com/KuroBlossom/Pip/issues/new?template=nyx-weather.yml). Report your visual impression, your own guess and the result of one minute watching a landmark. Include watches with no storm. Keep the default title. No telemetry, prediction scores, game readings, attachments or personal details, please.

Your GitHub username and answers become public only when you submit the issue. KuroBlossom can count the choices to compare signs and outcomes. GitHub hosts public issues until removal. To withdraw a report from future counts, edit the issue and untick consent or ask the maintainer for removal. Closing an issue alone does not withdraw it. Previously downloaded copies may remain.

## How do I update?

Use the [latest Windows ZIP](https://github.com/KuroBlossom/Pip/releases/latest/download/Pip-win-x64.zip). In 0.6.0 and later, right-click Pip and choose **Settings → Check for updates** in the footer. In 0.5.1 through 0.5.3, choose **Check for updates** directly from the right-click menu. A manual check shows a skipped release again. Clear **Check GitHub when Pip opens** during setup or in the update window to disable automatic checks.

Pip reads GitHub’s public release information over HTTPS. GitHub sees your IP address and the current app version. The update request contains no game data or passphrases. Before installing, Pip verifies the release signature, file size and SHA-256 hash. This is separate from Windows publisher verification. The EXE has no Windows publisher certificate.

**Install** replaces only Pip.exe and keeps the old executable alongside it as a .previous file. Quit and reopen Pip for the new version. If the folder is read-only, extract the latest ZIP into a folder you can write to. You never need to reset Pip to install an update. The last saved profile is retained as `profile.json.previous` in the same private folder as your current save.

## How can I control my data?

**Pip ID.** The first launch of an ID-enabled build creates a random UUID on this PC for your Windows account. It stays in `%LOCALAPPDATA%\PipFace\installation.bin`, protected with Windows DPAPI, separately from the companion save. Updates and Reset Pip preserve it. Removing that file with Pip closed gives this installation a fresh ID on next launch. Repair only replaces a damaged or unreadable ID after confirmation. A recovery copy may remain alongside it.

**Settings → Memory** displays the ID. **Copy for support** puts only the ID and app version on your clipboard. Share it privately. Anyone who sees the same ID in two reports can associate them. Leave it out of public GitHub issues.

**Usage sharing starts off in Pip 0.6.9.** Pip runs from a ZIP. When you first open it, you see a privacy notice before any usage reports or automatic update checks. **No thanks**, Escape or closing the window leaves counting off. **Share counts** opts in. **Check GitHub when Pip opens** is independent and starts on for new installations. You can read the full policy in that window or under **Settings → Privacy**.

**Upgrading from 0.6.8 or earlier.** An earlier opt-out stays off. Pip asks for a fresh choice if an older build had sharing on, since it could turn on automatically. Sharing stays off until you agree. If the reporting destination changes, the previous opt-in no longer applies.

**Settings → Memory → Share usage counts** takes effect immediately, even if you close Settings with Cancel. Pip records your choice, the destination and the last successful report day and local ID fingerprint in `%LOCALAPPDATA%\PipFace\usage.json`. Updates and Reset Pip preserve your choice. Pip works offline and queues no history of missed days.

**If you opt in**, Pip waits at least 30 seconds after launch and sends only the random ID and current version to `https://15bfqxei6q.apps.bot-hosting.cloud` over HTTPS. While running, it reports once per UTC day and retries failures with increasing delays. Bot-Hosting can see connection details including your IP. The [counter](src/Usage/README.md) keeps one record per ID with its first version, first registration day and most recent active day until the operator removes it. It receives no pilot name, hardware identifiers, voice, check-ins or game data. Pip never adds the ID to GitHub, UEX or game requests.

Turning sharing off prevents future reports. Removing the local ID or uninstalling leaves the server record in place. For removal, ask @KuroBlossom for a private contact channel and share the ID there. Never post it in a public issue.

**Private Community preview.** When enabled, Pip requests a complete board about every 45 seconds. A confirmed visit sends a catalog ID and random retry token. A remote host sees the network address and shared access code. The server clears recent entries after 30 minutes while running and keeps hourly counts. View the [Community setup and privacy notes](src/Community/README.md) before connecting. The optional setup helpers are in the full Windows ZIP. The in-app updater replaces only Pip.exe.

This is Pip’s privacy policy. [Update checks](#how-do-i-update) contact GitHub automatically unless you turn them off. The optional [eyewitness survey](#public-eyewitness-survey) opens in your browser. GitHub processes requests under its [privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement).

Pip uses your mouse position for optional glances and reads local game telemetry for reactions. He keeps the briefing in memory while tracked and connected. Settings, optional pilot name, voice shortcuts, custom lines, bond, counters, recent visit and care times, and learned habits stay under `%LOCALAPPDATA%\PipFace`. There is one Pip per Windows account. The app sends no telemetry to the developer and saves no microphone recordings or transcripts.

**Trading and UEX.** A trading request can download [public price](https://uexcorp.space/api/documentation/id/get_commodities_prices_all/), terminal, commodity and [orbital tables](https://uexcorp.space/api/documentation/id/get_orbits_distances/) from api.uexcorp.uk over HTTPS. UEX sees the network request, IP address and app version. Pip uses the same requests for everyone, with no game data, pilot name, location, questions or cargo attached. It compares reports locally. The in-memory feed is reused for 30 minutes and manual refreshes are rate limited. If a refresh fails, older quotes can be shown with an offline warning.

Closing Trade desk clears its visible chat when the window is discarded. Filters, cargo, selected offers, manual starting point and a price watch can stay in memory until **New trip** or exit. Quitting clears the market cache as well. Trading history is never written to your profile.

Windows protects a remembered telemetry phrase for the current Windows account. **Pause auto-connect** stops reconnection. **Forget passphrase** removes the current pairing. **Settings → Memory → Reset Pip** asks for confirmation before clearing memories, preferences, sayings, saved pairings and old Pip backups. This cannot be undone.

To uninstall, quit Pip and delete his extracted folder. To remove remaining local saves, also remove `%LOCALAPPDATA%\PipFace`.

## Support and privacy questions

[Contact @KuroBlossom through GitHub Issues](https://github.com/KuroBlossom/Pip/issues/new). For a bug, include the Pip version, Windows version, what you were doing and what you expected to see. A general description is enough for privacy questions.

**Issues are public.** Keep passphrases, account information, identifiable screenshots, telemetry and save files out of your report.
