// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;

namespace PlanetsmithSettlements.Tiles;

/// <summary>
/// Finds the cheapest way from one or more tiles to all others, Dijkstra's way. Can be run again
/// and again, and only clears what the run before touched, so a short search on a whole planet
/// costs no more than the ground it covers.
/// </summary>
public sealed class TileFlood
{
	//// Types
	
	/// <summary>What the step from a tile to its neighbour costs, or less than 0 where there is no way.</summary>
	public delegate int StepCost(int tileId, int neighbor, int entry);
	
	/// <summary>Whether the search is done once it has settled a tile at a cost.</summary>
	public delegate bool StopTest(int tileId, int cost);
	
	//// Constants
	
	public const int UNREACHED = int.MaxValue;
	
	//// References and State
	
	private readonly TileGraph graph;
	private readonly TileHeap heap = new();
	private readonly int[] costs;
	private readonly int[] parents;
	private readonly int[] sources;
	private readonly bool[] isSettled;
	private readonly int[] touched;
	private int touchedCount;
	
	//// Private Functions
	
	private void Reach(int tileId, int cost, int parent, int source)
	{
		if (costs[tileId] == UNREACHED)
		{
			touched[touchedCount++] = tileId;
		}
		costs[tileId] = cost;
		parents[tileId] = parent;
		sources[tileId] = source;
		heap.Push(cost, tileId);
	}
	
	private void Start(IReadOnlyList<int> starts)
	{
		for (int index = 0; index < touchedCount; index++)
		{
			costs[touched[index]] = UNREACHED;
			isSettled[touched[index]] = false;
		}
		touchedCount = 0;
		heap.Clear();
		for (int source = 0; source < starts.Count; source++)
		{
			if (costs[starts[source]] == UNREACHED)
			{
				Reach(starts[source], 0, starts[source], source);
			}
		}
	}
	
	//// Public API
	
	public TileFlood(TileGraph graph)
	{
		this.graph = graph;
		costs = new int[graph.TileCount];
		Array.Fill(costs, UNREACHED);
		parents = new int[graph.TileCount];
		sources = new int[graph.TileCount];
		isSettled = new bool[graph.TileCount];
		touched = new int[graph.TileCount];
	}
	
	/// <summary>What it cost to get to a tile, or UNREACHED.</summary>
	public int CostTo(int tileId) => costs[tileId];
	
	/// <summary>Which of the starts a tile was reached from, by its place in the list.</summary>
	public int SourceOf(int tileId) => sources[tileId];
	
	/// <summary>Spreads out from all the starts at once over tiles with a price each, 0 for closed ones. A step costs the mean of its two tiles.</summary>
	public void SpreadOver(IReadOnlyList<int> starts, int[] prices)
	{
		Start(starts);
		while (heap.Count > 0)
		{
			int tileId = heap.Pop(out int cost);
			if (isSettled[tileId])
			{
				continue;
			}
			isSettled[tileId] = true;
			for (int entry = graph.FirstEntry(tileId); entry < graph.EndEntry(tileId); entry++)
			{
				int neighbor = graph.NeighborAt(entry);
				if (prices[neighbor] <= 0 || isSettled[neighbor])
				{
					continue;
				}
				int onward = cost + (prices[tileId] + prices[neighbor]) / 2;
				if (onward < costs[neighbor])
				{
					Reach(neighbor, onward, tileId, sources[tileId]);
				}
			}
		}
	}
	
	/// <summary>Searches outward from one tile until the test says it is done. Returns the tile it stopped at, or -1 when it ran out of ground.</summary>
	public int Search(int start, StepCost stepCost, StopTest isDone)
	{
		Start(new[] { start });
		while (heap.Count > 0)
		{
			int tileId = heap.Pop(out int cost);
			if (isSettled[tileId])
			{
				continue;
			}
			isSettled[tileId] = true;
			if (isDone(tileId, cost))
			{
				return tileId;
			}
			for (int entry = graph.FirstEntry(tileId); entry < graph.EndEntry(tileId); entry++)
			{
				int neighbor = graph.NeighborAt(entry);
				if (isSettled[neighbor])
				{
					continue;
				}
				int step = stepCost(tileId, neighbor, entry);
				if (step >= 0 && cost + step < costs[neighbor])
				{
					Reach(neighbor, cost + step, tileId, 0);
				}
			}
		}
		return -1;
	}
	
	/// <summary>The tiles from the start of the last run to one it reached, both included.</summary>
	public List<int> PathTo(int tileId)
	{
		List<int> path = new() { tileId };
		while (parents[tileId] != tileId)
		{
			tileId = parents[tileId];
			path.Add(tileId);
		}
		path.Reverse();
		return path;
	}
}
