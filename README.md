<p align="center">
  <a href="assets/pip.png"><img src="assets/banner.png" width="100%" alt="Pip. A little company for long flights."></a>
</p>

<p align="center"><strong>A tiny desktop companion for Star Citizen</strong><br>
Pip lives in the corner of your screen. He gets to know you one flight at a time.</p>

<p align="center">
  <a href="https://github.com/KuroBlossom/Pip/releases/latest/download/Pip-win-x64.zip"><img src="assets/download.svg" width="316" alt="Download Pip for Windows"></a><br>
  <sub>Free &nbsp; · &nbsp; Windows x64 &nbsp; · &nbsp; Portable ZIP &nbsp; · &nbsp; No Windows publisher certificate</sub>
</p>

<p align="center">
  <a href="#first-flight">First flight</a> &nbsp; · &nbsp;
  <a href="#in-the-cockpit">In the cockpit</a> &nbsp; · &nbsp;
  <a href="https://github.com/KuroBlossom/Pip/releases/latest">Release notes &amp; checksum</a> &nbsp; · &nbsp;
  <a href="SUPPORT.md">Help &amp; privacy</a>
</p>

## Meet Pip

The first time you offer him a snack, he might ask, *“For me? Really?”* Catch him in a mood and you might get *“That’s a bribe. Leave it here.”*

Click his face to pet him, offer him a snack or take him along on your next run. He starts out shy. As he gets to know you, he picks up on the jobs you do together. A regular hauler might catch him wondering how many sandwiches fit in one SCU.

<p align="center">
  <img src="assets/expressions.webp" width="100%" alt="Pip glances around, beams with heart-shaped eyes, looks startled and settles into a smile.">
</p>

Pip has **1,370 written lines** across five speaking styles, everyday moments and flight alerts. He remembers what just happened and shuffles his replies to keep things fresh.

Give him a name to call you in **Settings → Companion**. Type a callsign, leave it blank or change it later. Try `Where to, {name}?` in your own sayings.

**Face only** keeps every expression and hides the text. **Non-verbose** keeps the calls short. **Verbose** gives him room to tell you what’s on his mind.

## In the cockpit

You’re halfway through a freight run. The contract clock is ticking, you’re still in quantum, and you want to know how much time you’ll have at the other end. Pip can put both clocks next to your next objective.

![Example HUD sequence showing Pip’s first greeting, a freight pickup and a quantum countdown alongside the delivery objective.](assets/missions.png)

| While you’re flying | What Pip watches |
| :--- | :--- |
| **Quantum travel** | Calibration, destination, distance and ETA. On longer jumps, he gives you a heads-up near 30 and 10 seconds. |
| **Missions** | The contract you track in game, its current objective, visible steps and deadline. Pin it or let it appear when something changes. |
| **Hauling** | Pickup and delivery instructions from the mission text. On timed jobs, he estimates time left after the current jump. |
| **Trouble** | Incoming hits, missiles, ship warnings and low vitals. Urgent calls take priority over chatter. |

## Talk to Pip

Turn on **Settings → Voice** and try *“Pip, are we there yet?”*, *“Pip, fuel check”* or *“Pip, mission report.”* He answers in his speech bubble. You can even say *“Pip, have a snack.”* Add up to 32 of your own phrases.

Voice starts off. Recognition uses your default microphone and an installed English Windows speech recognizer. Pip saves no recordings or transcripts. Say *“Pip, stop listening”* to switch it off.

## Weather on Nyx I

Can we spot a storm before it arrives? There are two independent ways to try.

**Run your own study.** Enable **Settings → Weather** to record conditions on this PC. Mark a storm as it begins, and mark clear spells too. Try *“Pip, mark a storm”* or *“Pip, mark clear.”* Pip keeps score against guesses he saved about a minute earlier. Weather recording is opt-in. There are no storm alerts, and prediction accuracy is still unknown. [How the local study works](SUPPORT.md#weather).

**[Share a one-minute eyewitness report](https://github.com/KuroBlossom/Pip/issues/new?template=nyx-weather.yml)** even without Pip running. Pick a landmark, make your own guess and watch for a minute. Quiet minutes and wrong guesses matter just as much as storms. The blank form opens on GitHub. Submitting publishes your answers and GitHub username. Leave out telemetry, readings, logs and screenshots.

## First flight

1. **[Download the Windows ZIP](https://github.com/KuroBlossom/Pip/releases/latest/download/Pip-win-x64.zip)**, extract it, read **Read me first.txt** and open **Pip.exe**. The desktop runtime is included. Pip also works without the game.
2. **Pick his spot.** Drag Pip to a corner. Scroll over him to resize. Right-click for **Feed Pip** or **Settings**. If you enable click-through, click his tray icon to unlock him.
3. **Connect when you’re ready.** In Star Citizen, open **Options → Comms, FOIP, VR & Head Tracking**. Set **Local Services Access** to **Local Only** and enable **Game Telemetry**. Leave **Game Telemetry Actions** off.
4. **Right-click Pip → Connect to Star Citizen.** Enter the **Game Telemetry Passphrase** from the game. Never use your account password. Choose **Save & connect** to reconnect automatically while Pip is running.

<details>
<summary><strong>See the settings</strong></summary>

<p align="center"><img src="assets/settings.png" width="660" alt="Pip settings with optional pilot name, speech modes, speaking styles and greeting preferences."></p>

Choose a speaking style, add up to **500 of your own lines** under **Sayings**, change Pip’s color or turn on **Alerts only** for warnings and the final countdown. Visit **Memory** to see how he’s settling in.

</details>

## Updating Pip

**Already flying with 0.5?** Quit Pip, download the latest ZIP above and extract it into a new folder. Open the new **Pip.exe**. Your companion, settings and pairing stay with your Windows account.

From 0.5.1 onward, Pip checks GitHub when he opens. **Install** downloads and verifies the update. Keep flying and reopen Pip when you’re ready. **Remind me later** waits until next launch. **Skip this version** waits for a newer release. Right-click Pip to check manually or turn off startup checks.

## What stays on your PC

Pip uses read-only local telemetry. He sends no game commands, changes no game files and uploads no flight data. Pip chooses expressions and dialogue on your PC, even when you’re offline. Update checks tell GitHub your IP address and Pip version. Your game data and memories stay on your PC.

There’s one Pip per Windows account. His bond, preferences and learned habits persist between sessions. Recent events fade after a few minutes. The current briefing clears when tracking or the connection ends. Windows protects a saved pairing. **Settings → Reset Pip** clears his memory, preferences, local weather logs and pairing after confirmation. It cannot remove a public GitHub issue.

[Storage and troubleshooting](SUPPORT.md) · [Contact @KuroBlossom for support or privacy questions](https://github.com/KuroBlossom/Pip/issues/new)

**Issues are public.** Keep personal information, passphrases and save files private.

---

<sub>Pip is a free, independent fan project for Star Citizen. Neither Roberts Space Industries nor Cloud Imperium Games endorses or supports Pip. The Windows download includes the applicable terms and notices. Get the app from <a href="https://github.com/KuroBlossom/Pip/releases/latest">Releases</a>.</sub>
