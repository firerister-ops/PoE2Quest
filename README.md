# PoE2 Quest

PoE2 Quest is a free, open-source quest helper for the six-act Path of Exile 2 campaign. It tracks quest objectives, optional rewards, passive point books, NPC conversations, and area transitions. It shows where to go in the game world, on the full map, and on the minimap.

**Windows x64 · Path of Exile 2 1.0 · MIT License**

**[Download Stable](https://github.com/firerister-ops/PoE2Quest/releases/latest)** · [Beta 0.1.0-beta.54](https://github.com/firerister-ops/PoE2Quest/releases/tag/v0.1.0-beta.54) · [All releases](https://github.com/firerister-ops/PoE2Quest/releases) · [Campaign quest graph](docs/quest-graph.md) · [AI Bot Forge Discord](https://discord.gg/TaUVDVVXDK)

The screenshots and setup guide below cover **Stable 0.2.1**. The older Beta 0.1.0-beta.54 has a Russian interface, a manual target picker, and a single navigation size control.

## Navigation in game

| Compass | Line | Trail |
| --- | --- | --- |
| [![Compass around the character](images/compass.webp)](images/compass.webp) | [![Route line to the next objective](images/line.webp)](images/line.webp) | [![Directional arrows along the route](images/trail.webp)](images/trail.webp) |
| Points toward the final destination. | Draws a route across walkable terrain. | Marks the route with spaced directional arrows. |

The examples show illustrative routes drawn by the PoE2 Quest renderer over [Path of Exile 2 press kit screenshots](https://nextlevelguides.app/path-of-exile-2/screenshots/) from Grinding Gear Games. All three modes display a route line on the full map. When the full map is closed, the line appears on the minimap if the minimap is visible.

<img src="images/quest.png" width="350" alt="PoE2 Quest settings with three size sliders and an interface language selector">

The full settings panel is shown here. Scroll down in the app to choose your interface language.

## Getting started

1. Download the Stable ZIP and extract it to a writable folder. The ZIP includes the .NET runtime.
2. Enter an area with your character and run `PoE2Quest.exe`.
3. If several game clients are open, select the PID in **Client** and click **Start**. **Auto** selects the first client the helper finds.
4. Choose a navigation mode. Use the **Lines and trail**, **Compass**, and **Icons** sliders to set their sizes independently. The helper saves each setting.

**Stop** turns off the overlay. You can close the helper while the game stays open. Use the key below **Esc** to toggle navigation in the active game client. The compass and route graphics hide during loading and on screens that cover the game world. Campaign hints clear after the helper confirms that you have defeated the Beast and earned all 24 campaign weapon set passive points.

## Interface language and game clients

**Interface language** controls the helper's settings panel and quest hints independently of the game's language. English is the default. Choose English, French, German, Spanish, Japanese, Korean, Brazilian Portuguese, Russian, Thai, or Turkish. [Global Path of Exile 2 client languages](https://store.steampowered.com/app/2694490/Path_of_Exile_2/?l=english#game_area_details)

**English game text gives the most complete quest-step detection.** Some steps use English text from the quest tracker or `Client.txt`. A subset also recognizes Russian quest text. Area, inventory, object, and terrain detection use internal IDs and data structures across client languages.

Routing and rendering have been tested with the standalone client. Steam process detection and game data checks are implemented. A live test with the current Steam client is pending.

## Updates and additional settings

Choose the release channel and automatic update setting at the bottom of the window. Stable checks at launch and every 15 minutes, then applies a downloaded update on the next launch. Beta checks at launch and every minute, applies the update automatically, and reconnects to the same game client.

- **Quests** shows the current objective and some optional campaign rewards.
- **Map landmarks** labels recognized landmarks. **Reveal map** draws the current area's terrain over the open map.
- **Auto flask** is off by default. When enabled, it sends flask key presses using your health, energy shield, and mana thresholds. Open **Flask settings** to adjust the mode, keys, and intervals, or use **F8** to toggle the feature. By default, key 1 triggers below 65% health every 2.5 seconds and key 2 below 30% mana every 2 seconds. For the first flask, you can also use a 50% energy shield threshold or trigger on either threshold. The helper does not check flask charges.

The helper reads data from the selected game process and new lines in its local log. Game updates can change those data structures and affect navigation.

### Campaign routing

In the Grelwood, the helper guides you to the waypoint near the tree, then to the waypoint in the Grim Tangle and back before your first visit to the Red Vale. Check waypoint activation in the game. [Act 1 route guide](https://mobalytics.gg/poe-2/guides/campaign-layout-act-1)

In the Red Vale, the helper prompts you to search for three runes until it can locate an obelisk. The route line appears once the helper has a target. If you visit town mid-quest, it can suggest your return portal or a known waypoint in the area.

[Download the interactive campaign graph](https://raw.githubusercontent.com/firerister-ops/PoE2Quest/beta/docs/quest-graph.html)

## Progress and feedback

The helper checks 19 campaign passive nodes. If the game has yet to load the relevant data, open the passive tree once. The helper saves confirmed rewards per character and league, including when a node is later hidden. For rewards with a choice of bonuses, it records completion.

The local `campaign-passives` event records whether the tree is open in `open` and lists IDs in `active` and `inactive`. For example, 22820 identifies the Clan Relics, 49308 the Sisters of Garukhan, and 48343 the Mysterious Flask. The helper emits this event once it has enough data for a reliable read.

Keep the `config` folder next to the executable when updating manually. The helper stores character name, league, and quest progress in `config/campaign`. Copy your existing `config` folder when moving from an older build. Set `POE2RADAR_CONFIG_DIR` to an absolute path to use a different configuration folder.

If a route breaks, [open an issue](https://github.com/firerister-ops/PoE2Quest/issues/new) with the act, area, objective label, and expected route. Keep your progress folder, full game log, and tokens private.

The helper saves a local summary of areas, objectives, and errors in `config/quest-summary.json`. ABF users can send the summary to AuthServer manually with `Send-QuestBugReport.ps1` and an `ABF_ACCESS_TOKEN`. Anyone can run the helper without an ABF token.

### Diagnostics

Each time you click **Start**, the helper creates a local `config/logs/quest-*.jsonl` file and writes an event when state changes. Events can include UTC time, build, client PID, area code, objective key, and error category. In **Auto** mode, the `attached` event records the selected PID. These logs omit character names, chat, and exception text. The manual report script sends the summary only.

In the `route` event, `state` records the routing result. `ready` means a route is available, `no-path` means the search found no route, and `segment-blocked` means the next segment became impassable. `endGap` measures the distance in cells from the end of the route to the goal. `view` indicates whether the map or world is visible, the window is minimized or in the background, or camera data is unavailable. `segments` counts the segments passed to the renderer, including segments outside the viewport.

For `no-path`, check the `reason` field. `blocked-start` means there is no walkable cell near the start. `blocked-goal-window` means there is no walkable cell within 32 cells of the goal along each axis. `disconnected-goal` means the walkable goal is unreachable on the grid. `disconnected-goal-window` means the walkable cells around a blocked goal are unreachable. `node-budget` means the search reached its node limit.

## Build from source

Use Windows x64 and the .NET 10 SDK. Run these commands from the repository root.

```powershell
dotnet build src/POE2Radar.Overlay/POE2Radar.Overlay.csproj -c Quest -p:Platform=x64
dotnet run --project tests/CampaignGuide.Tests.csproj -c Release -p:Platform=x64
dotnet run --project tests/CampaignGuide.Tests.csproj -c Quest -p:Platform=x64
```

Find the executable in `src/POE2Radar.Overlay/bin/x64/Quest/net10.0-windows/` and keep its DLLs alongside it. The tests use local fixtures. To replay external telemetry, pass `--replay` with the session directory containing `timeline.jsonl` and the output CSV path.

Run `./publish.ps1` in PowerShell 5.1 or later to create a self-contained ZIP in `artifacts`. For a release, the publisher runs `./publish.ps1 -SignUpdate` with a CNG key, publishes the ZIP and signed `update.json` on GitHub Releases, then places the same `update.json` at the root of `beta` or `main`.

## License and credits

PoE2 Quest is free, with source code available under the [MIT License](LICENSE).

The project builds on [POE2Radar by Sikaka](https://github.com/Sikaka/POE2Radar). Thanks to Sikaka and the contributors for the radar, map, and route rendering. [Original campaign routing fork](https://github.com/firerister-ops/POE2Radar/tree/4765e83d22b2f763286ab20eda81864660ad399b) · [Third-party notices](THIRD-PARTY-NOTICES.md)
