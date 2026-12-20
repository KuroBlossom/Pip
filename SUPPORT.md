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

## How can I control my data?

Pip uses your mouse position for optional glances and reads local game telemetry for reactions. Pip keeps the briefing in memory while tracked and connected. He stores your settings, custom lines, bond, counters, recent visit and care times, and learned habits under `%LOCALAPPDATA%\PipFace`. There is one Pip per Windows account. The app sends no telemetry to the developer and keeps no raw flight log.

Windows protects a remembered telemetry phrase for the current Windows account. **Pause auto-connect** stops reconnection. **Forget passphrase** removes the current pairing. **Settings → Reset Pip** asks for confirmation before clearing memories, preferences, sayings, saved pairings and old Pip backups. This cannot be undone.

To uninstall, quit Pip and delete his extracted folder. To remove remaining local saves, also remove `%LOCALAPPDATA%\PipFace`.

## Support and privacy questions

[Contact @KuroBlossom through GitHub Issues](https://github.com/KuroBlossom/Pip/issues/new). For a bug, include the Pip version, Windows version, what you were doing and what you expected to see. A general description is enough for privacy questions.

**Issues are public.** Keep passphrases, account information, identifiable screenshots, telemetry and save files out of your report.
