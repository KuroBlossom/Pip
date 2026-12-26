# Flying with Pip

## I can’t find him

Click Pip’s tray icon to bring him back and unlock mouse input. Right-click the icon and choose **Move to corner**. If the game hides the overlay, try borderless or windowed mode and turn on **Stay on top**.

## Pip is waiting for the game

Start Star Citizen on the same PC. Under **Options → Comms, FOIP, VR & Head Tracking**, set **Local Services Access** to **Local Only** and enable **Game Telemetry**. Leave **Game Telemetry Actions** off.

Right-click Pip, choose **Connect to Star Citizen** and enter the current **Game Telemetry Passphrase**. Never enter your account password. Use **Save & connect** for automatic reconnection while Pip runs. For one session, uncheck the remember option. If the game’s passphrase changes, use **Forget passphrase** before pairing again.

## I can see Pip but there’s no timer

- Under **Settings → Companion**, choose **Verbose** or **Non-verbose**. **Face only** hides the instruments. **Alerts only** limits the quantum countdown to the final seconds.
- Under **Flight HUD**, set **Quantum HUD** to **Live timer**. If Star Citizen omits the ETA, Pip shows how long he has observed the jump.
- Track a contract in the game and choose **Pinned** under **Tracked mission** to keep its objective on screen. Only the current tracked contract is available. Some details arrive a little later.

## Weather

**Settings → Weather** offers two separate choices. You can use either independently.

### Private weather study

Local recording starts off for new users. Enable it and save. While connected on Nyx I, Pip samples available readings about every five seconds. Mark **Storm** at onset and **Clear** in good weather. The local buttons, tray menu and voice commands all keep your marks on this PC.

- Stay on foot outdoors or landed in one area for three minutes before marking. Leave at least ten minutes between marks in that area and mode. Changes of location, data gaps, sudden pressure changes or large altitude changes can interrupt a sample. Cabin conditions may differ from the weather outside.
- The first goal is three usable clear and three storm marks in one area and mode. Pip compares changes in temperature, pressure and, when available, density. Flight records, rain, snow and fog are kept for review. Unmarked time stays unknown.
- Only guesses saved 60 to 70 seconds before a later eligible mark can score. A storm guess followed by a clear mark counts as a false alarm. Matches only describe the moments you marked. There are no storm alerts.
- **Open log folder** shows `readings.csv` and `observations.csv` under `%LOCALAPPDATA%\PipFace\Nyx-I`. They can include timestamps, named area, movement mode, visit code, air conditions, body temperature, altitude, flight instruments, marks and experimental guesses. The respective caps are 128 MiB and 8 MiB. Turn recording off to stop sampling. To erase the study alone, quit Pip and remove those two files.

### Public eyewitness survey

**Open GitHub form** opens a [blank survey](https://github.com/KuroBlossom/Pip/issues/new?template=nyx-weather.yml). Report your visual impression, your own guess and the result of one minute watching a landmark. Include watches with no storm. Keep the default title. No telemetry, prediction scores, game readings, attachments or personal details, please.

Your GitHub username and answers become public only when you submit the issue. KuroBlossom can count the choices to compare signs and outcomes. GitHub hosts public issues until removal. To withdraw a report from future counts, edit the issue and untick consent or ask the maintainer for removal. Closing an issue alone does not withdraw it. Previously downloaded copies may remain.

## Voice and names

Set or clear **Pilot name** in **Companion**. It appears on screen. In **Sayings**, `{name}` falls back to “pilot” when blank. The wake word is always “Pip”.

**Voice** is off by default. When enabled, Pip listens while running using your default microphone and local English Windows speech recognition. Check the status in **Settings → Voice** and verify Windows microphone access if needed. Say the whole phrase together. For a custom shortcut, try `jump time = are we there yet` and say “Pip, jump time”. Pip answers on screen and does not send game controls. **Face only** hides answers. Say “Pip, stop listening” or use the tray menu to turn voice off.

## How do I update?

Use the [latest Windows ZIP](https://github.com/KuroBlossom/Pip/releases/latest/download/Pip-win-x64.zip). Starting with 0.5.1, you can also right-click the face or tray icon and choose **Check for updates**. A manual check shows a skipped release again. Clear **Check GitHub when Pip opens** to disable automatic checks.

Pip reads GitHub’s public release information over HTTPS. GitHub sees your IP address and the current app version. The update request contains no game data or passphrases. Before installing, Pip verifies the release signature, file size and SHA-256 hash. This is separate from Windows publisher verification. The EXE has no Windows publisher certificate.

**Install** replaces only Pip.exe and keeps the old executable alongside it as a .previous file. Quit and reopen Pip for the new version. If the folder is read-only, extract the latest ZIP into a folder you can write to. You never need to reset Pip to install an update. The last saved profile is retained as `profile.json.previous` in the same private folder as your current save.

## How can I control my data?

This is Pip’s privacy policy. [Update checks](#how-do-i-update) contact GitHub automatically unless you turn them off. The optional [eyewitness survey](#public-eyewitness-survey) opens in your browser. GitHub processes requests under its [privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement).

Pip uses your mouse position for optional glances and reads local game telemetry for reactions. He keeps the briefing in memory while tracked and connected. Settings, optional pilot name, voice shortcuts, custom lines, bond, counters, recent visit and care times, learned habits and optional weather files stay under `%LOCALAPPDATA%\PipFace`. There is one Pip per Windows account. The app sends no telemetry to the developer and saves no microphone recordings or transcripts.

Windows protects a remembered telemetry phrase for the current Windows account. **Pause auto-connect** stops reconnection. **Forget passphrase** removes the current pairing. **Settings → Reset Pip** asks for confirmation before clearing memories, preferences, local weather files, sayings, saved pairings and old Pip backups. This cannot be undone.

To uninstall, quit Pip and delete his extracted folder. To remove remaining local saves, also remove `%LOCALAPPDATA%\PipFace`.

## Support and privacy questions

[Contact @KuroBlossom through GitHub Issues](https://github.com/KuroBlossom/Pip/issues/new). For a bug, include the Pip version, Windows version, what you were doing and what you expected to see. A general description is enough for privacy questions.

**Issues are public.** Keep passphrases, account information, identifiable screenshots, telemetry and save files out of your report.
