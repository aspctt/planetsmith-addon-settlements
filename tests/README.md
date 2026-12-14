# Planetsmith - Settlements Addon tests

`Run-Tests.ps1` generates worlds inside RimWorld 1.7 and measures their settlements and roads. It runs on Planetsmith's test runner, so Planetsmith has to be checked out next to this repository. Steam has to be running and the game closed. Everything is installed as mods of its own and the game starts with a separate save data folder and no window, so the player's config, mod list, saves and installed mods are never touched.

```powershell
./tests/Run-Tests.ps1                 # the baseline job, three planets at two coverages
./tests/Run-Tests.ps1 -Job game       # the same planets without the addon
./tests/Run-Tests.ps1 -Job game-rails # the same with Rails and Roads of the Rim
./tests/Run-Tests.ps1 -Job settings   # the settings at their ends, and each half of the addon off
./tests/Run-Tests.ps1 -UpdateBaseline # keep this run as the new baseline
```

## Layout

- `jobs/` holds the jobs, each a mod profile and the worlds to make. The format is Planetsmith's.
- `presets/` holds Planetsmith presets with the addon's settings in them, which a world in a job can name.
- `profiles/` holds the mod lists, one package id per line in load order.
- `baselines/` holds the last accepted result of each job. The first run of a job saves one.
- `Probe/` is the source of the mod that measures the worlds, and `ProbeMod/` the mod folder it builds into. It works with and without the addon, so the game's own worlds can be measured the same way.
- `Unit/` is the unit test project.
- `output/` holds the test save data, the game's logs and every run's results. It is not tracked.

## Reading the results

Settlements are counted by the land they are on, next to the share of that land on the whole planet in brackets. Harsh land is desert, ice, swamp, lava, scarlands and anything polluted. Kin is how many of a settlement's three nearest neighbours share its faction, next to what chance would give. The days say how many factions a colony reaches by caravan across country, from 1500 places the game would start a player in, and how many of those places reach all of them, without and with the roads.

A piece is all the road of one kind that hangs together, and its length runs from end to end along the longest way through it. A trip goes by road between two random settlements. It climbs twice when it gets onto a greater road, off it and onto one again.

A world made with the addon switched off in its preset has to be the very one the game job recorded. Errors from any mod fail a run, and so do roads known to only one of their two tiles, roads over impassable ground and settlements or roads that a save does not bring back.
