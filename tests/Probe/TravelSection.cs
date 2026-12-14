// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Planetsmith.TestRunner;
using RimWorld;
using RimWorld.Planet;
using Verse;
using PlanetsmithSettlements.Tiles;

namespace PlanetsmithSettlements.Probe;

/// <summary>
/// How many factions a colony can reach by caravan, from places a player might start in. RimWorld
/// plays on trade, visits and raids between neighbours, so gathering factions into regions
/// must not put them out of reach.
///
/// The travel rules are the game's own (Caravan_PathFollower.CostToMove) at the default speed,
/// with the winter left out: how hard it bites depends on the day a caravan leaves.
/// </summary>
public class TravelSection : IReportSection
{
	//// Types
	
	/// <summary>How far away every faction is, from all the starts.</summary>
	private class Reach
	{
		public readonly float[] FactionsWithin = new float[DAY_LIMITS.Length];
		public float ReachingAll;
		public float MedianFarthest;
		public float Farthest90;
		
		public void Write(JsonWriter writer)
		{
			for (int limit = 0; limit < DAY_LIMITS.Length; limit++)
			{
				writer.Property($"factionsWithin{DAY_LIMITS[limit]}", FactionsWithin[limit]);
			}
			writer.Property("reachingAll", ReachingAll);
			writer.Property("medianFarthest", MedianFarthest);
			writer.Property("farthest90", Farthest90);
		}
	}
	
	//// Constants
	
	private static readonly int[] DAY_LIMITS = { 5, 10, 15 };
	
	// Caravans rest from 22 to 6, which leaves 16 hours of 2500 ticks on the road.
	private const float TRAVEL_TICKS_PER_DAY = 16f * 2500f;
	
	// The game never lets a step take less or more than this (Caravan_PathFollower).
	private const float MINIMUM_STEP_TICKS = 1f;
	private const float MAXIMUM_STEP_TICKS = 30000f;
	
	// A tile the game calls impassable has this difficulty.
	private const float IMPASSABLE_DIFFICULTY = 1000f;
	
	// Where a player might start: a biome the game itself would pick, neither frozen nor
	// scorching over the year.
	private const int START_COUNT = 1500;
	private const int START_SEED = 2;
	private const float COLDEST_START = 0f;
	private const float HOTTEST_START = 30f;
	
	// Days that stand for no way at all, beyond any real trip.
	private const float NO_WAY = 9999f;
	
	//// References and State
	
	private readonly int factionCount;
	private readonly List<int> starts = new();
	private readonly Reach offRoad = new();
	private readonly Reach byRoad = new();
	
	//// Private Functions
	
	/// <summary>Ticks to enter every tile across country, 0 where nobody can.</summary>
	private static float[] EntryTicks(PlanetLayer layer)
	{
		float[] ticks = new float[layer.TilesCount];
		for (int tileId = 0; tileId < ticks.Length; tileId++)
		{
			PlanetTile tile = layer[tileId].tile;
			float difficulty = WorldPathGrid.CalculatedMovementDifficultyAt(tile, true);
			if (difficulty < IMPASSABLE_DIFFICULTY)
			{
				difficulty -= WorldPathGrid.GetCurrentWinterMovementDifficultyOffset(tile);
				ticks[tileId] = difficulty * CaravanTicksPerMoveUtility.DefaultTicksPerMove;
			}
		}
		return ticks;
	}
	
	/// <summary>
	/// What the road from a tile to each of its neighbours does to the time, 1 without one. The game
	/// asks the tile a caravan leaves, and a biome without roads keeps any it has to itself.
	/// </summary>
	private static float[] RoadMultipliers(WorldSurvey survey)
	{
		float[] multipliers = new float[survey.Graph.EntryCount];
		Array.Fill(multipliers, 1f);
		foreach (RoadLink link in survey.Roads)
		{
			float multiplier = DefDatabase<RoadDef>.GetNamed(link.Road).movementCostMultiplier;
			
			// The walk goes backwards, so the entry from a tile to its neighbour stands for leaving
			// the neighbour
			if (survey.Layer[link.First].PrimaryBiome.allowRoads)
			{
				multipliers[survey.Graph.FindEntry(link.Second, link.First)] = multiplier;
			}
			if (survey.Layer[link.Second].PrimaryBiome.allowRoads)
			{
				multipliers[survey.Graph.FindEntry(link.First, link.Second)] = multiplier;
			}
		}
		return multipliers;
	}
	
	/// <summary>
	/// Days from every tile to the nearest of the goals. Walked backwards from the goals, so a
	/// step costs what it takes to enter the tile nearer to them.
	/// </summary>
	private static float[] DaysTo(List<int> goals, TileGraph graph, float[] entryTicks, float[]? roadMultipliers)
	{
		float[] ticks = new float[graph.TileCount];
		Array.Fill(ticks, float.MaxValue);
		PriorityQueue<int, float> unvisited = new();
		foreach (int goal in goals)
		{
			ticks[goal] = 0f;
			unvisited.Enqueue(goal, 0f);
		}
		while (unvisited.TryDequeue(out int tileId, out float ticksHere))
		{
			// A tile is queued again whenever a shorter way turns up, and the longer ones are stale
			if (ticksHere > ticks[tileId] || entryTicks[tileId] <= 0f)
			{
				continue;
			}
			for (int entry = graph.FirstEntry(tileId); entry < graph.EndEntry(tileId); entry++)
			{
				int neighbor = graph.NeighborAt(entry);
				float step = Math.Clamp(entryTicks[tileId] * (roadMultipliers?[entry] ?? 1f), MINIMUM_STEP_TICKS, MAXIMUM_STEP_TICKS);
				if (entryTicks[neighbor] > 0f && ticksHere + step < ticks[neighbor])
				{
					ticks[neighbor] = ticksHere + step;
					unvisited.Enqueue(neighbor, ticks[neighbor]);
				}
			}
		}
		for (int tileId = 0; tileId < ticks.Length; tileId++)
		{
			ticks[tileId] = ticks[tileId] == float.MaxValue ? NO_WAY : ticks[tileId] / TRAVEL_TICKS_PER_DAY;
		}
		return ticks;
	}
	
	private void Measure(Reach reach, List<List<int>> townsByFaction, TileGraph graph, float[] entryTicks, float[]? roadMultipliers)
	{
		// Work out the days to every faction, each on its own thread
		float[][] daysTo = new float[townsByFaction.Count][];
		void MeasureFaction(int faction)
		{
			daysTo[faction] = DaysTo(townsByFaction[faction], graph, entryTicks, roadMultipliers);
		}
		Parallel.For(0, townsByFaction.Count, MeasureFaction);
		
		// Look at them from every start
		int[] within = new int[DAY_LIMITS.Length];
		int reachingAll = 0;
		float[] farthest = new float[starts.Count];
		for (int start = 0; start < starts.Count; start++)
		{
			foreach (float[] days in daysTo)
			{
				farthest[start] = Math.Max(farthest[start], days[starts[start]]);
				for (int limit = 0; limit < DAY_LIMITS.Length; limit++)
				{
					if (days[starts[start]] <= DAY_LIMITS[limit])
					{
						within[limit]++;
					}
				}
			}
			if (farthest[start] <= DAY_LIMITS[^1])
			{
				reachingAll++;
			}
		}
		for (int limit = 0; limit < DAY_LIMITS.Length; limit++)
		{
			reach.FactionsWithin[limit] = (float)within[limit] / starts.Count;
		}
		reach.ReachingAll = (float)reachingAll / starts.Count;
		Array.Sort(farthest);
		reach.MedianFarthest = farthest[farthest.Length / 2];
		reach.Farthest90 = farthest[farthest.Length * 9 / 10];
	}
	
	//// Public API
	
	public string Name => "travel";
	
	public TravelSection(WorldSurvey survey)
	{
		// Pick the starts, the same ones on every run of a world
		List<int> candidates = new();
		for (int tileId = 0; tileId < survey.IsHabitable.Length; tileId++)
		{
			Tile tile = survey.Layer[tileId];
			if (survey.IsHabitable[tileId] && tile.PrimaryBiome.canAutoChoose && tile.temperature >= COLDEST_START && tile.temperature <= HOTTEST_START)
			{
				candidates.Add(tileId);
			}
		}
		System.Random random = new(START_SEED);
		for (int draw = 0; draw < START_COUNT && candidates.Count > 0; draw++)
		{
			starts.Add(candidates[random.Next(candidates.Count)]);
		}
		
		// Group the settlements by faction
		Dictionary<Faction, List<int>> towns = new();
		foreach (SurveyedSettlement settlement in survey.Settlements)
		{
			if (!towns.TryGetValue(settlement.Faction, out List<int>? own))
			{
				towns[settlement.Faction] = own = new List<int>();
			}
			own.Add(settlement.TileId);
		}
		factionCount = towns.Count;
		if (starts.Count == 0 || factionCount == 0)
		{
			return;
		}
		
		// Travel across country, which shows the settlements alone, then with the roads
		List<List<int>> townsByFaction = new(towns.Values);
		float[] entryTicks = EntryTicks(survey.Layer);
		Measure(offRoad, townsByFaction, survey.Graph, entryTicks, null);
		Measure(byRoad, townsByFaction, survey.Graph, entryTicks, RoadMultipliers(survey));
	}
	
	public void Write(JsonWriter writer)
	{
		writer.Property("factions", factionCount);
		writer.Property("starts", starts.Count);
		writer.BeginObject("offRoad");
		offRoad.Write(writer);
		writer.EndObject();
		writer.BeginObject("byRoad");
		byRoad.Write(writer);
		writer.EndObject();
	}
}
