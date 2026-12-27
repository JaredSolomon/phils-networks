# Changelog

## Fork, unreleased

- The window takes its input lock back if another mod clears it.
- The Networks window use KSP's own graphics, font and text colors, so they look like other KSP windows and
  follow UI themes such as ZTheme.
- Plainer: no banner title bars, count badges or all-capitals labels. Every function is still there.

## 0.2.1 (not released)

- Fixed: KSP could freeze for good in map view, as when a satellite entered
  Minmus' sphere of influence. When a link passed just in front of the camera,
  the control route's dashes were counted along a stretch hundreds of millions
  of pixels long, and the count never ended. Lines are now cut to the screen
  before they're drawn, dashes are counted out (a few thousand at most), and a
  line with a point at infinity is left out. Lines on screen look as before.

## 0.2.0 (not released)

- The rings round member ships and the network-coloured orbit lines are gone
  (with the **Orbit lines** tick box): KSP's own icons and orbit lines already
  show them.
- The focused ship's routes get rows of their own at the top of the list,
  **Science route** and **Control route**: always there, each with its colour
  (nine) and brightness (20 to 100 %).
- The **Lines** slider is gone: each network has its own brightness, 20 to
  150 %. The line between two networks shades from one's brightness to the
  other's, as its colour already did.
- Saves from 0.1 look the same on first load: their brightness goes to every
  network, and the routes start at 100 % in cyan and coral.
- Map view stutter fixed: reading RemoteTech's network every half second makes
  next to no garbage now (no reflection calls, nodes and links reused), drawing
  makes none, and the focused ship's routes are asked for once a read instead of
  every frame.
- A ship RemoteTech can't read for a moment (while KSP packs or moves it, as the
  debug menu's Set Orbit does) is left out until it can be; it no longer counts
  as a map error that brings RemoteTech's lines back. A failure in DETweaks'
  routes skips them for that moment only, not for the session.

## 0.1.1 (not released)

- Network names are no longer drawn on the map; they stay in the window.

## 0.1.0 (not released)

First version: the Definitive Edition pack's Networks map view (DETweaks 1.5),
as its own mod.

- A new window in the look Phil's mods share, built once and changed only when
  what it shows changes: the old one flickered.
- **Lines:** the network lines' brightness, 20 to 150 %.
- **All links** (every link, faint) is gone: the one line between two networks
  is already their strongest link, and **Map** switches to RemoteTech's own lines.
- Delete asks first.
- A new toolbar icon: an orange relay ring with the small rocket P.
- Networks made with DETweaks' own map come across from each save.
- Works without DETweaks too (no science route, lines weighted by range to
  spare). Leaves the map alone if DETweaks' own map is still switched on.
