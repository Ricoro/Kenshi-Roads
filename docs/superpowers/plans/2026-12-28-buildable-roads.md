# Buildable Roads Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A MeitouClient mod with which the player draws dirt roads in their outposts, free of foliage.

**Architecture:** A tick system owns the roads; the host paints them as map patches; a Harmony postfix clears foliage from the painted pixels.

**Tech Stack:** C#, .NET 11, Meitou.References 0.53.0, xunit.v3.

**Spec:** docs/superpowers/specs/2026-12-28-buildable-roads-design.md

## Global Constraints

- ID `buildable-roads`, code name `BuildableRoads`, title "Buildable Roads (MeitouClient)", version 0.1.0, `gameVersion` `>=0.53.0` with no upper bound.
- 10 units are 1 m. A paint pixel is 36 units. Widths 50, 70 and 100 units.
- Tests run on the engine at v0.53.0 and, with the built DLL, on the newest release.

## Review Focus

- A road across an ore rock: the rock stays.
- Two crossing roads: no edge at the crossing, and removing one keeps the other.
- A save from a later mod version: its roads are kept byte for byte and left alone, instead of failing or being lost.
- Points that are not numbers, too many, or outside the outpost: refused.
- A road over the border of two map tiles: painted on both.

---

### Task 1: Shape and paint
**Files:** `src/BuildableRoads/{Road,RoadShape,RoadPaint}.cs`, tests `RoadShapeTests.cs`, `RoadPaintTests.cs`
**Produces:** `RoadShape.Line(points, curved)`, `RoadShape.Distance(line, x, z)`, `RoadPaint.Patches(roads, tile, paint, clearGrass)`
- [ ] Tests: width per kind, base pixels kept, crossings, holes, tile borders. See them fail, implement, see them pass, commit.

### Task 2: Foliage
**Files:** `src/BuildableRoads/RoadClearing.cs`, tests `Engine/FoliageTests.cs`
**Produces:** `RoadClearing.Clear(FoliageZone, MapPatches)`, `RoadClearing.Install(Harmony, log)`
- [ ] Tests with the engine's own placement: no blade and no mesh on the road, ore rock kept, foliage elsewhere unchanged, the hook binds. Implement, commit.

### Task 3: State
**Files:** `src/BuildableRoads/RoadSystem.cs`, tests `Engine/RoadSystemTests.cs`
**Produces:** `BuildRoad`, `RemoveRoad`, `RoadsView`
- [ ] Tests: orders accepted and refused, paused world, ore rocks, save round trip, unknown version. Implement, commit.

### Task 4: Tool and interface
**Files:** `src/BuildableRoads/{RoadTool,RoadUi,RoadPainter,BuildableRoadsMod}.cs`, tests `RoadToolTests.cs`, `Engine/RoadPainterTests.cs`, `Engine/PackageTests.cs`
- [ ] Tests: points, undo, Esc, remove, panel actions; roads reach the world's map. Implement, commit.

### Task 5: Package and texts
**Files:** `README.md`, `workshop/*`, `tools/*`, `.github/workflows/workshop.yml`
- [ ] Own names everywhere, own picture, package, test the package on v0.53.0 and on the newest release, commit, push.
