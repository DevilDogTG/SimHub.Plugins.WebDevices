# ADR-0012: Lay the page out like DevDogs.TruckSimulator's, and apply settings as they change

**Date:** 2026-12-10
**Status:** accepted (2026-12-10, after the owner checked the new layout and the Devices tab in 1.4.0-dev.3)
**Deciders:** DevilDogTG (project owner)

## Context
The Web Devices page had grown its own look:
- a STATUS section on top;
- Devices and General tabs, each with its own Save and Revert;
- fields in auto-sized columns.

DevDogs.TruckSimulator's page has a different look. Its top is a dim version line, then a bar of update notices.
Under that are tabs as wide as the window up to 1200 px, with the content 12 px in. Its settings sit in foldable
SimHub sections, in rows of 40 px with the labels in a 260 px column, and every setting applies as soon as it changes,
with no Save button.

While testing the 1.4.0 pre-releases, the owner picked the Pre-release channel and clicked Check now without saving.
The page answered for the saved channel, Stable. The update settings were then made to apply at once (ADR-0011). The
owner then asked for the whole page to follow DevDogs.TruckSimulator's design (2026-12-10).

Applying at once is harder here than on DevDogs.TruckSimulator's page:
- A device's name is part of its address, so a half-typed rename would send a connected device to "not configured".
- The device port restarts the server.
- Some values can be wrong: a name already used, or a port SimHub uses.

## Options Considered

### Option A: Keep Save and Revert, change only the look
- **Pros:** nothing goes live half-typed; Revert undoes a session of edits.
- **Cons:** the page still works differently from DevDogs.TruckSimulator's, and from the Updates block on the same
  page.

### Option B: Apply every change at once, like DevDogs.TruckSimulator
- **Pros:** one way of working across DevDogs pages; nothing is left unsaved when the page closes.
- **Cons:** no Revert. A value with a problem needs a rule (below), and text needs a commit point.

## Decision
Option B, with DevDogs.TruckSimulator's layout for the page frame and the General tab (owner, 2026-12-10).

- **Top of the page:** dim lines, as on DevDogs.TruckSimulator's page: "Web Devices <version>", the server line and
  the game line. Then the update bar (ADR-0011), then the tabs. There is no STATUS section header.
- **Tabs:** each one is a scroll view with one column, as wide as the tab up to 1200 px, the content 12 px in.
- **Devices tab:** keeps its device list and editor, inside that frame.
- **General tab:**
  - It holds two foldable SimHub sections, GENERAL and UPDATES. Their rows follow DevDogs.TruckSimulator's: the
    label in a 248 px column, 12 px in, so 260 px from the section's edge; rows 40 px high; switches for on/off.
    Ports and delays are text fields, not SimHub's number boxes: those (MahApps 1.5) change their value on each
    keystroke, so typing port 20000 would apply 2000 on the way.
  - UPDATES opens with a dim line about where versions come from. Under it is a block titled "Web Devices
    <version>", with its settings on the left and the notice, Install, Restart SimHub and What's new on the right.
  - The sections fold, but their state is not saved: DevDogs.TruckSimulator saves it in its settings, and here
    that would end up in the export file.
- **Apply at once:**
  - Devices and General stay two sections. After each change, every section that differs from what is applied
    and has no problems is applied: devices with the applied general settings, general with the applied devices.
  - A section with a problem shows it, with "Not applied until this is fixed". What is applied stays in effect,
    and the other section still applies.
  - Text fields (device name, ports, delays) commit when you leave the field or press Enter, not on each
    keystroke. Choices, switches, dashboards, and adding or removing a game apply at once.
  - **Remove device** asks first, since there is no Revert.
  - **Import** asks first, then applies what it can, section by section. It leaves the update settings as they are
    (ADR-0011).
- Applying the same settings again changes nothing for devices: the server keeps running on the same port, and only
  devices whose dashboard changed are told to switch.

## Consequences
**Easier:** DevDogs pages look and behave alike, and a change is live without a second click. Closing the page
loses nothing.
**Harder:** there is no Revert, so an unwanted change is undone by hand. Each applied change writes the settings
file and logs "Settings saved".
**Not covered:** the Devices tab editor's own rows (label widths, row heights) keep their current layout.
