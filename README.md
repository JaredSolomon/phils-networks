# Phil's Networks

> **This is a fork** of [phillipnutt/phils-networks](https://github.com/phillipnutt/phils-networks) with KSP-style windows,
> also written by Claude. The features are Phil Nutt's. It installs in place of the original, in the same folder,
> and uses the same saves; don't install both. On Linux, `Tools/build.sh` builds it.

> **This mod was written by an AI.** Every line of code and these docs were
> written by Claude, Anthropic's AI, at Phil Nutt's direction. Phil designed it
> and play-tests it, but he isn't a programmer and no human has reviewed the
> code.

A small Kerbal Space Program 1.12 mod for [RemoteTech](https://github.com/RemoteTechnologiesGroup/RemoteTech)
players: the map view and the Tracking Station show your relay networks instead
of a tangle of identical link lines. It's one of Phil's mods, alongside Phil's
Part Hider and Phil's Toolbar Sorter, and shares their look.

- **Your networks:** group your relays into networks, each with a name, a
  colour and a brightness. A network's own links are drawn in its colour, at
  its brightness. The names stay in the window, off the map, and nothing is
  drawn round ships or along orbits: KSP's own icons and orbit lines do that.
- **One line between networks:** two networks (or a network and the ground
  stations) are joined by one line, their strongest link right now, shaded from
  one network's colour and brightness to the other's.
- **The ship in focus:** its control route (coral, dashed, RemoteTech's own) and,
  with the Definitive Edition pack's DETweaks, its science route home (cyan,
  solid). Each route has its own colour and brightness.
- **Quiet when zoomed out:** a network smaller than a thumbnail on screen draws
  nothing, so the solar system view keeps only the long links.
- **The window:** the mod's toolbar button (an orange relay ring, with the small
  rocket P all of Phil's mods carry) in map view and the Tracking Station opens
  it. **Map** switches between your networks and RemoteTech's own lines. The
  list starts with the two routes, **Science route** and **Control route**:
  always there, each opening to its colour and brightness (20 to 100 %; at 100 %
  they're already fully solid). Below, your networks: click one to name it,
  pick its colour and brightness (20 to 150 %), choose whether its inside links
  show, and tick its ships. **+ New network** starts one; **Suggestions**
  offers networks from the ships marked Relay (dishes aimed at each other, a
  shared orbit, a shared name) in one click.

Things to know:

- Networks are kept in each save, so each career has its own. A ship stays in
  its network when renamed; one destroyed, recovered or docked into another
  drops out.
- Networks change only what the map draws: never links, routes, speeds or
  signal delay.
- RemoteTech's other map things (ground station marks, dish cones, its map
  buttons) are untouched. Its line buttons have nothing to show while this
  draws; the cone button still works.
- Without DETweaks, the line between two networks is the link with the most
  range to spare, and the focused ship shows only its control route (the
  Science route row isn't in the list then).
- A save from Phil's Networks 0.1 looks the same on first load: its one
  brightness becomes each network's, and the routes start at 100 % in cyan and
  coral.

## Install

Copy `GameData/PhilsNetworks` from the release zip into your KSP `GameData`
folder. Needs RemoteTech and [Harmony 2](https://github.com/KSPModdingLibs/HarmonyKSP)
(on CKAN as `Harmony2`).

**Coming from the Definitive Edition pack's own Networks map (DETweaks 1.5):**
install DETweaks 1.6 or later and remove
`GameData/zzz_DefinitiveEdition/Settings/MapLines.cfg`, with KSP closed. Your
networks come across by themselves the first time each save loads; DETweaks'
old record is left in the save as it was (KSP notes in its log that no mod reads
it any more; that's harmless). If DETweaks' own map is still
switched on, Phil's Networks draws nothing and says so on screen, so the two
never fight.

## How it works

RemoteTech draws one line object per link, all the same. A Harmony prefix on
RemoteTech's `NetworkRenderer.CheckVisibility` says "not visible" while this mod
draws, so RemoteTech frees its line objects (and makes them again as soon as it
stops). This mod reads RemoteTech's network by name (its ships, ground stations
and links, at most every half second, through compiled getters, reusing what it
read last time) and draws its own lines in screen pixels after the map camera
renders, leaving out pieces hidden behind planets. Drawing a frame makes no
garbage.

Link speeds and the science route come from DETweaks' `DETweaks.RoutesApi`
when it's installed, found by name at the main menu. The focused ship's two
routes are asked for once per read, not every frame.

A ship RemoteTech can't read for a moment (it throws while a ship has no signal
processor, as while KSP packs or moves it) is left out of that read. If anything
else goes wrong while drawing, RemoteTech's own lines come back at once for two
seconds; after ten errors in a session they stay until KSP restarts. If
RemoteTech isn't found (or has changed), nothing is patched.

## The save record

```
SCENARIO
{
	name = PhilsNetworksScenario
	version = 2
	networksLook = True        (False: RemoteTech's own lines, in this save)
	windowX = ..  windowY = .. (where the window was left)
	NETWORK
	{
		name = KEO
		colour = 0             (Gold, Silver, Violet, Green, Rose, Orange, Blue)
		brightness = 100       (its lines, in %: 20 to 150)
		linksInside = True
		ship = <persistent id>
	}
	ROUTE
	{
		name = Science         (or Control)
		colour = 0             (Cyan, Coral, then the network colours)
		brightness = 100       (in %: 20 to 100)
	}
}
```

Version 1 (0.1) had one `brightness` for all networks and an `orbitLines`
setting per network: the brightness is copied into each network and
`orbitLines` is ignored.

## Building

`MSBuild PhilsNetworks.csproj` (net472). Set `KspDir` if KSP isn't in Steam's
default folder. The build goes to `GameData/PhilsNetworks/Plugins`; pass
`/p:InstallToGame=true` to copy it into the game too, only while KSP is closed.

`Tests/InGame` holds a throwaway in-game check (never shipped) and the script
that runs it once on a separate test install and puts that install back as it
was.

## License

MIT, see [LICENSE](LICENSE).
