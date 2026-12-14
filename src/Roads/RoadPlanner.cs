// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using UnityEngine;
using PlanetsmithSettlements.Land;
using PlanetsmithSettlements.Tiles;

namespace PlanetsmithSettlements.Roads;

/// <summary>
/// Plans a planet's roads and railways.
///
/// The towns are joined up on a small graph first. Long lines are picked on it from the highways
/// down, each from one town to another over the links that carry the most, and only then are
/// they drawn on tiles. One line has one kind of road from end to end, where the game rolls a
/// new one for every two neighbours. Lesser lines end at towns or where they meet a greater
/// road, so they split off it.
/// </summary>
public sealed class RoadPlanner
{
	//// Constants
	
	private const int RUIN_PURPOSE = 41;
	private const int BROKEN_PURPOSE = 42;
	
	// How much of the network each tier takes up, from paths to highways. Paths get whatever is
	// left over.
	private static readonly float[] NETWORK_SHARES = { 0f, 0.30f, 0.22f, 0.16f, 0.14f };
	
	// The shortest a line of each tier may be, the longest, and how far it may stray from a
	// straight one, from paths up to highways and rails. Lengths are counted in the mean spacing
	// of towns, so they fit any population.
	private static readonly float[] SHORTEST_LINES = { 0f, 0.45f, 1.3f, 2.6f, 5f, 5f };
	private static readonly float[] LONGEST_LINES = { float.MaxValue, float.MaxValue, float.MaxValue, 10f, 16f, 16f };
	private static readonly float[] LARGEST_DETOURS = { 9f, 9f, 3f, 1.8f, 1.45f, 1.45f };
	
	// Highways and railways are long in plain tiles as well. The shortest one a planet allows is
	// somewhere between the first two.
	private const float LEAST_GREAT_LINE = 60f;
	private const float MOST_LEAST_GREAT_LINE = 200f;
	private const float LONGEST_GREAT_LINE = 600f;
	
	// Which part of the towns, the greatest first, the greater lines may end at.
	private const float GREAT_TOWNS = 0.12f;
	private const float ASPHALT_TOWNS = 0.4f;
	
	// How good a way through a third town has to be to make a direct road pointless. The higher,
	// the fewer links stay. The second is for twice as many roads as usual.
	private const float ROAD_DETOUR_EXPONENT = 3f;
	private const float DENSE_DETOUR_EXPONENT = 1.2f;
	private const float RAIL_DETOUR_EXPONENT = 8f;
	
	// The most a link may cost that keeps a single town connected, next to the link in the
	// middle, and how much more for every doubling of the towns it serves.
	private const float ROAD_TREE_LIMIT = 2.2f;
	private const float ROAD_TREE_GROWTH = 0.6f;
	
	// The same limit for half as many roads as usual and for twice as many.
	private const float SPARSE_TREE_LIMIT = 0.8f;
	private const float DENSE_TREE_LIMIT = 3.5f;
	
	// What going along a road that is there already costs next to a new one, as usual and for twice
	// as many roads. It matters more than how many links there are: as long as following a road
	// is this cheap, further links add next to no road of their own.
	private const float ROAD_REUSE = 0.3f;
	private const float DENSE_ROAD_REUSE = 0.8f;
	private const float RAIL_TREE_LIMIT = 1.6f;
	private const float RAIL_EXTRA_LIMIT = 0.8f;
	private const float RAIL_TREE_GROWTH = 0.4f;
	
	// How much easier the busiest links are to travel than empty ones.
	private const float ROAD_BUSY_DISCOUNT = 0.45f;
	private const float RAIL_BUSY_DISCOUNT = 0.3f;
	
	// How much of the railway links that are worth having gets built.
	private const float RAIL_NETWORK_SHARE = 0.7f;
	
	// A great road goes through a town on its way when that costs at most this much more than
	// passing it by. Lesser ones always go through.
	private const float HIGHWAY_DETOUR = 1.10f;
	private const float ASPHALT_DETOUR = 1.15f;
	
	// How important the towns are falls off with their rank by this power, as it does on Earth.
	private const float RANK_POWER = -0.8f;
	
	// How far past the last town a broken highway goes on, and how far its end is from any
	// other town, in mean spacings.
	private const float NEAREST_RUIN = 0.6f;
	private const float FARTHEST_RUIN = 1.6f;
	private const float RUIN_DISTANCE = 0.4f;
	
	// How far it may turn from where it was going, as the cosine of the angle.
	private const float RUIN_DIRECTION = 0.25f;
	
	// A railway through a town takes two of the ways out of it, and the roads need another.
	private const int FEWEST_STATION_SIDES = 3;
	
	//// References and State
	
	private readonly TileGraph graph;
	private readonly RoadCosts costs;
	private readonly LandSurvey? land;
	private readonly IReadOnlyList<RoadTown> towns;
	private readonly int seed;
	private readonly RoadOptions options;
	private readonly int[] townTiles;
	private readonly float[] importance;
	private readonly int[] ranks;
	private readonly TileFlood flood;
	private readonly RoadDrawer drawer;
	private readonly float[] shortestLines = new float[SHORTEST_LINES.Length];
	private readonly float[] longestLines = new float[LONGEST_LINES.Length];
	private readonly List<int> ruins = new();
	private readonly int[] costToTown;
	
	/// <summary>How far one town is from the next on average, in tiles.</summary>
	public readonly float Spacing;
	
	//// Private Functions
	
	/// <summary>Ranks the towns, the greatest first, and shares importance out by rank.</summary>
	private void RankTowns()
	{
		int[] order = new int[towns.Count];
		for (int town = 0; town < order.Length; town++)
		{
			order[town] = town;
		}
		
		int CompareByImportance(int first, int second)
		{
			int byImportance = towns[second].Importance.CompareTo(towns[first].Importance);
			return byImportance != 0 ? byImportance : towns[first].TileId.CompareTo(towns[second].TileId);
		}
		
		Array.Sort(order, CompareByImportance);
		for (int rank = 0; rank < order.Length; rank++)
		{
			ranks[order[rank]] = rank;
			importance[order[rank]] = MathF.Pow(rank + 1, RANK_POWER);
		}
	}
	
	/// <summary>
	/// Works out how long lines have to be on this planet. Mods make planets with fewer and wider
	/// tiles. Counted in tiles alone a highway there would go round half of the world, and
	/// counted in ground covered it would be a handful of tiles, so it is the middle between the two.
	/// </summary>
	private void MeasureLines(float tileWidth)
	{
		float coarseness = MathF.Sqrt(tileWidth);
		for (int tier = 0; tier < shortestLines.Length; tier++)
		{
			shortestLines[tier] = SHORTEST_LINES[tier] * Spacing;
			longestLines[tier] = LONGEST_LINES[tier] == float.MaxValue ? float.MaxValue : LONGEST_LINES[tier] * Spacing;
			if (tier >= (int)RoadTier.Highway)
			{
				shortestLines[tier] = Math.Clamp(shortestLines[tier], LEAST_GREAT_LINE / coarseness, MOST_LEAST_GREAT_LINE / coarseness);
			}
			if (tier >= (int)RoadTier.Asphalt)
			{
				longestLines[tier] = Math.Min(longestLines[tier], LONGEST_GREAT_LINE / coarseness);
			}
		}
	}
	
	/// <summary>
	/// The most a link to a single town may cost for so many roads, next to the link in the middle.
	/// Measured to make the length of all roads follow the density. Few links cost close to the
	/// usual limit and many cost about half of it, so it falls slowly at first.
	/// </summary>
	private static float RoadTreeLimitAt(float density)
	{
		if (density >= 1f)
		{
			return Mathf.Lerp(ROAD_TREE_LIMIT, DENSE_TREE_LIMIT, density - 1f);
		}
		float part = density * 2f - 1f;
		return part >= 0f ? Mathf.Lerp(SPARSE_TREE_LIMIT, ROAD_TREE_LIMIT, part * part) : SPARSE_TREE_LIMIT * density * 2f;
	}
	
	private RoadTierRules RulesFor(RoadTier tier, int[] tiles)
	{
		float DistanceBetween(int first, int second) => graph.DistanceInTiles(tiles[first], tiles[second]);
		return new RoadTierRules(shortestLines[(int)tier], longestLines[(int)tier], LARGEST_DETOURS[(int)tier], DistanceBetween);
	}
	
	private List<int>? FindRoadBetween(int firstTown, int secondTown)
	{
		int goal = townTiles[secondTown];
		bool IsGoal(int tileId, int cost) => tileId == goal;
		return drawer.FindRoad(townTiles[firstTown], IsGoal);
	}
	
	private static void Append(List<int> path, List<int> leg)
	{
		path.AddRange(path.Count == 0 ? leg : leg.GetRange(1, leg.Count - 1));
	}
	
	/// <summary>
	/// Finds the tiles of a line from town to town. A great road leaves out a town on the way
	/// when going through it would cost too much more than passing by.
	/// </summary>
	private List<int>? FindLine(List<int> line, float largestDetour)
	{
		List<int> path = new();
		List<int>? known = null;
		int from = line[0];
		for (int stop = 1; stop < line.Count; stop++)
		{
			List<int>? leg = known ?? FindRoadBetween(from, line[stop]);
			known = null;
			if (leg == null)
			{
				break;
			}
			
			// See whether the next town is better reached without this one
			// Nothing is laid in between, so the way on from a town that stays is good for the
			// next round.
			if (stop < line.Count - 1 && largestDetour < float.MaxValue)
			{
				List<int>? onward = FindRoadBetween(line[stop], line[stop + 1]);
				known = onward;
				List<int>? direct = FindRoadBetween(from, line[stop + 1]);
				if (onward != null && direct != null && drawer.PriceOf(leg) + drawer.PriceOf(onward) > largestDetour * drawer.PriceOf(direct))
				{
					known = direct;
					continue;
				}
			}
			Append(path, leg);
			from = line[stop];
		}
		return path.Count > 1 ? path : null;
	}
	
	/// <summary>How good a place for a city a tile is, whoever built it.</summary>
	private float RuinValueOf(int tileId)
	{
		if (land == null)
		{
			return 1f;
		}
		return 0.1f + Math.Max(land.ValueOf(LandKind.River, tileId), Math.Max(land.ValueOf(LandKind.Shore, tileId), land.ValueOf(LandKind.Farmland, tileId)));
	}
	
	/// <summary>
	/// Carries a highway on past its last town to a place worth a city with no city there. The
	/// way keeps off other roads, or it would turn back along the highway it came from.
	/// </summary>
	private void BreakHighway(List<int> path, int number)
	{
		// Know where the highway was heading
		int town = path[^1];
		int before = path[Math.Max(0, path.Count - 1 - (int)Spacing)];
		Vector3 heading = (graph.CenterOf(town) - graph.CenterOf(before)).normalized;
		int ruinSeed = TileRandom.SeedFor(seed, RUIN_PURPOSE + 100 * number);
		
		// Look over the land ahead for the best place
		// The search goes on over everything in reach and only judges, so it never finds a goal.
		int best = -1;
		float bestValue = 0f;
		bool Judge(int tileId, int cost)
		{
			float distance = graph.DistanceInTiles(town, tileId) / Spacing;
			if (distance >= NEAREST_RUIN && distance <= FARTHEST_RUIN && costToTown[tileId] >= RUIN_DISTANCE * Spacing * RoadCosts.PLAIN_COST)
			{
				Vector3 direction = (graph.CenterOf(tileId) - graph.CenterOf(town)).normalized;
				float value = RuinValueOf(tileId) * (0.3f + TileRandom.Unit(ruinSeed, tileId));
				if (value > bestValue && Vector3.Dot(heading, direction) >= RUIN_DIRECTION)
				{
					best = tileId;
					bestValue = value;
				}
			}
			return cost > 2f * FARTHEST_RUIN * Spacing * RoadCosts.PLAIN_COST;
		}
		drawer.FindNewRoad(town, Judge);
		if (best < 0)
		{
			return;
		}
		
		// Build the road there
		// It belongs to the highway, so it stays one however short it is by itself.
		bool IsRuin(int tileId, int cost) => tileId == best;
		List<int>? way = drawer.FindNewRoad(town, IsRuin);
		if (way != null)
		{
			drawer.Extend(way, RoadTier.Highway);
			ruins.Add(best);
			
			// Nobody builds on from there, or the highway would lead somewhere after all
			costs.Avoid(best);
		}
	}
	
	/// <summary>
	/// Draws the highways and breaks some, as many as asked for out of those that could be. Only one
	/// end ever is broken, and a highway between two towns of the Empire is kept whole.
	/// </summary>
	private void DrawHighways(List<List<int>> highways)
	{
		for (int number = 0; number < highways.Count; number++)
		{
			// Turn the line so it starts at the Empire, or at the greater town
			List<int> line = highways[number];
			bool isFirstImperial = towns[line[0]].IsImperial;
			bool isLastImperial = towns[line[^1]].IsImperial;
			if (isFirstImperial != isLastImperial ? isLastImperial : ranks[line[^1]] < ranks[line[0]])
			{
				line.Reverse();
			}
			
			List<int>? path = FindLine(line, HIGHWAY_DETOUR);
			if (path == null)
			{
				continue;
			}
			drawer.Lay(path, RoadTier.Highway);
			
			// Two highways that join just before a town leave the last of them no longer one
			bool isKeptWhole = (isFirstImperial && isLastImperial) || !drawer.IsOfTier(path[^2], path[^1], RoadTier.Highway);
			if (!isKeptWhole && TileRandom.Unit(TileRandom.SeedFor(seed, BROKEN_PURPOSE), number) < options.BrokenHighwayShare)
			{
				BreakHighway(path, number);
			}
		}
	}
	
	/// <summary>How many of a tile's neighbours a road could go to.</summary>
	private int CountOpenSides(int tileId)
	{
		int open = 0;
		foreach (int neighbor in graph.NeighborsOf(tileId))
		{
			if (costs.Road[neighbor] > 0)
			{
				open++;
			}
		}
		return open;
	}
	
	/// <summary>The greatest towns that could run a railway, the greatest first.</summary>
	private List<int> PickStations()
	{
		int[] byRank = new int[towns.Count];
		for (int town = 0; town < towns.Count; town++)
		{
			byRank[ranks[town]] = town;
		}
		List<int> stations = new();
		foreach (int town in byRank)
		{
			if (stations.Count < towns.Count * GREAT_TOWNS && towns[town].CanHaveRail && costs.Rail[townTiles[town]] > 0 && CountOpenSides(townTiles[town]) >= FEWEST_STATION_SIDES)
			{
				stations.Add(town);
			}
		}
		return stations;
	}
	
	/// <summary>Plans and draws the railways, a network of their own between the greatest towns.</summary>
	private void DrawRails()
	{
		// Pick the towns
		costs.LeavePassesToRoads(graph);
		List<int> stations = PickStations();
		if (stations.Count < 2)
		{
			return;
		}
		int[] tiles = new int[stations.Count];
		float[] stationImportance = new float[stations.Count];
		bool[] isEnd = new bool[stations.Count];
		for (int station = 0; station < stations.Count; station++)
		{
			tiles[station] = townTiles[stations[station]];
			stationImportance[station] = importance[stations[station]];
			isEnd[station] = true;
		}
		
		// Plan the lines
		TownGraph network = TownGraph.FromTiles(graph, flood, tiles, costs.Rail);
		float median = network.MedianCost();
		float TreeLimit(int townsServed) => median * RAIL_TREE_LIMIT * (1f + RAIL_TREE_GROWTH * MathF.Log2(townsServed));
		network.Prune(RAIL_DETOUR_EXPONENT, TreeLimit, median * RAIL_EXTRA_LIMIT);
		network.SendTraffic(stationImportance, Spacing, RAIL_BUSY_DISCOUNT);
		bool MayJoin(int first, int second) => true;
		List<List<int>> lines = network.TakeLines(RoadTier.Rail, RulesFor(RoadTier.Rail, tiles), network.TotalLength() * RAIL_NETWORK_SHARE, isEnd, MayJoin);
		
		// Draw them, each whole or not at all
		// Every leg is laid by itself. Laid as one, a station up a side valley was cut off as a
		// detour, and left a bend no train could take where the line turned off to it.
		drawer.PrepareRails();
		foreach (List<int> line in lines)
		{
			List<List<int>> legs = new();
			for (int stop = 1; stop < line.Count && drawer.FindRail(tiles[line[stop - 1]], tiles[line[stop]]) is { } leg; stop++)
			{
				legs.Add(leg);
			}
			if (legs.Count < line.Count - 1)
			{
				continue;
			}
			foreach (List<int> leg in legs)
			{
				drawer.Lay(leg, RoadTier.Rail);
			}
		}
	}
	
	/// <summary>
	/// Joins up the neighbours that still have no way to each other, such as a town a highway went
	/// past without stopping. Most need no more than a few tiles to the road next to them.
	/// </summary>
	private void JoinLoose(TownGraph network)
	{
		foreach (TownLink link in network.Links)
		{
			if (!drawer.AreJoined(townTiles[link.First], townTiles[link.Second]) && FindRoadBetween(link.First, link.Second) is { } path)
			{
				RoadTier greatest = RoadTown.GreatestBetween(towns[link.First], towns[link.Second]);
				drawer.Lay(path, greatest < RoadTier.Stone ? greatest : RoadTier.Stone);
			}
		}
	}
	
	/// <summary>
	/// Picks the lines of every tier, the greatest first. Every town a line touches becomes a
	/// place for lesser ones to split off.
	/// </summary>
	private List<List<int>>[] PickLines(TownGraph network)
	{
		bool hasEmpire = false;
		foreach (RoadTown town in towns)
		{
			hasEmpire |= town.IsImperial;
		}
		float totalLength = network.TotalLength();
		bool[] isOnGreaterRoad = new bool[towns.Count];
		List<List<int>>[] linesByTier = new List<List<int>>[(int)RoadTier.Rail];
		for (RoadTier tier = RoadTier.Highway; tier > RoadTier.Path; tier--)
		{
			bool[] isEnd = new bool[towns.Count];
			for (int town = 0; town < towns.Count; town++)
			{
				isEnd[town] = isOnGreaterRoad[town] || tier switch
				{
					RoadTier.Highway => towns[town].IsImperial || ranks[town] < towns.Count * GREAT_TOWNS,
					RoadTier.Asphalt => ranks[town] < towns.Count * ASPHALT_TOWNS,
					_ => true,
				};
			}
			
			RoadTier planned = tier;
			bool MayJoin(int first, int second)
			{
				// The highways lead to the Empire, where there is one
				if (planned == RoadTier.Highway && hasEmpire && !towns[first].IsImperial && !towns[second].IsImperial)
				{
					return false;
				}
				return planned <= RoadTown.GreatestBetween(towns[first], towns[second]);
			}
			
			linesByTier[(int)tier] = network.TakeLines(tier, RulesFor(tier, townTiles), totalLength * NETWORK_SHARES[(int)tier] * (tier >= RoadTier.Asphalt ? options.GreatRoadDensity : 1f), isEnd, MayJoin);
			foreach (List<int> line in linesByTier[(int)tier])
			{
				foreach (int town in line)
				{
					isOnGreaterRoad[town] = true;
				}
			}
		}
		return linesByTier;
	}
	
	//// Public API
	
	/// <summary>The roads, ready to be put on the planet.</summary>
	public IReadOnlyList<PlannedRoad> Roads => drawer.Roads;
	
	/// <summary>The tiles where broken highways run out.</summary>
	public IReadOnlyList<int> Ruins => ruins;
	
	/// <summary>Gets ready to plan. The land is only asked for where a ruined city might have stood, and may be left out.</summary>
	public RoadPlanner(TileGraph graph, RoadCosts costs, LandSurvey? land, IReadOnlyList<RoadTown> towns, float tileWidth, int seed, RoadOptions options)
	{
		this.graph = graph;
		this.costs = costs;
		this.land = land;
		this.towns = towns;
		this.seed = seed;
		this.options = options;
		importance = new float[towns.Count];
		ranks = new int[towns.Count];
		townTiles = new int[towns.Count];
		for (int town = 0; town < towns.Count; town++)
		{
			townTiles[town] = towns[town].TileId;
		}
		costToTown = new int[graph.TileCount];
		
		Spacing = TileMath.SpacingOf(costs.OpenCount, towns.Count);
		MeasureLines(tileWidth);
		RankTowns();
		flood = new TileFlood(graph);
		drawer = new RoadDrawer(graph, costs, flood, townTiles, shortestLines, Mathf.Lerp(ROAD_REUSE, DENSE_ROAD_REUSE, options.Density - 1f));
	}
	
	/// <summary>Plans everything, once. With fewer than two towns there is nothing to join, and nothing to do when no roads are wanted.</summary>
	public void Plan()
	{
		// Sanity check
		if (towns.Count < 2 || options.Density <= 0f)
		{
			return;
		}
		
		// Join up the towns on the small graph
		// The spread over the land that finds the links also says how far every tile is from a
		// town, which is gone once the next search starts.
		TownGraph network = TownGraph.FromTiles(graph, flood, townTiles, costs.Road);
		for (int tileId = 0; tileId < costToTown.Length; tileId++)
		{
			costToTown[tileId] = flood.CostTo(tileId);
		}
		float median = network.MedianCost();
		float treeLimit = RoadTreeLimitAt(options.Density);
		float TreeLimit(int townsServed) => median * treeLimit * (1f + ROAD_TREE_GROWTH * MathF.Log2(townsServed));
		network.Prune(Mathf.Lerp(ROAD_DETOUR_EXPONENT, DENSE_DETOUR_EXPONENT, options.Density - 1f), TreeLimit, median * treeLimit);
		network.SendTraffic(importance, Spacing, ROAD_BUSY_DISCOUNT);
		List<List<int>>[] linesByTier = PickLines(network);
		
		// Draw them from the greatest down, so what is lesser gives way
		// The railways come right after the highways, as they bend less than any road.
		DrawHighways(linesByTier[(int)RoadTier.Highway]);
		if (options.HasRailways)
		{
			DrawRails();
		}
		for (RoadTier tier = RoadTier.Asphalt; tier > RoadTier.Path; tier--)
		{
			foreach (List<int> line in linesByTier[(int)tier])
			{
				if (FindLine(line, tier == RoadTier.Asphalt ? ASPHALT_DETOUR : float.MaxValue) is { } path)
				{
					drawer.Lay(path, tier);
				}
			}
		}
		
		// What nobody took are the paths
		foreach (TownLink link in network.Links)
		{
			if (link.Tier == null && FindRoadBetween(link.First, link.Second) is { } path)
			{
				drawer.Lay(path, RoadTier.Path);
			}
		}
		JoinLoose(network);
	}
}
