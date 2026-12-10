# ADR-0011: Update the plugin from its own page, from this repository's GitHub releases

**Date:** 2026-12-10
**Status:** accepted (2026-12-10, after 1.4.0-dev.1 found, installed and restarted into 1.4.0-dev.2 from its page in SimHub, and dev.2 into dev.3)
**Deciders:** DevilDogTG (project owner)

## Context
Users install the plugin by closing SimHub and copying the two DLLs from the release zip into the SimHub folder.
Most never learn that a newer version exists. The owner wants the plugin page to say when one is out and to install
it on one click, the way DevDogs.TruckSimulator does.

DevDogs.TruckSimulator 1.6.0 added this (its ADR-0009) and Navigation Dash copied it (its ADR-0010). What they found
in SimHub 9.x still holds here:
- SimHub's installer gives `BUILTIN\Users` full control of the SimHub folder, so the plugin can write there
  without admin rights.
- `SimHubWPF.exe` targets .NET Framework 4.8, so HTTPS uses the TLS versions Windows allows. The plugin does not
  touch `ServicePointManager`, because that would change it for all of SimHub.
- A loaded DLL cannot be overwritten or deleted, but it can be renamed. A new file can then be written under the
  old name while the loaded code keeps running. SimHub loads every `*.dll` in its folder at start, and keeps the
  assembly loaded across the plugin instances it creates on each game switch (ADR-0007).
- `PluginManager.RequestApplicationExit(bool restart)` is public.

This repository is public. It already publishes each release with `DevDogs.WebDevices-X.Y.Z.zip`, and GitHub's API
gives each asset a `sha256:` digest. DevDogs.TruckSimulator later moved to a `channel.json` in the public
`Packages.DevDogs.TruckSimulator` repository (its ADR-0011). That repository holds the ETS2/ATS family, and this
plugin works with any game.

## Options Considered

### Option A: Notify only, with a link to the release page
- **Pros:** the plugin handles no files.
- **Cons:** the user still closes SimHub and copies files by hand, and the owner wants one click.

### Option B: Read a `channel.json` in the DevDogs.TruckSimulator packages repository
- **Pros:** the same source and release routine as DevDogs.TruckSimulator and Navigation Dash, and no API rate
  limit.
- **Cons:** that repository is scoped to the ETS2/ATS family. Each release would also be published there, and the
  channel file edited after every release.

### Option C: Read this repository's releases through the GitHub API
- **Pros:** the release routine does not change. Releases and their digests are already published, and the
  repository is public, so no token is needed.
- **Cons:** the API allows 60 requests an hour per IP address without sign-in, and each check goes to
  `api.github.com`.

## Decision
Option C (owner, 2026-12-10). Files are replaced the way DevDogs.TruckSimulator's ADR-0009 does it: rename the
loaded files, write the new ones and restart through SimHub's API, installing only on the user's click. Option D
there, a silent install, stays rejected: a new major version can rename the plugin's properties, and the change
would appear at the next start without the user knowing.

- **When it checks:**
  - The first time the page is shown in a SimHub session, if "Check for updates when this page opens" is on. It is
    on by default; the check sends the user's IP address to GitHub.
  - On "Check now".
  - When the channel changes, if a check already ran in this session, so the notice always matches
    the setting.

  Only the page shows the result.
- **Channels:** "Update channel" is **Stable** (default) or **Pre-release**.
  - Stable reads `GET /repos/DevilDogTG/SimHub.Plugins.WebDevices/releases/latest`. It also ignores a release
    whose tag has a pre-release part (`v1.4.0-dev.1`) when GitHub does not mark it as one.
  - Pre-release reads `releases?per_page=30`. It skips drafts and tags that are not versions, and takes the
    highest version, pre-release or not. A tester on `1.4.0-dev.2` is offered `1.4.0` when it ships.
  - Each check is one request. Neither channel goes back: only a version above the running one is offered, and
    versions are compared by semver (`1.4.0-dev.1` is older than `1.4.0`).
  - A 404 from `releases/latest` means nothing is published, which counts as up to date. A 403 or 429 means "too
    many checks from this network".
- **What it installs:** the asset `DevDogs.WebDevices-X.Y.Z.zip` of the release.
  - The asset must be at most 10 MB, and its size and SHA-256 digest must match what GitHub gives.
  - Every zip entry must be at the root and on an allow-list. `DevDogs.WebDevices.dll` and
    `DevDogs.WebDevices.Core.dll` are required. `DevDogs.WebDevices.pdb`, `DevDogs.WebDevices.Core.pdb`,
    `DevDogs.WebDevices.INSTALL.txt`, `DevDogs.WebDevices.README.md` and `DevDogs.WebDevices.CHANGELOG.md` are
    optional.
  - Anything else makes the page link the release for a manual install.
  - From 1.4.0, the package script names the docs in the zip with the plugin's prefix, so that nothing lands in
    the SimHub folder as a bare `README.md`.
- **How it swaps** (in the folder that holds the plugin DLL):
  - Write each new file as `<name>.<stamp>.update-new`.
  - For each file, rename the current one to `<name>.<stamp>.update-old` and the new one to `<name>`.
  - Any failure rolls the swap back: the new files are removed and the old ones renamed back.
  - These names never end in `.dll`, so SimHub does not load them.
- **Cleanup:** each `Init` deletes leftover `<allowed name>.<stamp>.update-old` and `.update-new` files. A file
  that is still loaded (after a game switch before the restart) is left for the next start.
- **Restart:** after the install the page offers "Restart SimHub", which calls `RequestApplicationExit(true)`. On a
  SimHub without that method, the page says to close SimHub from its tray icon and start it again.
- **Where it shows:**
  - A notice bar above the tabs appears only when there is something to say: an available release with a link to
    its page, Install, then Restart. Failures and "up to date" appear there only after Check now.
  - The General tab has an UPDATES section with the two settings and Check now. The settings take effect and are
    saved as soon as they change, outside the tab's Save and Revert, as on DevDogs.TruckSimulator's page. They were
    first saved with General's Save, but then picking Pre-release and clicking Check now checked the saved channel,
    Stable, and found nothing (owner, 2026-12-10, with 1.4.0-dev.1). Import leaves them as they are.
  - A new major version gets a warning that properties may have been renamed or removed.
- **State** lives in one object per AppDomain, so a page built again by the plugin instance that a game switch
  creates shows the same state and cannot install twice.
- **Code:** version comparison, reading releases, the package check, the swap and the cleanup are in Core
  (`Updates/`, unit-tested). They are copied from DevDogs.TruckSimulator 1.10.0, not shared, because this project
  keeps no code links with other DevDogs repositories. The web requests, the restart and the page are in the
  plugin.
- **Dev builds** for testers are GitHub pre-releases: an annotated tag `vX.Y.Z-dev.N`, `--prerelease`, and the
  same zip shape as a release.

## Consequences
**Easier:** users learn about new releases and update without leaving SimHub. The release routine stays as it is,
apart from the prefixed doc names in the zip.
**Harder:**
- A release that adds a file needs that file on the allow-list in the release before it, or its notes must tell
  users to install it by hand once.
- The GitHub account becomes a way to run code on the machine of every user who clicks Install. The digest catches
  a damaged download, not a malicious release, and signing the zip is left for a separate decision.
- 1.4.0, the first version with the updater, has to be installed by hand.

**Not covered:** updating devices' pages, which the server already serves from the DLL, so they change with it.
