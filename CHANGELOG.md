# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses
[Semantic Versioning](https://semver.org/).

## [Unreleased]

### Fixed
- **The port check** reads SimHub's web and HTTPS ports from the file SimHub keeps them in. Until now it always worked
  with the defaults 8888 and 8889: if you had moved SimHub's ports, the plugin did not refuse the new ones and still
  refused the old ones.
- The install text in the release zip no longer says to click **Save**; there is no such button since 1.4.0.

## [1.4.1] - 2026-12-10

### Changed
- The update bar's frame is green instead of orange, as on every DevDogs plugin page.

## [1.4.0] - 2026-12-10

Upgrading from 1.3.x: close SimHub and copy the two DLLs from the zip into the SimHub folder, as before. Later versions
install from the plugin page. Devices, settings and URLs are unchanged; the page no longer has **Save** buttons, since
every change applies at once.

### Added
- **Updates from the plugin page:** the Web Devices page checks this plugin's GitHub releases the first time it opens
  in a SimHub session. When a newer version is out, a bar above the tabs offers **Install** (download checked against
  GitHub's size and SHA-256) and then **Restart SimHub**. The **General** tab has an *UPDATES* section with *Check for
  updates when this page opens* (on), the *Update channel* (*Stable*, or *Pre-release* for test builds) and **Check
  now**. Nothing installs without a click. This version is installed by hand; later ones from the page.

### Changed
- **The page looks and works like DevDogs Truck Simulator's:** dim version, server and game lines at the top, then the
  update bar and the tabs; the **General** tab has foldable *GENERAL* and *UPDATES* sections. **There is no Save or
  Revert any more:** every change applies at once (names, ports and delays when you press Enter or leave the field).
  A value with a problem is not applied until fixed. **Remove** and **Import…** ask first.
- The release zip names its documents `DevDogs.WebDevices.README.md`, `DevDogs.WebDevices.CHANGELOG.md` and
  `DevDogs.WebDevices.INSTALL.txt`, so nothing lands in the SimHub folder as a bare `README.md`.

## [1.3.1] - 2026-12-10

### Fixed
- **Dashboard pickers** list dashboards added while SimHub runs (installed, imported or made in Dash Studio) as soon
  as the Web Devices page is shown again or SimHub's window is back in focus; no SimHub restart. Unsaved changes
  stay, and a dashboard a device uses that was removed stays in its field, marked "not installed".

## [1.3.0] - 2026-11-28

### Added
- **Full-screen button** at the top right of device pages: turns full screen on and off, dims after 10 s. Not shown
  where the browser has no full screen for pages (iPhone) or the page already is (opened from an iOS home-screen icon).
- **Device pages keep the screen on** by themselves, over plain HTTP, with a muted black video behind the dashboard
  (Screen Wake Lock where the browser offers it).

## [1.2.0] - 2026-11-27

Upgrading from 1.1.x: SimHub asks once to enable **DevDogs Web Devices** again and **Web Devices** has to be put
back in the left menu; devices and settings are carried over.

### Added
- **DevDogs Navigation Dash** as a choice in every dashboard box, listed when the DevDogs Navigation Dash plugin is
  installed: the device shows its map from that plugin's own port. Chosen for both *In menus* and *Driving*, the map
  is not reloaded when the game pauses. Until Navigation Dash is ready (or while it is not installed) the device
  shows a short message with the reason. The map needs a WebGL 2 browser (Chrome or Edge on Android 11+).
- Dev host commands `nav ready [port]`, `nav wait [reason]` and `nav none`.
- A dashboard picker like SimHub's own in every dashboard box: preview and title, a search box (name, category or
  author) and a list grouped by your Dash Studio categories, with DevDogs Navigation Dash in its own *DevDogs Plugins*
  group at the top. Empty boxes say what the device shows instead.

### Changed
- Dashboards show by their SimHub title rather than their folder name (*ATS-DASH-ROUTER-ADV* for `ATS-DASH`); the
  settings still store the folder name, so existing devices are unchanged.
- The dashboard list leaves out overlays and device-only dashboards, as SimHub's own web page does. Devices already
  using one keep it.
- The plugin class is now `DDWebDevicesPlugin`, named like the other DevDogs plugins. SimHub sees it as a
  new plugin: after updating, enable **DevDogs Web Devices** again when asked and put **Web Devices** back
  in the left menu. Devices and settings are carried over from 1.1.x on first start; the old settings file
  is left in place.
- The plugin's author is now DevilDogTG; the company stays DevDogs.
- The repository is now `DevilDogTG/SimHub.Plugins.WebDevices`, named like the other DevDogs plugin repositories.
  Old GitHub links and clones redirect.

### Fixed
- Changing **SimHub web port** now reloads open devices from the new port straight away.

## [1.1.0] - 2026-11-15

First public release (1.0.x were local test builds).

### Added
- Per-device URLs `http://<simhub-pc>:8890/<device-name>/` that show SimHub web dashboards full screen.
- Automatic dashboard switching per game and per state: no game running, in menus (loading, menus,
  paused) and driving, with defaults for unmapped games and a fallback chain for empty settings.
- Switch delays, so a game restart does not flash every device (3 s before "no game running" by default).
- Live push to devices over Server-Sent Events, with polling fallback, automatic reconnect and a
  "Reconnecting…" notice. Brief drops keep the dashboard on screen; after 3 s the screen goes black
  with only a small, dim, slowly drifting notice in the corner, so devices left on do not burn in.
- Device connections survive SimHub re-creating plugins on every game switch.
- "Web Devices" settings tab in SimHub: live status above a **Devices** tab (devices with connection
  status, current dashboard and copyable URLs, per-game mappings with SimHub's game list and "Add current
  game", dashboard pickers) and a **General** tab (ports, delays, JSON export and import), each with its
  own validation and Save/Revert.
- "Not configured" page for unknown device names, picked up automatically once the device is added.
- The device server never takes SimHub's own web or HTTPS port (read from SimHub's settings): the
  default device port is 8890, since 8889 is SimHub's HTTPS port, and the **General** tab and status line
  explain a clash instead of breaking SimHub's web server.
- `[WebDevices]` log lines for switches, connections and SimHub's raw game flags.
- Developer tools: dev install script, release package script and a dev host for testing the device page
  without a game.

[Unreleased]: https://github.com/DevilDogTG/SimHub.Plugins.WebDevices/compare/v1.4.1...HEAD
[1.4.1]: https://github.com/DevilDogTG/SimHub.Plugins.WebDevices/releases/tag/v1.4.1
[1.4.0]: https://github.com/DevilDogTG/SimHub.Plugins.WebDevices/releases/tag/v1.4.0
[1.3.1]: https://github.com/DevilDogTG/SimHub.Plugins.WebDevices/releases/tag/v1.3.1
[1.3.0]: https://github.com/DevilDogTG/SimHub.Plugins.WebDevices/releases/tag/v1.3.0
[1.2.0]: https://github.com/DevilDogTG/SimHub.Plugins.WebDevices/releases/tag/v1.2.0
[1.1.0]: https://github.com/DevilDogTG/SimHub.Plugins.WebDevices/releases/tag/v1.1.0
