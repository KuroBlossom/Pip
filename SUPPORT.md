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

## Voice and names

Set or clear **Pilot name** in **Companion**. Pip uses it out loud and on screen. In **Sayings**, use `{name}` to include your name. It falls back to “pilot” when blank. The wake word is always “Pip”.

**Hearing Pip.** Relay is on by default. Try **Settings → Voice → Hear Pip**. Check **Let Pip speak**, the voice volume, your Windows audio output and the **Companion** speech setting. **Face only** hides automatic messages and silences speech. You can mute **Spoken voice** independently of sound effects. The first line can take a moment to load. Speech is generated locally, and unusual names may sound different than expected.

**Talking to Pip.** The microphone starts off. Enable **Settings → Mic → Listen for commands** and save. Check the status there and verify Windows microphone access and local English speech recognition. Wait for Pip to finish speaking and say the whole phrase together. For a custom shortcut, try `jump time = are we there yet` and say “Pip, jump time”. Pip does not send game controls. Say “Pip, stop listening” or use the tray menu to turn listening off.

## Earlier weather studies

Pip 0.5.3 retires the Weather tab and stops recording. Upgrading leaves existing files in `%LOCALAPPDATA%\PipFace\Nyx-I`. To erase just those readings, quit Pip and remove `readings.csv` and `observations.csv` from that folder.

### Public eyewitness survey

GitHub hosts a separate [blank survey](https://github.com/KuroBlossom/Pip/issues/new?template=nyx-weather.yml). Report your visual impression, your own guess and the result of one minute watching a landmark. Include watches with no storm. Keep the default title. No telemetry, prediction scores, game readings, attachments or personal details, please.

Your GitHub username and answers become public only when you submit the issue. KuroBlossom can count the choices to compare signs and outcomes. GitHub hosts public issues until removal. To withdraw a report from future counts, edit the issue and untick consent or ask the maintainer for removal. Closing an issue alone does not withdraw it. Previously downloaded copies may remain.

## How do I update?

Use the [latest Windows ZIP](https://github.com/KuroBlossom/Pip/releases/latest/download/Pip-win-x64.zip). Starting with 0.5.1, you can also right-click the face or tray icon and choose **Check for updates**. A manual check shows a skipped release again. Clear **Check GitHub when Pip opens** to disable automatic checks.

Pip reads GitHub’s public release information over HTTPS. GitHub sees your IP address and the current app version. The update request contains no game data or passphrases. Before installing, Pip verifies the release signature, file size and SHA-256 hash. This is separate from Windows publisher verification. The EXE has no Windows publisher certificate.

**Install** replaces only Pip.exe and keeps the old executable alongside it as a .previous file. Quit and reopen Pip for the new version. If the folder is read-only, extract the latest ZIP into a folder you can write to. You never need to reset Pip to install an update. The last saved profile is retained as `profile.json.previous` in the same private folder as your current save.

## How can I control my data?

This is Pip’s privacy policy. [Update checks](#how-do-i-update) contact GitHub automatically unless you turn them off. The optional [eyewitness survey](#public-eyewitness-survey) opens in your browser. GitHub processes requests under its [privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement).

Pip uses your mouse position for optional glances and reads local game telemetry for reactions. He keeps the briefing in memory while tracked and connected. Settings, optional pilot name, voice shortcuts, custom lines, bond, counters, recent visit and care times, and learned habits stay under `%LOCALAPPDATA%\PipFace`. There is one Pip per Windows account. The app sends no telemetry to the developer and saves no microphone recordings or transcripts.

Windows protects a remembered telemetry phrase for the current Windows account. **Pause auto-connect** stops reconnection. **Forget passphrase** removes the current pairing. **Settings → Reset Pip** asks for confirmation before clearing memories, preferences, sayings, saved pairings and old Pip backups. This cannot be undone.

To uninstall, quit Pip and delete his extracted folder. To remove remaining local saves, also remove `%LOCALAPPDATA%\PipFace`.

## Support and privacy questions

[Contact @KuroBlossom through GitHub Issues](https://github.com/KuroBlossom/Pip/issues/new). For a bug, include the Pip version, Windows version, what you were doing and what you expected to see. A general description is enough for privacy questions.

**Issues are public.** Keep passphrases, account information, identifiable screenshots, telemetry and save files out of your report.
