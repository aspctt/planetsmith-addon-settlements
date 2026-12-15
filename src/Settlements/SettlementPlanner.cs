// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RimWorld.Planet;
using UnityEngine;
using PlanetsmithSettlements.Land;
using PlanetsmithSettlements.Tiles;

namespace PlanetsmithSettlements.Settlements;

/// <summary>
/// Decides which tiles a faction's next town may take.
///
/// The reason to settle comes first, drawn from the faction's recipe, and the place second,
/// among the tiles that offer it. One weighted score over everything did not work: rivers cover a few
/// percent of the land, so plain ground won by sheer numbers.
///
/// Factions gather around a home region, but only loosely. RimWorld plays on trade, visits and
/// raids between neighbours, and tight regions left four starts in five without some
/// faction in reach. So the pull fades out rather than ending, and every third town keeps away from
/// its own kind.
/// </summary>
public sealed class SettlementPlanner
{
	//// Types
	
	/// <summary>A tile and where it comes in a weighted draw, lowest first.</summary>
	private readonly record struct Draw(float Order, int TileId) : IComparable<Draw>
	{
		public int CompareTo(Draw other)
		{
			int byOrder = Order.CompareTo(other.Order);
			return byOrder != 0 ? byOrder : TileId.CompareTo(other.TileId);
		}
	}
	
	//// Constants
	
	// What each use of the random numbers is for.
	private const int HOME_SAMPLE_PURPOSE = 11;
	private const int HOME_LUCK_PURPOSE = 12;
	private const int CANDIDATE_PURPOSE = 13;
	
	// How much swampy ground and desert leave of everything else a tile offers, with as much harsh
	// land settled as usual.
	private const float LEFT_IN_SWAMP = 0.2f;
	private const float LEFT_IN_DESERT = 0.3f;
	
	// How much polluted and cold land takes away from everything else a tile offers with no harsh
	// land settled at all. As usual and above, it takes away nothing.
	private const float MOST_HARSH_AVERSION = 0.9f;
	
	// How much of the home region's pull reaches the far end of the planet when factions gather as
	// closely as they can. Halfway there it is a sixth.
	private const float LEAST_PULL = 1f / 36f;
	
	// How wide the pull is, next to the region the faction's share of the land would fill.
	private const float HOME_WIDTH = 1.15f;
	
	// Every third town keeps about its faction's mean spacing from all its others, down to every
	// twelfth when factions gather as closely as they can.
	private const int AWAY_EVERY = 3;
	private const int AWAY_EVERY_GATHERED = 12;
	private const float AWAY_SPACING = 1.1f;
	
	// How close towns may stand, as parts of the mean spacing of all towns: to their own faction's
	// and to others'. Where nothing is left, a third of that has to do.
	private const float OWN_DISTANCE = 0.3f;
	private const float OTHER_DISTANCE = 0.42f;
	private const float CRAMPED_FACTOR = 1f / 3f;
	private const int SHORTEST_DISTANCE = 2;
	
	// Tiles kept per faction and kind of land, a fixed number and some for every town expected.
	private const int CANDIDATES = 600;
	private const int CANDIDATES_PER_TOWN = 60;
	
	// How many tiles the game draws for one town before it gives up (TileFinder.
	// RandomSettlementTileFor).
	private const int DRAWS_PER_TOWN = 500 * 100;
	
	// How much land is looked at to find a home, and how many places are tried.
	private const int HOME_SAMPLES = 6000;
	private const int HOME_TRIES = 1200;
	
	// Homes keep apart by this much of their own radius, to leave every faction a region.
	private const float HOME_DISTANCE = 1.6f;
	
	// Scarce land counts for more when looking for a home, or a faction would move to wherever
	// there is most of everything else it would take. Land scarcer than this counts no further,
	// so a single stray swamp does not decide where a whole people lives.
	private const float SMALLEST_MEAN_VALUE = 0.005f;
	
	// Tiles wanted less than this are left out of the draw.
	private const float SMALLEST_WEIGHT = 1e-9f;
	
	// Tiles handed to a thread at a time.
	private const int TILES_PER_RANGE = 4096;
	
	//// References and State
	
	private readonly TileGraph graph;
	private readonly LandSurvey land;
	private readonly int seed;
	private readonly float expectedTowns;
	private readonly float pullEverywhere;
	private readonly int awayEvery;
	private readonly float swampAversion;
	private readonly float desertAversion;
	private readonly float harshAversion;
	private readonly List<int> homeSample = new();
	private readonly List<FactionPlan> plans = new();
	
	// How far the nearest town is from every tile and whose it is, as far as it matters.
	private readonly byte[] townDistance;
	private readonly FactionPlan?[] townOwner;
	private readonly Queue<int> unvisited = new();
	private readonly Dictionary<int, int> steps = new();
	
	/// <summary>How far one town would be from the next if they were spread evenly over all land, in tiles.</summary>
	public readonly float Spacing;
	
	//// Private Functions
	
	/// <summary>How much a faction wants a tile for one reason, apart from where its home is.</summary>
	private float WantOf(FactionRecipe recipe, LandKind kind, int tileId, Predicate<int>? mayTake)
	{
		float value = land.ValueOf(kind, tileId);
		if (value <= 0f || (mayTake != null && !mayTake(tileId)))
		{
			return 0f;
		}
		
		// A little is left for people out of their comfort, or a cold planet would have nobody on it
		float comfort = 0.03f + 0.97f * recipe.ComfortAt(land.Temperature[tileId]);
		
		// Nobody but those after swamps and deserts wants to live in one, even on a fine river
		float ground = 1f;
		if (kind != LandKind.Swamp)
		{
			ground -= swampAversion * land.Wetness[tileId] * (1f - recipe.Shares[(int)LandKind.Swamp]);
		}
		if (kind != LandKind.Desert && land.IsDesert[tileId])
		{
			ground *= 1f - desertAversion * (1f - recipe.Shares[(int)LandKind.Desert]);
		}
		
		// With less harsh land than usual, cold and polluted land goes the same way
		if (harshAversion > 0f && kind != LandKind.Pollution)
		{
			ground *= 1f - harshAversion * land.ValueOf(LandKind.Pollution, tileId) * (1f - recipe.Shares[(int)LandKind.Pollution]);
		}
		if (harshAversion > 0f && kind != LandKind.Cold)
		{
			ground *= 1f - harshAversion * land.ValueOf(LandKind.Cold, tileId) * (1f - recipe.Shares[(int)LandKind.Cold]);
		}
		
		// Steep ground is only for those after it
		float flatness = kind is LandKind.Mountains or LandKind.Stronghold ? 1f : land.Hills[tileId] switch { Hilliness.Flat => 1f, Hilliness.SmallHills => 0.9f, Hilliness.LargeHills => 0.55f, _ => 0.15f };
		return value * comfort * ground * flatness;
	}
	
	/// <summary>
	/// Finds the place whose surroundings hold the most of what a faction wants, away from the
	/// homes already taken.
	/// </summary>
	private int FindHome(FactionRecipe recipe, Predicate<int>? mayTake, float radiusInTiles, int salt)
	{
		// Value the sampled land
		float[] value = new float[homeSample.Count];
		for (int kind = 0; kind < LandSurvey.KIND_COUNT; kind++)
		{
			// Land that is only anywhere says nothing about a home, unless the faction wants nothing else.
			// That happens to people made for harsh land when none of it is to be settled.
			if (recipe.Shares[kind] <= 0f || ((LandKind)kind == LandKind.Anywhere && recipe.Shares[kind] < 1f))
			{
				continue;
			}
			float total = 0f;
			foreach (int tileId in homeSample)
			{
				total += WantOf(recipe, (LandKind)kind, tileId, mayTake);
			}
			
			// Measured against how much there is, so a rare swamp weighs as much as a common plain
			float mean = Math.Max(total / homeSample.Count, SMALLEST_MEAN_VALUE);
			float weight = recipe.Shares[kind] / mean;
			for (int sample = 0; sample < value.Length; sample++)
			{
				value[sample] += weight * WantOf(recipe, (LandKind)kind, homeSample[sample], mayTake);
			}
		}
		
		// Sum it up around every place tried
		float reach = MathF.Cos(Math.Min(MathF.PI, radiusInTiles * graph.TileAngle));
		float[] sums = new float[Math.Min(HOME_TRIES, homeSample.Count)];
		int luckSeed = TileRandom.SeedFor(seed, HOME_LUCK_PURPOSE + salt);
		void SumAround(int place)
		{
			Vector3 center = graph.CenterOf(homeSample[place]);
			float sum = 0f;
			for (int sample = 0; sample < value.Length; sample++)
			{
				if (Vector3.Dot(center, graph.CenterOf(homeSample[sample])) > reach)
				{
					sum += value[sample];
				}
			}
			
			// Some luck, so a planet's one best spot does not go to the same faction every time
			sums[place] = sum * (0.7f + 0.6f * TileRandom.Unit(luckSeed, place));
		}
		Parallel.For(0, sums.Length, SumAround);
		
		// Take the best that is not somebody else's
		int best = 0;
		float bestSum = -1f;
		for (int place = 0; place < sums.Length; place++)
		{
			float sum = sums[place];
			foreach (FactionPlan other in plans)
			{
				float distance = graph.DistanceInTiles(other.Home, homeSample[place]) / (radiusInTiles * HOME_DISTANCE);
				if (distance < 1f)
				{
					sum *= distance * distance;
				}
			}
			if (sum > bestSum)
			{
				best = place;
				bestSum = sum;
			}
		}
		return homeSample[best];
	}
	
	/// <summary>
	/// Draws the tiles a faction would take for every reason it has, the most wanted first. A
	/// weighted draw rather than the best outright, so a seed's one perfect valley is not the
	/// only place anybody ever thinks of.
	/// </summary>
	private int[][] DrawCandidates(FactionRecipe recipe, Predicate<int>? mayTake, int home, float radiusInTiles, int keep, int salt)
	{
		// Draw on every core, a range of tiles at a time
		// Each tile's place in the draw comes from its own random number, so the ranges can be
		// done in any order.
		int ranges = (graph.TileCount + TILES_PER_RANGE - 1) / TILES_PER_RANGE;
		List<Draw>[,] drawn = new List<Draw>[ranges, LandSurvey.KIND_COUNT];
		Vector3 homeCenter = graph.CenterOf(home);
		float pullAngle = radiusInTiles * graph.TileAngle;
		int[] kindSeeds = new int[LandSurvey.KIND_COUNT];
		for (int kind = 0; kind < kindSeeds.Length; kind++)
		{
			kindSeeds[kind] = TileRandom.SeedFor(seed, CANDIDATE_PURPOSE + 100 * (salt * LandSurvey.KIND_COUNT + kind + 1));
		}
		void DrawRange(int range)
		{
			for (int kind = 0; kind < LandSurvey.KIND_COUNT; kind++)
			{
				drawn[range, kind] = new List<Draw>();
			}
			for (int tileId = range * TILES_PER_RANGE; tileId < Math.Min(graph.TileCount, (range + 1) * TILES_PER_RANGE); tileId++)
			{
				if (land.Appeal[tileId] <= 0f)
				{
					continue;
				}
				float away = MathF.Acos(Math.Clamp(Vector3.Dot(homeCenter, graph.CenterOf(tileId)), -1f, 1f)) / pullAngle;
				float pull = pullEverywhere + (1f - pullEverywhere) * MathF.Exp(-away * away);
				for (int kind = 0; kind < LandSurvey.KIND_COUNT; kind++)
				{
					if (recipe.Shares[kind] <= 0f)
					{
						continue;
					}
					
					// Squared, so a faction picks the best of what it wants more pointedly. Without
					// that, twice as good is only taken twice as often, and the best valleys stay
					// half empty.
					float want = WantOf(recipe, (LandKind)kind, tileId, mayTake);
					float weight = want * want * pull;
					if (weight > SMALLEST_WEIGHT)
					{
						drawn[range, kind].Add(new Draw(-MathF.Log(TileRandom.Unit(kindSeeds[kind], tileId)) / weight, tileId));
					}
				}
			}
		}
		Parallel.For(0, ranges, DrawRange);
		
		// Bring the ranges together, each kind on a core of its own
		// Sorting them is most of the work in planning the settlements of a whole planet.
		int[][] candidates = new int[LandSurvey.KIND_COUNT][];
		void MergeKind(int kind)
		{
			List<Draw> all = new();
			for (int range = 0; range < ranges; range++)
			{
				all.AddRange(drawn[range, kind]);
			}
			all.Sort();
			candidates[kind] = new int[Math.Min(keep, all.Count)];
			for (int index = 0; index < candidates[kind].Length; index++)
			{
				candidates[kind][index] = all[index].TileId;
			}
		}
		Parallel.For(0, LandSurvey.KIND_COUNT, MergeKind);
		return candidates;
	}
	
	/// <summary>How far a faction's town on a tile has to be from the nearest one, less with a smaller factor.</summary>
	private int DistanceKept(int tileId, FactionPlan plan, float factor)
	{
		return Math.Max(SHORTEST_DISTANCE, (int)(Spacing * (townOwner[tileId] == plan ? OWN_DISTANCE : OTHER_DISTANCE) * factor));
	}
	
	//// Public API
	
	public SettlementPlanner(TileGraph graph, LandSurvey land, int seed, float expectedTowns, SettlementOptions options)
	{
		this.graph = graph;
		this.land = land;
		this.seed = seed;
		this.expectedTowns = Math.Max(1f, expectedTowns);
		townDistance = new byte[graph.TileCount];
		Array.Fill(townDistance, byte.MaxValue);
		townOwner = new FactionPlan?[graph.TileCount];
		
		Spacing = TileMath.SpacingOf(land.HabitableCount, expectedTowns);
		pullEverywhere = MathF.Pow(LEAST_PULL, options.Gathering);
		awayEvery = (int)MathF.Round(Mathf.Lerp(AWAY_EVERY, AWAY_EVERY_GATHERED, options.Gathering * 2f - 1f));
		swampAversion = 1f - Math.Min(1f, LEFT_IN_SWAMP * options.HarshLand);
		desertAversion = 1f - Math.Min(1f, LEFT_IN_DESERT * options.HarshLand);
		harshAversion = MOST_HARSH_AVERSION * Math.Max(0f, 1f - options.HarshLand);
		
		// Pick the land every faction looks at for a home
		int sampleSeed = TileRandom.SeedFor(seed, HOME_SAMPLE_PURPOSE);
		for (int draw = 0; draw < graph.TileCount * 4 && homeSample.Count < HOME_SAMPLES; draw++)
		{
			int tileId = (int)(TileRandom.Unit(sampleSeed, draw) * graph.TileCount);
			if (land.Appeal[tileId] > 0f)
			{
				homeSample.Add(tileId);
			}
		}
	}
	
	/// <summary>
	/// How many of the tiles the game draws for one town it will ask about, which are the ones
	/// people can live on.
	/// </summary>
	public int ExpectedQuestions => (int)((long)DRAWS_PER_TOWN * land.HabitableCount / graph.TileCount);
	
	/// <summary>Whether there is any land to settle at all. Without it nothing here can be asked.</summary>
	public bool HasLand => homeSample.Count > 0;
	
	/// <summary>
	/// Gives a faction its home and the tiles it would take. The share is how many of all towns it
	/// is expected to get, and the test keeps it off tiles another mod would turn down.
	/// </summary>
	public FactionPlan AddFaction(FactionRecipe recipe, float share, Predicate<int>? mayTake)
	{
		float towns = Math.Max(1f, expectedTowns * share);
		float homeRadius = MathF.Sqrt(land.HabitableCount * Math.Max(share, 1f / expectedTowns) / MathF.PI);
		int salt = plans.Count;
		int home = FindHome(recipe, mayTake, homeRadius, salt);
		int keep = CANDIDATES + (int)(CANDIDATES_PER_TOWN * towns);
		int[][] candidates = DrawCandidates(recipe, mayTake, home, homeRadius * recipe.HomeWidth * HOME_WIDTH, keep, salt);
		FactionPlan plan = new(recipe, home, candidates, TileMath.SpacingOf(land.HabitableCount, towns));
		plans.Add(plan);
		return plan;
	}
	
	/// <summary>Notes a town on the map, so later ones keep their distance. Towns nobody planned have no owner.</summary>
	public void NoteTown(int tileId, FactionPlan? owner)
	{
		int reach = Math.Max(SHORTEST_DISTANCE, (int)(Spacing * OTHER_DISTANCE));
		unvisited.Clear();
		steps.Clear();
		unvisited.Enqueue(tileId);
		steps[tileId] = 0;
		while (unvisited.Count > 0)
		{
			int current = unvisited.Dequeue();
			int distance = steps[current];
			if (distance < townDistance[current])
			{
				townDistance[current] = (byte)distance;
				townOwner[current] = owner;
			}
			if (distance == reach)
			{
				continue;
			}
			foreach (int neighbor in graph.NeighborsOf(current))
			{
				if (steps.TryAdd(neighbor, distance + 1))
				{
					unvisited.Enqueue(neighbor);
				}
			}
		}
	}
	
	/// <summary>Whether a tile is as far from every town as the faction would like.</summary>
	public bool HasRoom(int tileId, FactionPlan plan) => townDistance[tileId] >= DistanceKept(tileId, plan, 1f);
	
	/// <summary>Whether a tile is far enough from every town to put up with when nothing better is left.</summary>
	public bool HasCrampedRoom(int tileId, FactionPlan plan) => townDistance[tileId] >= DistanceKept(tileId, plan, CRAMPED_FACTOR);
	
	/// <summary>Whether the faction's next town is one that goes out on its own.</summary>
	public bool IsNextAway(FactionPlan plan)
	{
		return plan.Towns.Count % awayEvery == awayEvery - 1;
	}
	
	/// <summary>Whether a tile is on its own, far from all of the faction's towns.</summary>
	public bool IsAway(int tileId, FactionPlan plan)
	{
		// Compared as cosines, since this is asked about thousands of tiles for every town
		Vector3 center = graph.CenterOf(tileId);
		float tooClose = MathF.Cos(Math.Min(MathF.PI, plan.OwnSpacing * AWAY_SPACING * graph.TileAngle));
		foreach (int town in plan.Towns)
		{
			if (Vector3.Dot(graph.CenterOf(town), center) > tooClose)
			{
				return false;
			}
		}
		return true;
	}
}
