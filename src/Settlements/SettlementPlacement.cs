// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using System.Diagnostics;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using PlanetsmithSettlements.Compatibility;
using PlanetsmithSettlements.Land;
using PlanetsmithSettlements.Tiles;

namespace PlanetsmithSettlements.Settlements;

/// <summary>
/// The settlements of one world while the game's faction step runs. The game goes on deciding how
/// many towns there are, whose they are and what they are called, and asks here which tiles
/// will do.
/// </summary>
public sealed class SettlementPlacement
{
	//// Constants
	
	private const int TOWN_PURPOSE = 21;
	private const int COUNT_PURPOSE = 22;
	private const int FACTION_PURPOSE = 23;
	
	//// References and State
	
	private readonly PlanetLayer layer;
	private readonly SettlementPlanner planner;
	private readonly float totalWeight;
	private readonly Dictionary<Faction, FactionPlan> plans = new();
	private readonly HashSet<int> notedTowns = new();
	private readonly Stopwatch timer = new();
	private readonly int seed;
	private int townsAsked;
	private int factionsStarted;
	private int townsAsWanted;
	private int townsAnywhere;
	
	/// <summary>The placement under way, or null outside of the faction step.</summary>
	public static SettlementPlacement? Current { get; private set; }
	
	/// <summary>The layer's land, kept for the roads that come after.</summary>
	public readonly WorldLand Land;
	
	//// Private Functions
	
	private static bool HasTownsOnSurface(FactionDef faction)
	{
		return !faction.isPlayer && !faction.hidden && faction.settlementGenerationWeight > 0f && faction.layerWhitelist.NullOrEmpty();
	}
	
	/// <summary>
	/// How much weight the factions of this world have together, for what part of the towns each
	/// will get. The game makes them one after another, so the list it works from is asked.
	/// </summary>
	private static float SumWeights(List<FactionDef>? factions)
	{
		float total = 0f;
		if (factions != null)
		{
			foreach (FactionDef faction in factions)
			{
				total += HasTownsOnSurface(faction) ? faction.settlementGenerationWeight : 0f;
			}
			return total;
		}
		
		// Without a list the game takes every faction that has to be there
		foreach (FactionDef faction in DefDatabase<FactionDef>.AllDefsListForReading)
		{
			total += HasTownsOnSurface(faction) ? faction.settlementGenerationWeight * faction.requiredCountAtGameStart : 0f;
		}
		return total;
	}
	
	/// <summary>How many towns the game is about to make, by the same sum it uses itself (FactionGenerator).</summary>
	private static float ExpectTowns(PlanetLayer layer, WorldInfo info)
	{
		float coverage = layer.Def.viewAngleSettlementsFactorCurve.Evaluate(Mathf.Clamp01(layer.ViewAngle / 180f));
		return layer.TilesCount / 100000f * layer.Def.settlementsPer100kTiles.Average * info.overallPopulation.GetScaleFactor() * coverage;
	}
	
	private FactionPlan PlanFor(Faction faction)
	{
		if (!plans.TryGetValue(faction, out FactionPlan? plan))
		{
			float share = faction.def.settlementGenerationWeight / Math.Max(totalWeight, faction.def.settlementGenerationWeight);
			VanillaExpandedFramework rules = new(faction.def);
			bool MayTake(int tileId) => rules.Allows(layer[tileId]);
			plans[faction] = plan = planner.AddFaction(new FactionRecipe(faction), share, rules.HasLandRules ? MayTake : null);
		}
		return plan;
	}
	
	/// <summary>
	/// Notes towns nobody asked about here, such as ones another mod put up by itself, so ours
	/// keep their distance from them too.
	/// </summary>
	private void NoteOtherTowns()
	{
		foreach (WorldObject town in Find.WorldObjects.Settlements)
		{
			if (town.Tile.Layer == layer && notedTowns.Add(town.Tile.tileId))
			{
				planner.NoteTown(town.Tile.tileId, null);
			}
		}
	}
	
	private SettlementPlacement(PlanetLayer layer, World world)
	{
		this.layer = layer;
		timer.Start();
		seed = world.info.Seed;
		Land = new WorldLand(layer);
		totalWeight = SumWeights(world.info.factions);
		planner = new SettlementPlanner(Land.Graph, Land.Survey, seed, ExpectTowns(layer, world.info));
		timer.Stop();
	}
	
	//// Public API
	
	/// <summary>Gets ready for a layer's factions. Everything is worked out afresh for every world.</summary>
	public static void Begin(PlanetLayer layer, World world)
	{
		Current = new SettlementPlacement(layer, world);
	}
	
	/// <summary>Stops answering, and hands back what there was.</summary>
	public static SettlementPlacement? End()
	{
		SettlementPlacement? ended = Current;
		Current = null;
		return ended;
	}
	
	/// <summary>Starts the game's random numbers afresh for the next faction to be made.</summary>
	public void SteadyFaction()
	{
		Rand.Seed = TileRandom.SeedFor(seed, FACTION_PURPOSE + 100 * factionsStarted++);
	}
	
	/// <summary>Starts them afresh once every faction is made, when the game goes on to draw how many towns there will be.</summary>
	public void SteadyTownCount()
	{
		Rand.Seed = TileRandom.SeedFor(seed, COUNT_PURPOSE);
	}
	
	/// <summary>Opens the question of where a faction's next town goes, or returns null when the game had better decide alone.</summary>
	public SettlementChoice? Choose(PlanetLayer askedLayer, Faction? faction)
	{
		// Sanity check
		// Hidden factions have camps rather than towns, and nothing with no faction is a town.
		if (askedLayer != layer || faction == null || faction.IsPlayer || faction.Hidden || faction.temporary || !planner.HasLand)
		{
			return null;
		}
		
		timer.Start();
		NoteOtherTowns();
		SettlementChoice choice = new(planner, PlanFor(faction), layer.TilesCount);
		timer.Stop();
		
		// Start the game's random numbers afresh for every town
		// The game draws the tile next, then the name and whose town comes after. Anything that
		// uses up one number more or less, such as a mod that names one thing more, would move
		// every town that follows.
		Rand.Seed = TileRandom.SeedFor(seed, TOWN_PURPOSE + 100 * townsAsked++);
		return choice;
	}
	
	/// <summary>Writes down where a town went.</summary>
	public void Settle(SettlementChoice choice, int tileId)
	{
		// Count how it went, which is the first thing to look at when a planet looks wrong
		if (choice.IsFirstChoice(tileId))
		{
			townsAsWanted++;
		}
		else if (!choice.IsOffered(tileId))
		{
			townsAnywhere++;
		}
		choice.Settle(tileId);
		notedTowns.Add(tileId);
	}
	
	/// <summary>One line for the log about what came out of it.</summary>
	public string Describe()
	{
		return $"Chose the land for {notedTowns.Count} settlements of {plans.Count} factions in {timer.ElapsedMilliseconds} ms, besides the game's own search. {townsAsWanted} are on the land they were meant for and {townsAnywhere} wherever there was room. Mean spacing {planner.Spacing:F1} tiles.";
	}
}
