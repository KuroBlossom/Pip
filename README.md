<p align="center">
  <a href="assets/pip.png"><img src="assets/banner.png" width="100%" alt="Pip. A little company for long flights."></a>
</p>

<p align="center"><strong>A tiny desktop companion for Star Citizen</strong><br>
Pip keeps you company in the corner of your screen. Ask where to sell your cargo, check your next delivery or find out how long you have left in quantum.</p>

<p align="center">
  <a href="https://github.com/KuroBlossom/Pip/releases/latest/download/Pip-win-x64.zip"><img src="assets/download.svg" width="316" alt="Download Pip for Windows"></a><br>
  <sub>Free &nbsp; · &nbsp; Windows x64 &nbsp; · &nbsp; Portable ZIP &nbsp; · &nbsp; No Windows publisher certificate</sub>
</p>

<p align="center">
  <a href="#first-flight">First flight</a> &nbsp; · &nbsp;
  <a href="#trade-desk">Trade desk</a> &nbsp; · &nbsp;
  <a href="#in-the-cockpit">In the cockpit</a> &nbsp; · &nbsp;
  <a href="#talk-to-pip">Voice commands</a> &nbsp; · &nbsp;
  <a href="https://github.com/KuroBlossom/Pip/releases/latest">Release notes &amp; checksum</a> &nbsp; · &nbsp;
  <a href="SUPPORT.md">Help &amp; privacy</a> &nbsp; · &nbsp;
  <a href="#building-from-source">Build Pip</a> &nbsp; · &nbsp;
  <a href="#code-signing-policy">Code signing policy</a>
</p>

> **[New in 0.6.9](https://github.com/KuroBlossom/Pip/releases/tag/v0.6.9)** Usage sharing starts off. Choose **No thanks** or **Share counts** the first time you open Pip. You can keep update checks on either way.

## Meet Pip

The first time you offer him a snack, he might ask, *“For me? Really?”* Catch him in a mood and you might get *“That’s a bribe. Leave it here.”*

Click his face to pet him, offer him a snack or take him along on your next run. He starts out shy. As he gets to know you, he picks up on the jobs you do together. A regular hauler might catch him wondering how many sandwiches fit in one SCU.

<p align="center">
  <img src="assets/expressions.webp" width="100%" alt="Pip glances around, beams with heart-shaped eyes, looks startled and settles into a smile.">
</p>

Time together, trust and care unlock eight accessories. Try them on in **Settings → Appearance**. To go back to just the face, click **Remove accessory** or choose **Try on → None**, then **Save settings**. You keep everything you’ve earned. Pats count once a minute. Check **Memory** for the countdown.

Pip has **2,410 written lines** across five speaking styles, everyday moments and flight alerts. He remembers what just happened and shuffles his replies to keep things fresh.

Give him a name to call you in **Settings → Companion**. He can use your callsign in 566 lines, both out loud and on screen. Leave it blank and he’ll call you “pilot”. Try `Where to, {name}?` in your own sayings.

**Face only** keeps every expression and hides the text. **Non-verbose** keeps the calls short. **Verbose** gives him room to tell you what’s on his mind.

## In the cockpit

<p align="center"><img src="assets/compass.png" width="560" alt="Pip’s curved compass showing a heading of 247 degrees west-southwest."></p>

Right-click Pip and choose **Star Citizen → Compass** or say **“Pip, activate compass”**. Say **“Pip, hide compass”** to turn it off. The compass sits at the top center of Pip’s monitor and lets clicks pass through. It follows vehicle heading, waits quietly when you’re on foot and returns when a pilot reading is available. It starts off each time you launch Pip.

You’re halfway through a freight run. The contract clock is ticking, you’re still in quantum, and you want to know how much time you’ll have at the other end. Pip can put both clocks next to your next objective.

![Example HUD sequence showing Pip’s first greeting, a freight pickup and a quantum countdown alongside the delivery objective.](assets/missions.png)

| While you’re flying | What Pip watches |
| :--- | :--- |
| **Quantum travel** | Calibration, destination, distance and ETA. Long ranges switch to MM, GM and larger units. On longer jumps, he gives you a heads-up near 30 and 10 seconds. |
| **Missions** | The contract you track in game, its current objective, visible steps and deadline. Pin it or let it appear when something changes. |
| **Hauling** | Pickup and delivery instructions from the mission text. On timed jobs, he estimates time left after the current jump. |
| **Trouble** | Incoming hits, missiles, ship warnings and low vitals. Urgent calls take priority over chatter. |

## Trade desk

*“Pip, where’s the closest place to sell RMC?”*

Turn on **Microphone** and ask while you fly. Pip can answer aloud and show up to three buyers beside his face. The desk can stay closed. For 35 seconds after each answer, you can leave out “Pip”.

<p align="center"><img src="assets/trade-hud.png" width="358" alt="Pip’s compact HUD shows three RMC buyers with estimated payouts and report ages."></p>

| Try saying | What Pip does |
| :--- | :--- |
| *“I’ve got a hundred SCU.”* | Calculates the estimated payout if the buyer takes the whole load. |
| *“Anything closer?”* | Compares orbital distances from your current location or a starting point you provide. |
| *“What about somewhere safer?”* | Narrows the search to Stanton city terminals. Pip can’t see local threats. |
| *“I paid 5,000 per SCU.”* | Estimates your profit before fuel and fees. |
| *“Let me know when RMC hits 8,000.”* | Starts a price watch that checks roughly every 30 minutes while Pip runs. |

**If he mishears you**, answer his question with the material name, *“first”* or *“second”*. If he already quoted the wrong material for a single load, try *“No, I meant Taranite.”* He keeps your quantity and search filters.

**Prefer typing?** Right-click Pip and open **Trade desk**. Enter a starting point like Orison to try it without the game. Tell him what’s aboard, compare up to eight materials at one stop and click a buyer to ask about that offer.

<p align="center">
  <a href="assets/trade-desk.png"><img src="assets/trade-desk.png" width="720" alt="Trade desk example comparing three buyers for 100 SCU of RMC near Orison, with estimated demand, report age and an active price watch."></a><br>
  <sub>Example haul from Orison · Prices and demand change between reports.</sub>
</p>

Pip uses [UEX community market reports](https://uexcorp.space/api/documentation/). He compares buyers on your PC. Reports may be old, demand is an estimate and orbital distance leaves out the last leg. You supply your cargo. [How ranking, privacy and price watches work](SUPPORT.md#trade-desk).

## Hear Pip

Pip speaks by default. His **Relay** voice comes through a simulated cockpit speaker. Listen for the difference between a shy hello and a warning on approach. Speech runs on your PC, even offline. No microphone or extra download is needed to hear him.

Open **Settings → Voice & Mic** to set the volume from 0 to 100%. Pick a mood and click **Hear Pip** to preview the level before saving. At 0%, voice is silent. Sound effects use separate controls. Right-click Pip and toggle **Spoken voice** to mute him while keeping speech bubbles. **Face only** silences speech and hides the bubbles.

<p align="center"><img src="assets/voice.png" width="660" alt="Relay voice settings with volume controls and five previews."></p>

## Talk to Pip

**Settings → Voice & Mic → Microphone** is optional and starts off. Enable it, save and try *“Pip, are we there yet?”*, *“Pip, fuel check”* or *“Pip, mission report.”* You can even say *“Pip, have a snack.”* Expand **Voice commands and custom phrases** to add up to 32 shortcuts.

Recognition uses your default microphone and an installed English Windows speech recognizer. Pip saves no recordings or transcripts. Say *“Pip, stop listening”* to switch it off.

## First flight

1. **[Download the Windows ZIP](https://github.com/KuroBlossom/Pip/releases/latest/download/Pip-win-x64.zip)**, extract it, read **Read me first.txt** and open **Pip.exe**. Review the privacy notice and choose whether to share usage counts. The desktop runtime is included. Pip works without the game.
2. **Pick his spot.** Drag Pip to a corner. Scroll over him to resize. Right-click for **Feed Pip** or **Settings**. Click his tray icon to unlock him. Right-click it and choose **Bring to main monitor** to move him to the bottom right of your main display.
3. **Connect when you’re ready.** In Star Citizen, open **Options → Comms, FOIP, VR & Head Tracking**. Set **Local Services Access** to **Local Only** and enable **Game Telemetry**. Leave **Game Telemetry Actions** off.
4. **Right-click Pip → Star Citizen → Connect to Star Citizen.** Enter the **Game Telemetry Passphrase** from the game. Never use your account password. Choose **Save & connect** to reconnect automatically while Pip is running.

<details>
<summary><strong>See the settings</strong></summary>

<p align="center"><img src="assets/settings.png" width="660" alt="Pip settings with optional pilot name, speech modes, speaking styles and greeting preferences."></p>

Choose a personality, add up to **500 of your own lines** under **Companion → Custom sayings**, change Pip’s color or turn on **Alerts only** for warnings and the final countdown. Visit **Memory** to see how he’s settling in.

</details>

## Updating Pip

**Already flying with 0.5?** Quit Pip, download the latest ZIP above and extract it into a new folder. Open the new **Pip.exe**. Your companion, settings and pairing stay with your Windows account.

Pip can check GitHub when he opens. You can turn this off during setup. **Install** downloads and verifies the update. Keep flying and reopen Pip when you’re ready. **Remind me later** waits until next launch. **Skip this version** waits for a newer release. On 0.5.1 through 0.5.3, right-click Pip and choose **Check for updates**. Starting in 0.6.0, use **Settings → Check for updates** in the footer to check manually or turn off startup checks.

## What stays on your PC

**Usage counts are optional.** Starting in 0.6.9, Pip sends a random installation ID and version to Bot-Hosting only if you choose **Share counts** or turn on **Settings → Memory → Share usage counts**. He reports once per active UTC day. Previous opt-outs stay off. Older enabled settings require a fresh choice. [Read the privacy policy](SUPPORT.md#how-can-i-control-my-data).

The optional [Community board](src/Community/README.md) lets you check in at a place you choose and ask where other pilots have checked in recently. It needs a separate server and starts off. No ID goes with a visit.

Pip uses read-only local telemetry. He sends no game commands, changes no game files and uploads no flight data. Pip chooses expressions and dialogue on your PC, even when you’re offline. Update checks tell GitHub your IP address and Pip version. When you use trading, UEX receives requests for the same public tables regardless of your location. Your game data and memories stay on your PC.

There’s one Pip per Windows account. His bond, preferences and learned habits persist between sessions. Recent events fade after a few minutes. The current briefing clears when tracking or the connection ends. Windows protects a saved pairing. **Settings → Memory → Reset Pip** clears his memory, preferences and pairing after confirmation. It cannot remove a public GitHub issue.

[Storage and troubleshooting](SUPPORT.md) · [Contact @KuroBlossom for support or privacy questions](https://github.com/KuroBlossom/Pip/issues/new)

**Issues are public.** Keep personal information, passphrases and save files private.

## Building from source

Pip is a Windows x64 WPF app. The [application](src/Pip), [tests](tests) and [packaging script](scripts/build-release.ps1) are public. Windows downloads up to and including **v0.5.2** predate this build process. Those tags do not contain this source or have a matching CI checksum.

Use Windows x64, Git, PowerShell 7.2 or newer and the **[.NET 10.0.405 SDK for Windows x64](https://dotnet.microsoft.com/download/dotnet/10.0)** specified in [global.json](global.json). In PowerShell 7, run the following to build the current source. No game, telemetry passphrase or signing key is needed. The first restore needs access to NuGet.org.

```powershell
git clone https://github.com/KuroBlossom/Pip.git
Set-Location Pip
git rev-parse HEAD
./scripts/build-release.ps1
Get-FileHash ./artifacts/Pip-win-x64.zip -Algorithm SHA256
```

To build a tagged release starting with v0.5.3, run `git switch --detach vX.Y.Z` after cloning and before building, replacing `vX.Y.Z` with the actual tag. Confirm the commit matches the [Actions run](https://github.com/KuroBlossom/Pip/actions/workflows/build-windows.yml). The script restores [locked packages](src/Pip/packages.lock.json), publishes a self-contained executable from [Pip.csproj](src/Pip/Pip.csproj) and assembles the ZIP with the icon embedded, instructions, licenses and notices.

**Verify the download.** Download the `Pip-win-x64-unsigned` artifact from the successful run for that tag. Extract the outer Actions archive. In the extracted folder, run `Get-FileHash ./Pip-win-x64.zip -Algorithm SHA256` and compare it with the run summary and the enclosed `.sha256` file. The checksum covers the inner ZIP. Compare a published download with its own [release checksum](https://github.com/KuroBlossom/Pip/releases/latest). Signing changes the bytes, and different build environments can also produce different hashes.

**Run the checks.** With Node.js 24 installed, run `./scripts/test.ps1` for synthetic loopback telemetry, Windows pairing, usage counts and Community tests. Add `-Desktop` on a Windows desktop with an English speech recognizer for UI, speech and companion checks. Test entry points are excluded from the release executable.

## Code signing policy

**Preparation only.** Pip has no Windows publisher certificate. No SignPath signing is enabled.

Only the unmodified artifacts built by the [public Windows workflow](.github/workflows/build-windows.yml) from a reviewed, versioned release tag in [KuroBlossom/Pip](https://github.com/KuroBlossom/Pip) are eligible for submission. Locally built binaries, private or fork builds, branch or pull request builds, and manually substituted or repackaged files are ineligible. Only Pip’s own executable may be signed. Third-party components retain their upstream licenses and signatures.

A push of a `vX.Y.Z` tag or publication of its GitHub release starts the build. The tag must match the project version. A maintainer may also rerun the build on that tag. The read-only workflow checks the commit, runs tests and uploads an unsigned ZIP and checksum to Actions. Builds on `main` verify the same steps without uploading a candidate. The workflow has no signing credentials and cannot publish a release.

- [KuroBlossom](https://github.com/KuroBlossom) maintains the repository. Changes from contributors without commit access require maintainer review. Before enabling signing, the project will confirm its authors, reviewers and signing approvers and their multi-factor authentication. Each signing request will require manual approval by an authorized team member after checking the tag, source, CI run and artifact.
- The [privacy policy](SUPPORT.md#how-can-i-control-my-data) covers usage counts, optional check-ins, local data, GitHub update checks and optional public survey submissions. GitHub handles requests under its [privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement).
- The updater verifies release metadata with a separate public key. A Windows signature does not replace that check.

**Attribution placeholder, pending approval**

> Free code signing provided by SignPath.io, certificate by SignPath Foundation.

[SignPath.io](https://about.signpath.io/) · [SignPath Foundation](https://signpath.org/)

## License

Pip’s original software and documentation are available under the [MIT License](LICENSE). The trading feature uses the [UEX API](https://uexcorp.space/api/documentation/). Pip uses its own reader for the published Star Citizen telemetry interface. The [RSI terms](third-party/StarCitizenSDK/LICENSE) and [notice](third-party/StarCitizenSDK/NOTICE) are preserved unchanged. They govern use of the game interface and any applicable RSI materials. Pip does not bundle the SDK viewer or game assets. Relay uses [KittenTTS 2 Nano](third-party/Kitten/README.md) under the [Apache License 2.0](third-party/Kitten/LICENSE.txt) and Microsoft ONNX Runtime. See [voice credits](docs/voices.txt) and the licenses and third-party notices included in the Windows ZIP.

---

<sub>Pip is a free, independent fan project for Star Citizen. Neither Roberts Space Industries nor Cloud Imperium Games endorses or supports Pip. The Windows download includes the applicable terms and notices. Get the app from <a href="https://github.com/KuroBlossom/Pip/releases/latest">Releases</a>.</sub>
