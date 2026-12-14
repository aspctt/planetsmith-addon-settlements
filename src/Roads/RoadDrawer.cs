// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using UnityEngine;
using PlanetsmithSettlements.Tiles;

namespace PlanetsmithSettlements.Roads;

/// <summary>
/// Draws roads from tile to tile and remembers what is where. The game keeps one road for every
/// pair of neighbouring tiles, so a road and a railway can cross on a tile but never share the
/// way between two, and this is what keeps them apart.
///
/// A step along a road that is already there costs a fraction of a new one. Roads join each
/// other early and part late because of it, instead of running side by side.
/// </summary>
public sealed class RoadDrawer
{
	//// Constants
	
	// What a step along an existing railway costs next to building it.
	private const float RAIL_REUSE_FACTOR = 0.3f;
	
	// What it adds to touch a tile that already has a road without being on it, which keeps new
	// roads from brushing past old ones. Crossing a road is worth a longer way round to a railway.
	private const int BESIDE_ROAD_COST = 10;
	private const int CROSSING_COST = 120;
	
	// Trains bend gently: a turn of one side of the tile costs a little, a sharper one is out.
	private const int TURN_COST = 15;
	private const int SHARPEST_TURN = 2;
	
	// What it adds for a railway to run next to a road it does not cross.
	private const int RAIL_NEAR_ROAD_COST = 25;
	
	// The least a railway is taken to cost for every tile still to go, next to a plain one. The
	// search heads for its goal by that instead of spreading out in all directions. A higher
	// one would be quicker and start to miss cheaper ways round.
	private const float LEAST_RAIL_FACTOR = 0.6f;
	
	// A tile of the game's planet never has more neighbours than this.
	private const int MOST_NEIGHBORS = 6;
	
	private const int NO_STATE = -1;
	
	//// References and State
	
	private readonly TileGraph graph;
	private readonly RoadCosts costs;
	private readonly TileFlood flood;
	private readonly bool[] isTown;
	
	// The road on the way to each neighbour, one above its tier so that 0 is none.
	private readonly byte[] roadByEntry;
	private readonly byte[] linksAt;
	
	// Which tiles can get to each other by road. Railways do not count.
	private readonly TileGroups roadGroups;
	private readonly List<PlannedRoad> roads = new();
	
	// The shortest each tier may be. A piece that comes out shorter goes down until it fits.
	private readonly float[] shortestByTier;
	
	// What a step along an existing road costs next to building it.
	private readonly float reuseFactor;
	
	// The search for railways keeps a state for every tile and the neighbour it was entered
	// from. Made when first needed, since most planets have none.
	private int[]? railCosts;
	private int[]? railParents;
	private bool[]? isNearRoad;
	private readonly List<int> railTouched = new();
	private readonly TileHeap railHeap = new();
	private Vector3 railGoalCenter;
	
	//// Private Functions
	
	private static bool IsRail(int road) => road - 1 == (int)RoadTier.Rail;
	
	private static int MeanPrice(int[] prices, int tileId, int neighbor)
	{
		return (prices[tileId] + prices[neighbor]) / 2;
	}
	
	private void Paint(int first, int second, RoadTier tier)
	{
		byte road = (byte)((int)tier + 1);
		roadByEntry[graph.FindEntry(first, second)] = road;
		roadByEntry[graph.FindEntry(second, first)] = road;
		linksAt[first]++;
		linksAt[second]++;
		roads.Add(new PlannedRoad(first, second, tier));
		if (tier != RoadTier.Rail)
		{
			roadGroups.Join(first, second);
		}
	}
	
	/// <summary>Cuts out the loops of a path that comes back to a tile it has been on.</summary>
	private static List<int> CutLoops(List<int> path)
	{
		Dictionary<int, int> placeOf = new();
		List<int> straight = new();
		foreach (int tileId in path)
		{
			if (placeOf.TryGetValue(tileId, out int place))
			{
				for (int index = straight.Count - 1; index > place; index--)
				{
					placeOf.Remove(straight[index]);
					straight.RemoveAt(index);
				}
				continue;
			}
			placeOf[tileId] = straight.Count;
			straight.Add(tileId);
		}
		return straight;
	}
	
	/// <summary>The place of a tile among another's neighbours.</summary>
	private int SideOf(int tileId, int neighbor)
	{
		return graph.FindEntry(tileId, neighbor) - graph.FirstEntry(tileId);
	}
	
	/// <summary>What a step of railway costs, less than 0 where there is no way.</summary>
	private int RailStepCost(int tileId, int neighbor, int entry)
	{
		int road = roadByEntry[entry];
		if (costs.Rail[neighbor] <= 0 || (road > 0 && !IsRail(road)))
		{
			return -1;
		}
		int cost = MeanPrice(costs.Rail, tileId, neighbor);
		if (road > 0)
		{
			return (int)(cost * RAIL_REUSE_FACTOR);
		}
		if (linksAt[neighbor] > 0 && !isTown[neighbor])
		{
			cost += CROSSING_COST;
		}
		return isNearRoad![neighbor] ? cost + RAIL_NEAR_ROAD_COST : cost;
	}
	
	/// <summary>The least it can still cost to get from a tile to where the railway is going.</summary>
	private int LeastRailCost(int tileId)
	{
		// The straight line through the planet, which is never longer than the way over it
		return (int)((graph.CenterOf(tileId) - railGoalCenter).magnitude / graph.TileAngle * RoadCosts.PLAIN_COST * LEAST_RAIL_FACTOR);
	}
	
	private void ReachByRail(int state, int cost, int parent)
	{
		if (railCosts![state] == TileFlood.UNREACHED)
		{
			railTouched.Add(state);
		}
		railCosts[state] = cost;
		railParents![state] = parent;
		railHeap.Push(cost + LeastRailCost(state / MOST_NEIGHBORS), state);
	}
	
	/// <summary>Takes a railway one step on from a tile to every neighbour it can bend to.</summary>
	private void GoOnByRail(int state, int cost)
	{
		int tileId = state / MOST_NEIGHBORS;
		int back = state % MOST_NEIGHBORS;
		int firstEntry = graph.FirstEntry(tileId);
		int sides = graph.EndEntry(tileId) - firstEntry;
		for (int side = 0; side < sides; side++)
		{
			// Half of the way round is straight on. Counted in half sides, as a tile with five
			// has no side right across.
			int turn = Math.Abs((side - back + sides) % sides * 2 - sides);
			if (side == back || turn > SHARPEST_TURN)
			{
				continue;
			}
			int neighbor = graph.NeighborAt(firstEntry + side);
			int step = RailStepCost(tileId, neighbor, firstEntry + side);
			if (step < 0)
			{
				continue;
			}
			int next = neighbor * MOST_NEIGHBORS + SideOf(neighbor, tileId);
			int onward = cost + step + (turn > 0 ? TURN_COST : 0);
			if (onward < railCosts![next])
			{
				ReachByRail(next, onward, state);
			}
		}
	}
	
	//// Public API
	
	public RoadDrawer(TileGraph graph, RoadCosts costs, TileFlood flood, IReadOnlyList<int> towns, float[] shortestByTier, float reuseFactor)
	{
		this.graph = graph;
		this.costs = costs;
		this.flood = flood;
		this.shortestByTier = shortestByTier;
		this.reuseFactor = reuseFactor;
		roadByEntry = new byte[graph.EntryCount];
		linksAt = new byte[graph.TileCount];
		roadGroups = new TileGroups(graph.TileCount);
		isTown = new bool[graph.TileCount];
		foreach (int tileId in towns)
		{
			isTown[tileId] = true;
		}
	}
	
	public IReadOnlyList<PlannedRoad> Roads => roads;
	
	/// <summary>Whether there is a way by road from one tile to another.</summary>
	public bool AreJoined(int first, int second) => roadGroups.AreJoined(first, second);
	
	/// <summary>Whether the way from a tile to its neighbour is a road of one tier.</summary>
	public bool IsOfTier(int tileId, int neighbor, RoadTier tier) => roadByEntry[graph.FindEntry(tileId, neighbor)] == (int)tier + 1;
	
	/// <summary>The tiles of the cheapest road from one tile to the first the test accepts, or null without any.</summary>
	public List<int>? FindRoad(int start, TileFlood.StopTest isGoal)
	{
		int StepCost(int tileId, int neighbor, int entry)
		{
			int road = roadByEntry[entry];
			if (costs.Road[neighbor] <= 0 || IsRail(road))
			{
				return -1;
			}
			int cost = MeanPrice(costs.Road, tileId, neighbor);
			if (road > 0)
			{
				return (int)(cost * reuseFactor);
			}
			return linksAt[neighbor] > 0 && !isTown[neighbor] ? cost + BESIDE_ROAD_COST : cost;
		}
		
		int goal = flood.Search(start, StepCost, isGoal);
		return goal < 0 ? null : flood.PathTo(goal);
	}
	
	/// <summary>The same over ground that has no road at all, for one that is to strike out on its own.</summary>
	public List<int>? FindNewRoad(int start, TileFlood.StopTest isGoal)
	{
		int StepCost(int tileId, int neighbor, int entry)
		{
			return costs.Road[neighbor] <= 0 || linksAt[neighbor] > 0 ? -1 : MeanPrice(costs.Road, tileId, neighbor);
		}
		
		int goal = flood.Search(start, StepCost, isGoal);
		return goal < 0 ? null : flood.PathTo(goal);
	}
	
	/// <summary>What a path costs to build from nothing.</summary>
	public int PriceOf(List<int> path)
	{
		int price = 0;
		for (int index = 1; index < path.Count; index++)
		{
			price += MeanPrice(costs.Road, path[index - 1], path[index]);
		}
		return price;
	}
	
	/// <summary>Looks at where the roads are, for railways to keep clear of. Call it once the roads they have to mind are drawn.</summary>
	public void PrepareRails()
	{
		railCosts = new int[graph.TileCount * MOST_NEIGHBORS];
		Array.Fill(railCosts, TileFlood.UNREACHED);
		railParents = new int[graph.TileCount * MOST_NEIGHBORS];
		isNearRoad = new bool[graph.TileCount];
		foreach (PlannedRoad road in roads)
		{
			foreach (int neighbor in graph.NeighborsOf(road.First))
			{
				isNearRoad[neighbor] = true;
			}
			foreach (int neighbor in graph.NeighborsOf(road.Second))
			{
				isNearRoad[neighbor] = true;
			}
		}
	}
	
	/// <summary>The tiles of the cheapest railway between two tiles that bends no sharper than trains can, or null without one.</summary>
	public List<int>? FindRail(int start, int goal)
	{
		// Sanity check
		if (railCosts == null || railParents == null)
		{
			throw new InvalidOperationException("The roads have to be read before any railway is laid.");
		}
		
		// Clear what the search before touched
		foreach (int state in railTouched)
		{
			railCosts[state] = TileFlood.UNREACHED;
		}
		railTouched.Clear();
		railHeap.Clear();
		railGoalCenter = graph.CenterOf(goal);
		
		// Leave in every direction
		for (int entry = graph.FirstEntry(start); entry < graph.EndEntry(start); entry++)
		{
			int neighbor = graph.NeighborAt(entry);
			int step = RailStepCost(start, neighbor, entry);
			if (step >= 0)
			{
				ReachByRail(neighbor * MOST_NEIGHBORS + SideOf(neighbor, start), step, NO_STATE);
			}
		}
		
		// Go on from each tile by the way it was entered
		int end = NO_STATE;
		while (railHeap.Count > 0 && end == NO_STATE)
		{
			int state = railHeap.Pop(out int priority);
			int cost = railCosts[state];
			if (priority > cost + LeastRailCost(state / MOST_NEIGHBORS))
			{
				continue;
			}
			if (state / MOST_NEIGHBORS == goal)
			{
				end = state;
			}
			else
			{
				GoOnByRail(state, cost);
			}
		}
		if (end == NO_STATE)
		{
			return null;
		}
		
		// Read the way back
		List<int> path = new();
		for (int state = end; state != NO_STATE; state = railParents[state])
		{
			path.Add(state / MOST_NEIGHBORS);
		}
		path.Add(start);
		path.Reverse();
		return path;
	}
	
	/// <summary>
	/// Lays a road along a path, leaving alone what is there already. Every stretch between
	/// existing roads is a road of its own, and goes down to the tier its length earns.
	/// Railways stay railways, since nothing else will take a train.
	/// </summary>
	public void Lay(List<int> path, RoadTier tier)
	{
		List<int> straight = CutLoops(path);
		int start = 0;
		while (start < straight.Count - 1)
		{
			// Skip what has a road already
			if (roadByEntry[graph.FindEntry(straight[start], straight[start + 1])] > 0)
			{
				start++;
				continue;
			}
			
			// Find where the new stretch ends and what it is worth
			int end = start;
			while (end < straight.Count - 1 && roadByEntry[graph.FindEntry(straight[end], straight[end + 1])] == 0)
			{
				end++;
			}
			RoadTier earned = tier;
			while (earned != RoadTier.Rail && earned > RoadTier.Path && end - start < shortestByTier[(int)earned])
			{
				earned--;
			}
			for (int index = start; index < end; index++)
			{
				Paint(straight[index], straight[index + 1], earned);
			}
			start = end;
		}
	}
	
	/// <summary>Carries an existing road on over new ground in its own tier, however short the new part is.</summary>
	public void Extend(List<int> path, RoadTier tier)
	{
		for (int index = 1; index < path.Count; index++)
		{
			if (roadByEntry[graph.FindEntry(path[index - 1], path[index])] == 0)
			{
				Paint(path[index - 1], path[index], tier);
			}
		}
	}
}
