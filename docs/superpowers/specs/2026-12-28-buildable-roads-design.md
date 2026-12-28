# Buildable Roads: design

**Why.** The player wants to divide a base into sections with dirt roads that look like the ones between Kenshi's towns.

**Goals.** Draw a road by clicking points on the ground. Three widths: path 5 m, street 7 m, main road 10 m. Straight or curved. Nothing grows
through a road. Roads can be removed and are kept in the save. Free, instant, works while paused.

**Not goals.** Walking speed, cost and building time, flattening the ground, roads far from an own outpost, building by joined multiplayer players.

**Never.** Lose an ore rock the player mines, change other mods' or the world's own ground, or stop loading because MeitouClient got newer
(`gameVersion` has a lower bound only).

## Approaches

1. **Paint the ground map (picked).** MeitouClient's map patches draw the overworld's own road material, follow the terrain and are in the save.
2. Build-menu road pieces: need artwork, leave seams on slopes, and the player lines them up by hand.
3. Ground decals: the game removes them after 10 minutes at most.

## How it works

- **State:** `RoadSystem` holds the roads (id, owner, kind, curved, points, ore rocks to spare), checks each order and saves them.
- **Paint:** the host turns the roads into patches of 128 x 128 pixels (3.6 m each). Roads are merged, so a crossing has no edge in it and
  removing one leaves the other whole. A patch replaces whole pixels, so grass and dirt values come from the game's own map, or from another mod's
  patch over it.
- **Foliage:** the engine keeps only some bushes off roads and never the grass. A pixel the mod owns (the road and about a pixel around it) means "cleared":
  a Harmony postfix on `FoliageWorld.Place` takes grass and plants, trees and stones off it, for drawing and for pathfinding alike.
  Clearing the map's grass values instead would make the engine place the whole 460 m zone's bushes anew. That is only the fallback, for a
  MeitouClient whose method has changed.
- **Ore rocks:** the engine drops a rock that stands too near road paint. The road leaves a gap around each.
- **Where:** each point within an own outpost's radius plus 100 m.
- **Use:** N (rebindable) opens the Roads panel. Right-click places points, a dotted outline shows the road, Build lays it. Undo takes
  back a point, Esc drops the points, then closes. Remove deletes the road that is right-clicked. The Faithful interface has no such panel, so
  the console command `road` does the same.

## Limits

A tree that stands beside the road can reach over it. A joined multiplayer player sees no tool. Without the mod, the paint stays in the save but
grass can come back.
