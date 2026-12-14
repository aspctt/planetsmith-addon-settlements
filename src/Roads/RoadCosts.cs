// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Planetsmith.Generation;
using PlanetsmithSettlements.Land;
using PlanetsmithSettlements.Tiles;

namespace PlanetsmithSettlements.Roads;

/// <summary>
/// What it takes to build a road and a railway across every tile, as whole numbers around 100 for an
/// open plain. 0 closes a tile.
///
/// These are the addon's own numbers rather than what a caravan pays. Those change with the
/// season, which would bend a planet's roads around one winter, and mods that add roads change
/// them too.
/// </summary>
public sealed class RoadCosts
{
	//// Constants
	
	private const int WANDER_PURPOSE = 31;
	private const int ROUGHNESS_PURPOSE = 32;
	
	/// <summary>What a tile of open plain costs, to turn costs into distances.</summary>
	public const float PLAIN_COST = 100f;
	
	private const float CHEAPEST_COST = 40f;
	
	// What each step of hilliness does to the cost, from flat to mountainous. Trains cannot climb,
	// so for rails hills are far worse.
	private static readonly float[] ROAD_HILL_FACTORS = { 1f, 1.25f, 2f, 4.5f };
	private static readonly float[] RAIL_HILL_FACTORS = { 1f, 1.7f, 4f, 12f };
	
	// What bridging each size of river adds, from none to the largest, next to a plain tile.
	private static readonly float[] RIVER_COSTS = { 0f, 0.05f, 0.25f, 0.7f, 1.4f };
	private const float RAIL_RIVER_FACTOR = 1.5f;
	
	// Deserts are as open as a plain to the game, but nobody builds through one without need.
	private const float DESERT_FACTOR = 1.2f;
	
	// A gentle wander over this many tiles and a little roughness from one tile to the next, or
	// every road over a plain would be ruler straight.
	private const float WANDER_TILES = 13f;
	private const float WANDER_STRENGTH = 0.2f;
	private const float ROUGHNESS_STRENGTH = 0.08f;
	
	// How much more it costs to go through a place roads had better go round.
	private const int AVOIDED_FACTOR = 10;
	
	//// References and State
	
	public readonly int[] Road;
	public readonly int[] Rail;
	public readonly int OpenCount;
	
	//// Private Functions
	
	/// <summary>How much a biome costs to build through, by how hard the game finds it to cross.</summary>
	private static float FactorOf(BiomeDef biome)
	{
		return biome.movementDifficulty switch { >= 4f => 2.6f, >= 2f => 1.5f, > 1f => 1.3f, _ => 1f };
	}
	
	//// Public API
	
	public RoadCosts(PlanetLayer layer, TileGraph graph, LandSurvey land, int seed)
	{
		int tileCount = graph.TileCount;
		Road = new int[tileCount];
		Rail = new int[tileCount];
		
		// Read the biomes once
		Dictionary<BiomeDef, float> factors = new();
		foreach (BiomeDef biome in DefDatabase<BiomeDef>.AllDefsListForReading)
		{
			factors[biome] = biome.allowRoads && !biome.impassable ? FactorOf(biome) : 0f;
		}
		
		// Work out every tile that can have a road
		int wanderSeed = TileRandom.SeedFor(seed, WANDER_PURPOSE);
		int roughnessSeed = TileRandom.SeedFor(seed, ROUGHNESS_PURPOSE);
		void WorkOutRange(int start, int end)
		{
			for (int tileId = start; tileId < end; tileId++)
			{
				Tile tile = layer[tileId];
				float biome = factors[tile.PrimaryBiome];
				if (biome <= 0f || tile.WaterCovered || tile.hilliness == Hilliness.Impassable || tile.hilliness == Hilliness.Undefined)
				{
					continue;
				}
				if (land.IsDesert[tileId])
				{
					biome *= DESERT_FACTOR;
				}
				int hills = (int)tile.hilliness - (int)Hilliness.Flat;
				float river = RIVER_COSTS[land.RiverSize[tileId]];
				float wander = 1f + WANDER_STRENGTH * TileRandom.Noise(wanderSeed, graph.CenterOf(tileId), WANDER_TILES, 3) + ROUGHNESS_STRENGTH * (TileRandom.Unit(roughnessSeed, tileId) - 0.5f);
				Road[tileId] = (int)Math.Max(CHEAPEST_COST, PLAIN_COST * wander * (biome * ROAD_HILL_FACTORS[hills] + river));
				Rail[tileId] = (int)Math.Max(CHEAPEST_COST, PLAIN_COST * wander * (biome * biome * RAIL_HILL_FACTORS[hills] + river * RAIL_RIVER_FACTOR));
			}
		}
		TileWork.ForEachRange(tileCount, WorkOutRange);
		
		foreach (int cost in Road)
		{
			if (cost > 0)
			{
				OpenCount++;
			}
		}
	}
	
	/// <summary>Costs from arrays of their own, for tests that have no planet.</summary>
	public RoadCosts(int[] road, int[] rail)
	{
		Road = road;
		Rail = rail;
		foreach (int cost in road)
		{
			if (cost > 0)
			{
				OpenCount++;
			}
		}
	}
	
	/// <summary>
	/// Closes narrow passes to railways: tiles with open ground on two sides and none to walk round
	/// them on, such as a neck of land one tile wide. Only one road or railway fits between two
	/// tiles, and a railway there would cut off whoever lives beyond.
	/// </summary>
	public void LeavePassesToRoads(TileGraph graph)
	{
		for (int tileId = 0; tileId < Rail.Length; tileId++)
		{
			if (Rail[tileId] <= 0)
			{
				continue;
			}
			
			// Count the stretches of open ground around the tile
			// Every one starts at an open side right after a closed one.
			int firstEntry = graph.FirstEntry(tileId);
			int sides = graph.EndEntry(tileId) - firstEntry;
			int stretches = 0;
			for (int side = 0; side < sides; side++)
			{
				if (Road[graph.NeighborAt(firstEntry + side)] > 0 && Road[graph.NeighborAt(firstEntry + (side + sides - 1) % sides)] <= 0)
				{
					stretches++;
				}
			}
			if (stretches > 1)
			{
				Rail[tileId] = 0;
			}
		}
	}
	
	/// <summary>Has roads go round a tile, unless there is hardly any other way.</summary>
	public void Avoid(int tileId)
	{
		Road[tileId] *= AVOIDED_FACTOR;
		Rail[tileId] *= AVOIDED_FACTOR;
	}
}
