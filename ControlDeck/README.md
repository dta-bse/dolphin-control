# Dolphin Control Deck

A Windows Dolphin fork with the original Dolphin layout and icon, an **Admin panel** button, an **Update** button, and a local MCP server. Based on official Dolphin **2509**, matching the existing installation. Dolphin and these additions are GPL-2.0-or-later; upstream notices and source remain intact.

The repository contains emulator and companion source, controller presets, and build scripts. **No commercial games, saves, NAND, downloaded texture packs, personal configuration, or credentials.** Keep runtime data outside this checkout. Original Dolphin build dependencies remain upstream submodules.

## Use

The installation layout is `C:\Dolphin\Dolphin-x64`, `C:\Dolphin\Panel`, and `C:\Dolphin\ControlDeck`. The existing portable `Dolphin-x64\User` directory stays in place. Add your own game files through Dolphin or the panel.

Choose a system above the library search in **Admin panel**. Wii and GameCube use Dolphin’s per-game controls. Running the companion [Emulation Hub setup](https://github.com/dta-bse/emulation-hub) connects melonDS, RPCS3 and Cemu to the same panel. Each system has a library, player-one Xbox settings and a button for its full emulator settings. DS and Wii U have per-game screen layouts. The PS3 page shows the installed firmware and can install an update from a local PUP file.

- **Admin panel:** toolbar button in Dolphin, Start menu, or **Ctrl+Alt+D**. The shortcut launches the panel even when it is closed. Pressing it with the panel in front hides it; pressing from a game brings it forward.
- **Update:** toolbar or panel button. Downloads from this repository's GitHub releases, checks SHA-256, waits for Dolphin and the panel to close, and backs up replaced application files. It preserves games, saves, textures, personal settings and custom presets. The upstream auto-updater is disabled for this build so it cannot replace the custom bridge.
- **MCP:** click **Connect Codex** in the panel, or run `powershell -File C:\Dolphin\ControlDeck\Install-MCP.ps1`. Requires Node 22+ and Codex CLI. Existing Codex/Aries chats may require refreshing their MCP connection or a new chat. Registration does not make tools appear retroactively in every chat.

MCP tools: `dolphin_status`, `dolphin_library`, `dolphin_set_mode`, `dolphin_control`, `dolphin_game_settings`, `dolphin_open_panel`.

Example requests: “Use Resort bowling for both players,” “Set the running game to 20x,” “Restore normal speed,” or “Show my installed games.” Switching an event selects its controls; the game still has its own sport-selection menu.

Live operations use a private local file queue handled by Dolphin's Qt event loop. No mouse movement, keyboard injection, window focus changes, public network listener, or arbitrary command execution is exposed by the MCP. Runtime endpoints expire and are authenticated; each emulator process uses a fresh queue. Live changes require this custom build. Stock Dolphin can use saved presets and per-game settings but needs its existing manual sync/relaunch.

The panel retains legacy user-clicked hotkey buttons for stock Dolphin and prefers direct RPC when the custom bridge is present. MCP calls never use that fallback. Saved graphics and cheats apply on the next game launch. Exact live speed is available through MCP and **Apply speed live**. A speed target does not guarantee that the hardware can achieve it.

Preset details: Resort bowling holds **RT**, right stick down then forward/up, with inverted spin and no Nunchuk. Player device assignments are remembered locally. NSMB uses **A jump**, **X run/grab**, **B/Y shake**, matching the earlier setup.

The panel reads the console family from DolphinTool and keeps custom controller mappings when migrating older presets. Visible games use Dolphin's local cover cache. Missing covers load from GameTDB in the background, with Dolphin's console icon available offline. Cover requests contain the game ID and region. The game metadata cache and downloaded covers stay on the PC.

In the library, select **Wii Sports → Sound** to adjust its volume or mute all sound. The US revision 1 release also has **Mute music**. This silences the soundtrack and fanfares on the next launch, while preserving effects and voices. The emulator applies the change to a virtual disc and verifies the six sound indexes. The original disc image stays intact. Master volume and mute can change during play in the updated emulator.

## Sync between PCs

The open panel checks GitHub 15 seconds after launch and every 10 minutes. The sidebar shows the installed version and offers **Update now** when a newer release is ready. **Updates** also checks on demand and links to the release notes. Installation waits for the emulator and panel to close. Select **Reopen panel after installation** to return to the library afterward. Each release records its source commit in `ControlDeck/version.json`.

To publish from a development PC, commit the intended source changes on `main` and run `.\ControlDeck\Publish.ps1`. It fetches changes from other PCs, rebases the local commits, and pushes the branch and next patch tag together. GitHub builds and tests that commit before making the download available. To bring a clean checkout up to date, run `git pull --ff-only` on `main`. Each PC keeps its own games, saves, and controller assignments.

## Build and release

Install Visual Studio 2022 Build Tools with C++ and Windows SDK 22621 or newer, Node 22+, Python 3.12+, and Git. Clone recursively, then run:

```powershell
.\ControlDeck\Build.ps1
.\ControlDeck\Package.ps1 -Tag v0.1.8
```

The package is assembled from clean build output and a strict app-file list. It never packages an installed `User` folder or game library. A tag push builds/tests on Windows and publishes a ZIP plus checksum manifest. GitHub automatically provides the corresponding source archive. Review `source_guard.py` before adding distributable assets.

Tests use generated metadata fixtures in the temporary directory, never installed commercial games. Native checks also read a non-playable zero-filled header through the bundled DolphinTool. The tool is included so discovery and importing work on a fresh PC.

To check the native endpoint without opening a desktop window, use a fresh temporary user directory, set `DOLPHIN_CONTROL_HEADLESS=1`, and explicitly preconfigure that test directory's Analytics PermissionAsked=True and Enabled=False. This is for development checks; it does not change the owner's preferences.

MCP changes to controller modes are routed to an already running updated panel's own command handler so its in-memory settings stay in sync. After the first installation, an old running panel needs reopening once. The current game does not need to be stopped just to install companion source or register MCP.
