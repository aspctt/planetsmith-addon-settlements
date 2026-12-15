// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using System.Diagnostics;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Planetsmith.Compatibility;
using Planetsmith.Generation;
using PlanetsmithSettlements.Compatibility;
using PlanetsmithSettlements.Land;
using PlanetsmithSettlements.Settings;
using PlanetsmithSettlements.Settlements;
using PlanetsmithSettlements.Tiles;

namespace PlanetsmithSettlements.Roads;

/// <summary>
/// Puts the planned roads on a world in place of the game's. The plan starts from the settlements
/// as they stand when the roads are due, whoever placed them.
/// </summary>
public static class RoadGeneration
{
	//// Constants
	
	private const int LUCK_PURPOSE = 51;
	
	private const string EMPIRE_CATEGORY = "Empire";
	private const string RUINS_LANDMARK = "Ruins";
	
	// How much each kind of land adds to how important a town is. Cities grow where goods
	// change boats.
	private const float PLAIN_IMPORTANCE = 0.12f;
	private const float RIVER_IMPORTANCE = 0.9f;
	private const float SHORE_IMPORTANCE = 1f;
	private const float FARMLAND_IMPORTANCE = 0.6f;
	
	// A faction's first town is its capital, and raiders have hideouts rather than cities.
	private const float CAPITAL_FACTOR = 2f;
	private const float RAIDER_FACTOR = 0.5f;
	
	//// References and State
	
	// The land as surveyed for the settlements, kept for the roads of the same world.
	private static WorldLand? keptLand;
	
	//// Private Functions
	
	private static float FactorOf(TechLevel techLevel)
	{
		return techLevel switch
		{
			<= TechLevel.Neolithic => 0.7f,
			TechLevel.Medieval => 0.85f,
			TechLevel.Industrial => 1f,
			TechLevel.Spacer => 1.1f,
			_ => 1.25f,
		};
	}
	
	/// <summary>The greatest road an enemy of everybody can build between its own towns.</summary>
	private static RoadTier GreatestFor(TechLevel techLevel)
	{
		return techLevel switch
		{
			<= TechLevel.Neolithic => RoadTier.Dirt,
			TechLevel.Medieval => RoadTier.Stone,
			_ => RoadTier.Asphalt,
		};
	}
	
	private static RoadTier Lesser(RoadTier first, RoadTier second) => first < second ? first : second;
	
	private static RoadTown DescribeTown(int tileId, FactionDef def, FactionRecipe recipe, LandSurvey land, int faction, bool isCapital, int seed)
	{
		// Judge how important it is
		float importance = PLAIN_IMPORTANCE
			+ RIVER_IMPORTANCE * land.ValueOf(LandKind.River, tileId)
			+ SHORE_IMPORTANCE * land.ValueOf(LandKind.Shore, tileId)
			+ FARMLAND_IMPORTANCE * land.ValueOf(LandKind.Farmland, tileId);
		importance *= FactorOf(def.techLevel) * (isCapital ? CAPITAL_FACTOR : 1f) * (recipe.Role == FactionRole.Raider ? RAIDER_FACTOR : 1f);
		importance *= 0.6f + 0.8f * TileRandom.Unit(TileRandom.SeedFor(seed, LUCK_PURPOSE), tileId);
		
		// See which roads it may have
		// Nobody builds a real road to somebody who is at war with everyone.
		RoadTier fromOwn = recipe.Role == FactionRole.Enemy ? Lesser(recipe.BestRoad, GreatestFor(def.techLevel)) : recipe.BestRoad;
		RoadTier fromOthers = recipe.Role == FactionRole.Ordinary ? recipe.BestRoad : Lesser(recipe.BestRoad, RoadTier.Dirt);
		bool isImperial = def.categoryTag == EMPIRE_CATEGORY;
		bool canHaveRail = recipe.Role == FactionRole.Ordinary && def.techLevel >= TechLevel.Industrial;
		return new RoadTown(tileId, importance, faction, isImperial, fromOwn, fromOthers, canHaveRail);
	}
	
	/// <summary>
	/// Lists where the settlements are and whose. Those on the world, unless a preset of
	/// Worldbuilder's is going to put others in their place, as the roads would then lead nowhere.
	/// </summary>
	private static List<(PlanetTile Tile, Faction Faction)> ListSettlements(PlanetLayer layer)
	{
		if (Worldbuilder.PresetTowns(layer) is { } presetTowns)
		{
			return presetTowns;
		}
		List<(PlanetTile, Faction)> settlements = new();
		foreach (Settlement settlement in Find.WorldObjects.Settlements)
		{
			if (settlement.Faction is { } faction)
			{
				settlements.Add((settlement.Tile, faction));
			}
		}
		return settlements;
	}
	
	/// <summary>Lists the towns to join, and has roads go round those that want none.</summary>
	private static List<RoadTown> ListTowns(PlanetLayer layer, LandSurvey land, RoadCosts costs, float harshLand, int seed)
	{
		List<RoadTown> towns = new();
		Dictionary<Faction, int> factions = new();
		Dictionary<Faction, FactionRecipe> recipes = new();
		foreach ((PlanetTile tile, Faction faction) in ListSettlements(layer))
		{
			if (tile.Layer != layer)
			{
				continue;
			}
			if (new VanillaExpandedFramework(faction.def).IsRoadless)
			{
				costs.Avoid(tile.tileId);
				continue;
			}
			
			// Nothing can reach a town on ground closed to roads, such as an ice sheet
			if (costs.Road[tile.tileId] <= 0)
			{
				continue;
			}
			bool isCapital = factions.TryAdd(faction, factions.Count);
			if (!recipes.TryGetValue(faction, out FactionRecipe? recipe))
			{
				recipes[faction] = recipe = new FactionRecipe(faction, harshLand);
			}
			towns.Add(DescribeTown(tile.tileId, faction.def, recipe, land, factions[faction], isCapital, seed));
		}
		return towns;
	}
	
	/// <summary>Puts the roads on the planet and returns how many of them did not take.</summary>
	private static int Build(PlanetLayer layer, IReadOnlyList<PlannedRoad> roads, RoadKinds kinds)
	{
		WorldGrid grid = Find.WorldGrid;
		foreach (PlannedRoad road in roads)
		{
			if (kinds.RoadFor(road.Tier) is { } def)
			{
				grid.OverlayRoad(new PlanetTile(road.First, layer), new PlanetTile(road.Second, layer), def);
			}
		}
		
		// Read them back
		// The game keeps whatever road of equal or greater priority is there already, without a word.
		int lost = 0;
		foreach (PlannedRoad road in roads)
		{
			RoadDef? built = grid.GetRoadDef(new PlanetTile(road.First, layer), new PlanetTile(road.Second, layer), false);
			if (built != kinds.RoadFor(road.Tier))
			{
				lost++;
			}
		}
		return lost;
	}
	
	/// <summary>
	/// Puts ruins where highways run out, so they once led somewhere. Only Odyssey has those, and
	/// only a tile that would do for them gets them. The game places its own landmarks right after
	/// the roads and leaves tiles alone that have one already.
	/// </summary>
	private static void MarkRuins(PlanetLayer layer, IReadOnlyList<int> tileIds)
	{
		// Sanity check
		LandmarkDef? ruins = DefDatabase<LandmarkDef>.GetNamedSilentFail(RUINS_LANDMARK);
		if (ruins == null || !ruins.EverValid())
		{
			return;
		}
		
		// The roads are done by now, and a landmark another mod cannot take is no reason to have
		// the game lay its own on top of them
		try
		{
			foreach (int tileId in tileIds)
			{
				PlanetTile tile = new(tileId, layer);
				if (ruins.IsValidTile(tile, layer))
				{
					Find.World.landmarks.AddLandmark(ruins, tile, layer, true);
				}
			}
		}
		catch (Exception exception)
		{
			Log.Error($"[Planetsmith - Settlements Addon] Could not put ruins at the end of the broken highways. {exception}");
		}
	}
	
	//// Public API
	
	/// <summary>
	/// Whether the addon lays the roads of a layer rather than the game. It stands aside for a
	/// preset of Worldbuilder's that brings its own land, which comes with roads of its own.
	/// </summary>
	public static bool IsWantedOn(PlanetLayer layer)
	{
		return layer.IsRootSurface && SettlementsMod.Addon.Active.isLayingRoads && !ModCompatibility.IsWorldbuilderTerrainPresetActive();
	}
	
	/// <summary>Keeps a survey of the land for the roads that follow the settlements.</summary>
	public static void KeepLand(WorldLand land)
	{
		keptLand = land;
	}
	
	/// <summary>Plans and builds every road and railway of a layer.</summary>
	public static void Run(PlanetLayer layer, World world)
	{
		// Sanity check
		// Worldbuilder draws a preview of the planet with no settlements on it, again for every
		// slider moved, so this comes before anything that takes time.
		WorldLand? land = keptLand;
		keptLand = null;
		if (Find.WorldObjects.Settlements.Count == 0)
		{
			return;
		}
		
		// Plan
		Stopwatch timer = Stopwatch.StartNew();
		if (land == null || !land.IsOf(layer))
		{
			land = new WorldLand(layer);
		}
		int seed = world.info.Seed;
		GenerationSettings settings = SettlementsMod.Addon.Active;
		RoadKinds kinds = new(WorldTechLevel.Current);
		// Past twice the usual there are no more roads to be had, as measured for the settings
		RoadOptions options = new(Math.Min(GenerationSettings.MOST_ROAD_DENSITY, settings.roadDensity * Worldbuilder.SettlementRoadDensity), kinds.HasGreatRoads ? Worldbuilder.AncientRoadDensity : 0f, settings.brokenHighways, settings.isLayingRailways && kinds.HasRail);
		RoadCosts costs = new(layer, land.Graph, land.Survey, seed);
		List<RoadTown> towns = ListTowns(layer, land.Survey, costs, settings.harshLand, seed);
		RoadPlanner planner = new(land.Graph, costs, land.Survey, towns, TileScale.Of(layer).Width, seed, options);
		planner.Plan();
		
		// Build
		int lost = Build(layer, planner.Roads, kinds);
		MarkRuins(layer, planner.Ruins);
		Log.Message($"[Planetsmith - Settlements Addon] Joined {towns.Count} settlements with {planner.Roads.Count} tiles of road in {timer.ElapsedMilliseconds} ms, with {planner.Ruins.Count} highways running out in the wild.");
		if (lost > 0)
		{
			Log.Warning($"[Planetsmith - Settlements Addon] {lost} tiles of road gave way to roads another mod had laid.");
		}
	}
}
