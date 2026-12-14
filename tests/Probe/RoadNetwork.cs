// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;

namespace PlanetsmithSettlements.Probe;

//// Types

/// <summary>A road between two neighbouring tiles.</summary>
public readonly record struct RoadLink(int First, int Second, string Road);

/// <summary>Where the ends of one kind of road are, for every tile with a single link of it.</summary>
public class RoadEnds
{
	public int AtSettlement;
	
	// A junction where the road meets others.
	public int AtJunction;
	
	// A tile where another kind of road simply carries on.
	public int AtOtherRoad;
	
	// Nothing at all.
	public int InTheWild;
}

/// <summary>
/// A world's road links, or a part of them, as a graph over tile ids. Knows nothing of the
/// game, so it can be tested without it.
///
/// Lengths count the tiles along a road with both ends included: five links are six tiles.
/// </summary>
public class RoadNetwork
{
	//// Constants
	
	// Above this many tiles a piece is measured from a few of its tiles instead of from
	// every end, which would take minutes on a network covering a planet.
	private const int EXACT_LENGTH_LIMIT = 1500;
	
	// Enough sweeps to settle on the longest path of a tree, and close to it on a network
	// with loops. A longer piece's length is a lower bound for that reason.
	private const int LENGTH_SWEEPS = 12;
	
	//// References and State
	
	private readonly List<RoadLink> links;
	private readonly Dictionary<int, List<RoadLink>> linksByTile = new();
	
	//// Private Functions
	
	private static void AddTo(Dictionary<int, List<RoadLink>> links, int tile, RoadLink link)
	{
		if (!links.TryGetValue(tile, out List<RoadLink>? list))
		{
			links[tile] = list = new List<RoadLink>();
		}
		list.Add(link);
	}
	
	/// <summary>Links from one tile to every tile it can reach, in the order they were reached.</summary>
	private List<int> Walk(int start, Dictionary<int, int> distances)
	{
		distances.Clear();
		distances[start] = 0;
		List<int> order = new() { start };
		for (int next = 0; next < order.Count; next++)
		{
			int tile = order[next];
			foreach (RoadLink link in linksByTile[tile])
			{
				if (distances.TryAdd(link.Second, distances[tile] + 1))
				{
					order.Add(link.Second);
				}
			}
		}
		return order;
	}
	
	/// <summary>The tiles on the longest of a piece's shortest paths.</summary>
	private int LengthOf(List<int> piece)
	{
		Dictionary<int, int> distances = new();
		int longest = 0;
		
		// Sweep a very large piece from the far end of the sweep before
		if (piece.Count > EXACT_LENGTH_LIMIT)
		{
			HashSet<int> starts = new();
			int start = piece[0];
			while (starts.Count < LENGTH_SWEEPS && starts.Add(start))
			{
				start = Walk(start, distances)[^1];
				longest = Math.Max(longest, distances[start]);
			}
			return longest + 1;
		}
		
		// Measure from the loose ends, or from everywhere in a piece that has a loop
		// The longest path of a tree always runs between two of its ends. With a loop it can
		// start anywhere.
		int linkEnds = 0;
		List<int> ends = new();
		foreach (int tile in piece)
		{
			linkEnds += linksByTile[tile].Count;
			if (linksByTile[tile].Count == 1)
			{
				ends.Add(tile);
			}
		}
		bool hasLoop = linkEnds / 2 >= piece.Count;
		foreach (int start in hasLoop ? piece : ends)
		{
			int last = Walk(start, distances)[^1];
			longest = Math.Max(longest, distances[last]);
		}
		return longest + 1;
	}
	
	//// Public API
	
	public RoadNetwork(List<RoadLink> links)
	{
		this.links = links;
		foreach (RoadLink link in links)
		{
			AddTo(linksByTile, link.First, link);
			AddTo(linksByTile, link.Second, new RoadLink(link.Second, link.First, link.Road));
		}
	}
	
	public int LinkCount => links.Count;
	public int TileCount => linksByTile.Count;
	public IEnumerable<int> Tiles => linksByTile.Keys;
	
	public int LinksAt(int tile)
	{
		return linksByTile.TryGetValue(tile, out List<RoadLink>? list) ? list.Count : 0;
	}
	
	/// <summary>The same world without some kinds of road.</summary>
	public RoadNetwork Without(ICollection<string> roads)
	{
		List<RoadLink> part = new();
		foreach (RoadLink link in links)
		{
			if (!roads.Contains(link.Road))
			{
				part.Add(link);
			}
		}
		return new RoadNetwork(part);
	}
	
	/// <summary>The same world with nothing but one kind of road.</summary>
	public RoadNetwork Only(string road)
	{
		List<RoadLink> part = new();
		foreach (RoadLink link in links)
		{
			if (link.Road == road)
			{
				part.Add(link);
			}
		}
		return new RoadNetwork(part);
	}
	
	/// <summary>The groups of tiles connected by road, each in the order it was walked.</summary>
	public List<List<int>> FindPieces()
	{
		HashSet<int> seen = new();
		Dictionary<int, int> distances = new();
		List<List<int>> pieces = new();
		foreach (int tile in linksByTile.Keys)
		{
			if (seen.Contains(tile))
			{
				continue;
			}
			List<int> piece = Walk(tile, distances);
			seen.UnionWith(piece);
			pieces.Add(piece);
		}
		return pieces;
	}
	
	/// <summary>The length of every piece from end to end, shortest first.</summary>
	public List<int> MeasurePieces()
	{
		List<int> lengths = new();
		foreach (List<int> piece in FindPieces())
		{
			lengths.Add(LengthOf(piece));
		}
		lengths.Sort();
		return lengths;
	}
	
	/// <summary>What is found where one kind of road stops.</summary>
	public RoadEnds ClassifyEnds(string road, HashSet<int> settlements)
	{
		RoadEnds ends = new();
		RoadNetwork part = Only(road);
		foreach (int tile in part.Tiles)
		{
			if (part.LinksAt(tile) != 1)
			{
				continue;
			}
			if (settlements.Contains(tile))
			{
				ends.AtSettlement++;
			}
			else if (LinksAt(tile) == 1)
			{
				ends.InTheWild++;
			}
			else if (LinksAt(tile) == 2)
			{
				ends.AtOtherRoad++;
			}
			else
			{
				ends.AtJunction++;
			}
		}
		return ends;
	}
	
	/// <summary>
	/// Whether a trip gets onto a greater road, off it and onto one again. Over a sensible network
	/// it climbs to the main road once at the most.
	/// </summary>
	public static bool IsClimbingTwice(List<RoadLink> path, Func<string, int> priorityOf)
	{
		int climbs = 0;
		int lastDirection = 0;
		for (int index = 1; index < path.Count; index++)
		{
			int direction = Math.Sign(priorityOf(path[index].Road) - priorityOf(path[index - 1].Road));
			if (direction > 0 && lastDirection <= 0)
			{
				climbs++;
			}
			lastDirection = direction != 0 ? direction : lastDirection;
		}
		return climbs > 1;
	}
	
	/// <summary>The shortest road between two tiles as its links, or null where there is none.</summary>
	public List<RoadLink>? FindPath(int start, int goal)
	{
		// Sanity check
		if (!linksByTile.ContainsKey(start) || !linksByTile.ContainsKey(goal))
		{
			return null;
		}
		
		// Walk outward until the goal turns up
		Dictionary<int, RoadLink> arrivals = new();
		Queue<int> unvisited = new();
		unvisited.Enqueue(start);
		while (unvisited.Count > 0 && !arrivals.ContainsKey(goal))
		{
			foreach (RoadLink link in linksByTile[unvisited.Dequeue()])
			{
				if (link.Second != start && arrivals.TryAdd(link.Second, link))
				{
					unvisited.Enqueue(link.Second);
				}
			}
		}
		if (!arrivals.ContainsKey(goal))
		{
			return null;
		}
		
		// Read the way back
		List<RoadLink> path = new();
		for (int tile = goal; tile != start; tile = arrivals[tile].First)
		{
			path.Add(arrivals[tile]);
		}
		path.Reverse();
		return path;
	}
}
