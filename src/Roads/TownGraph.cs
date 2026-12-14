// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using PlanetsmithSettlements.Tiles;

namespace PlanetsmithSettlements.Roads;

//// Types

/// <summary>A connection between two towns that lie next to each other, as the crow would walk.</summary>
public sealed class TownLink
{
	public readonly int First;
	public readonly int Second;
	
	/// <summary>What the best road between the two would cost.</summary>
	public int Cost;
	
	/// <summary>The straight distance between them in tiles.</summary>
	public float Length;
	
	/// <summary>How much passes along it.</summary>
	public float Traffic;
	
	/// <summary>What it counts as when looking for a way, which falls the more passes along it.</summary>
	public float Price;
	
	/// <summary>The line it became a part of, or null while it is free.</summary>
	public RoadTier? Tier;
	
	public TownLink(int first, int second, int cost, float length)
	{
		First = first;
		Second = second;
		Cost = cost;
		Price = cost;
		Length = length;
	}
	
	public int OtherEnd(int town) => town == First ? Second : First;
}

/// <summary>A path over several links, from one town to another.</summary>
public sealed record TownLine(List<int> Towns, List<TownLink> Links, float Length);

/// <summary>
/// The towns and which of them a road could join directly. A few hundred towns and a thousand
/// links, so questions that would take minutes on tiles take milliseconds here.
/// </summary>
public sealed class TownGraph
{
	//// Types
	
	/// <summary>Whether a line may run between two towns from end to end.</summary>
	public delegate bool EndTest(int first, int second);
	
	/// <summary>The most a link may cost that joins a group of so many towns to a larger one.</summary>
	public delegate float CostLimit(int townsServed);
	
	/// <summary>The cheapest ways from one town to all others, in the order they were found.</summary>
	private sealed class Tree
	{
		public readonly int[] Order;
		public readonly int[] Parents;
		public readonly TownLink?[] ParentLinks;
		public readonly float[] Costs;
		public int Count;
		
		public Tree(int townCount)
		{
			Order = new int[townCount];
			Parents = new int[townCount];
			ParentLinks = new TownLink?[townCount];
			Costs = new float[townCount];
		}
	}
	
	//// References and State
	
	private readonly int townCount;
	private readonly List<TownLink> links;
	private readonly List<TownLink>[] linksByTown;
	
	//// Private Functions
	
	private static int CompareByCost(TownLink first, TownLink second)
	{
		int order = first.Cost.CompareTo(second.Cost);
		if (order == 0)
		{
			order = first.First.CompareTo(second.First);
		}
		return order != 0 ? order : first.Second.CompareTo(second.Second);
	}
	
	private static int FindGroup(int[] groups, int town)
	{
		while (groups[town] != town)
		{
			// Point at the grandparent on the way, which keeps the chains short
			groups[town] = groups[groups[town]];
			town = groups[town];
		}
		return town;
	}
	
	private void Connect()
	{
		for (int town = 0; town < townCount; town++)
		{
			linksByTown[town] = new List<TownLink>();
		}
		foreach (TownLink link in links)
		{
			linksByTown[link.First].Add(link);
			linksByTown[link.Second].Add(link);
		}
	}
	
	/// <summary>Finds the cheapest ways from one town by the links' prices as they stand.</summary>
	private Tree GrowTree(int start)
	{
		Tree tree = new(townCount);
		Array.Fill(tree.Costs, float.MaxValue);
		tree.Costs[start] = 0f;
		tree.Parents[start] = -1;
		PriorityQueue<int, (float, int)> unvisited = new();
		unvisited.Enqueue(start, (0f, start));
		while (unvisited.TryDequeue(out int town, out (float Cost, int) reached))
		{
			if (reached.Cost > tree.Costs[town])
			{
				continue;
			}
			tree.Order[tree.Count++] = town;
			foreach (TownLink link in linksByTown[town])
			{
				int other = link.OtherEnd(town);
				float cost = reached.Cost + link.Price;
				if (cost < tree.Costs[other])
				{
					tree.Costs[other] = cost;
					tree.Parents[other] = town;
					tree.ParentLinks[other] = link;
					unvisited.Enqueue(other, (cost, other));
				}
			}
		}
		return tree;
	}
	
	//// Public API
	
	public IReadOnlyList<TownLink> Links => links;
	
	public TownGraph(int townCount, List<TownLink> links)
	{
		this.townCount = townCount;
		this.links = links;
		links.Sort(CompareByCost);
		linksByTown = new List<TownLink>[townCount];
		Connect();
	}
	
	/// <summary>
	/// Finds which towns lie next to each other. One spread from all of them at once splits the
	/// planet into the ground nearest to each, and where two of those meet there is a link
	/// through the cheapest crossing. Searching from each town by itself gives the same cheapest
	/// network and takes hundreds of times as long.
	/// </summary>
	public static TownGraph FromTiles(TileGraph graph, TileFlood flood, IReadOnlyList<int> townTiles, int[] prices)
	{
		flood.SpreadOver(townTiles, prices);
		Dictionary<(int, int), int> crossings = new();
		for (int tileId = 0; tileId < graph.TileCount; tileId++)
		{
			if (flood.CostTo(tileId) == TileFlood.UNREACHED)
			{
				continue;
			}
			int town = flood.SourceOf(tileId);
			foreach (int neighbor in graph.NeighborsOf(tileId))
			{
				// Each pair of tiles is seen from the lower one
				if (neighbor < tileId || flood.CostTo(neighbor) == TileFlood.UNREACHED || flood.SourceOf(neighbor) == town)
				{
					continue;
				}
				int other = flood.SourceOf(neighbor);
				(int, int) pair = town < other ? (town, other) : (other, town);
				int cost = flood.CostTo(tileId) + flood.CostTo(neighbor) + (prices[tileId] + prices[neighbor]) / 2;
				if (!crossings.TryGetValue(pair, out int best) || cost < best)
				{
					crossings[pair] = cost;
				}
			}
		}
		
		List<TownLink> links = new(crossings.Count);
		foreach (((int first, int second), int cost) in crossings)
		{
			links.Add(new TownLink(first, second, cost, graph.DistanceInTiles(townTiles[first], townTiles[second])));
		}
		return new TownGraph(townTiles.Count, links);
	}
	
	public bool IsConnected(int town) => linksByTown[town].Count > 0;
	
	public float TotalLength()
	{
		float total = 0f;
		foreach (TownLink link in links)
		{
			total += link.Length;
		}
		return total;
	}
	
	/// <summary>The cost of the link in the middle when all are lined up.</summary>
	public float MedianCost() => links.Count == 0 ? 0f : links[links.Count / 2].Cost;
	
	/// <summary>
	/// Drops the links nobody would build. One goes when the way through a third town is nearly
	/// as good, the more so the lower the exponent. What is left is joined up again where that
	/// would cut places off, unless the join costs more than the places it serves are worth:
	/// that is how a valley deep in the mountains ends up with no road.
	/// </summary>
	public void Prune(float detourExponent, CostLimit treeLimit, float extraLimit)
	{
		// Know the way between every two towns
		float[][] costs = new float[townCount][];
		for (int town = 0; town < townCount; town++)
		{
			costs[town] = GrowTree(town).Costs;
		}
		
		// Find the links a detour replaces
		HashSet<TownLink> kept = new();
		foreach (TownLink link in links)
		{
			double direct = Math.Pow(link.Cost, detourExponent);
			float[] fromFirst = costs[link.First];
			float[] fromSecond = costs[link.Second];
			bool isNeeded = true;
			for (int third = 0; third < townCount && isNeeded; third++)
			{
				if (third != link.First && third != link.Second && fromFirst[third] < link.Cost && fromSecond[third] < link.Cost)
				{
					isNeeded = Math.Pow(fromFirst[third], detourExponent) + Math.Pow(fromSecond[third], detourExponent) >= direct;
				}
			}
			if (isNeeded && link.Cost <= extraLimit)
			{
				kept.Add(link);
			}
		}
		
		// Join everything up from the cheapest link on, as far as it pays
		int[] groups = new int[townCount];
		int[] sizes = new int[townCount];
		for (int town = 0; town < townCount; town++)
		{
			groups[town] = town;
			sizes[town] = 1;
		}
		foreach (TownLink link in links)
		{
			int first = FindGroup(groups, link.First);
			int second = FindGroup(groups, link.Second);
			if (first == second)
			{
				continue;
			}
			if (link.Cost <= treeLimit(Math.Min(sizes[first], sizes[second])))
			{
				kept.Add(link);
				groups[first] = second;
				sizes[second] += sizes[first];
			}
			else
			{
				kept.Remove(link);
			}
		}
		
		bool IsDropped(TownLink link) => !kept.Contains(link);
		links.RemoveAll(IsDropped);
		Connect();
	}
	
	/// <summary>
	/// Sends traffic between every two towns, more for greater ones and less the farther apart
	/// they are. Roads that are used get better and draw more, so it is run a few times over.
	/// </summary>
	public void SendTraffic(float[] importance, float spacing, float busyDiscount)
	{
		float[] passing = new float[townCount];
		float busiest = 1f;
		for (int round = 0; round < 3; round++)
		{
			// Price every link by the round before
			foreach (TownLink link in links)
			{
				link.Price = link.Cost * (1f - busyDiscount * MathF.Sqrt(link.Traffic / busiest));
				link.Traffic = 0f;
			}
			
			for (int start = 0; start < townCount; start++)
			{
				Tree tree = GrowTree(start);
				for (int index = 0; index < tree.Count; index++)
				{
					// The cost of a trip stands for its length, counted in plain tiles
					int town = tree.Order[index];
					passing[town] = town == start ? 0f : importance[start] * importance[town] / MathF.Max(1f, tree.Costs[town] / 100f / spacing);
				}
				
				// Walk back from the far ends, carrying along what comes from beyond
				for (int index = tree.Count - 1; index > 0; index--)
				{
					int town = tree.Order[index];
					tree.ParentLinks[town]!.Traffic += passing[town];
					passing[tree.Parents[town]] += passing[town];
				}
			}
			
			busiest = 1e-6f;
			foreach (TownLink link in links)
			{
				busiest = MathF.Max(busiest, link.Traffic);
			}
		}
		
		// Leave the traffic as a part of the busiest link's, and the prices that go with it
		foreach (TownLink link in links)
		{
			link.Traffic /= busiest;
			link.Price = link.Cost * (1f - busyDiscount * MathF.Sqrt(link.Traffic));
		}
	}
	
	/// <summary>
	/// Finds lines of one tier until they make up the length asked for or there are none left.
	/// Each is the one that carries the most over the longest way, along links no line has taken
	/// yet, and takes its links.
	/// </summary>
	public List<TownLine> TakeLines(RoadTier tier, RoadTierRules rules, float totalLength, bool[] isEnd, EndTest mayJoin, Action<TownLine> onTaken)
	{
		// Know the ways from every town a line may end at
		// Later lines make more ends, so a tree is grown when it is first asked for.
		Tree?[] trees = new Tree?[townCount];
		
		List<TownLine> lines = new();
		float[] lengths = new float[townCount];
		float[] carried = new float[townCount];
		bool[] isFree = new bool[townCount];
		float taken = 0f;
		while (taken < totalLength)
		{
			// Find the best line left
			float bestScore = 0f;
			int bestStart = -1;
			int bestEnd = -1;
			for (int start = 0; start < townCount; start++)
			{
				if (!isEnd[start])
				{
					continue;
				}
				Tree tree = trees[start] ??= GrowTree(start);
				lengths[start] = 0f;
				carried[start] = 0f;
				isFree[start] = true;
				for (int index = 1; index < tree.Count; index++)
				{
					int town = tree.Order[index];
					int parent = tree.Parents[town];
					TownLink link = tree.ParentLinks[town]!;
					isFree[town] = isFree[parent] && link.Tier == null;
					if (!isFree[town])
					{
						continue;
					}
					lengths[town] = lengths[parent] + link.Length;
					carried[town] = carried[parent] + link.Traffic * link.Length;
					if (town < start || !isEnd[town] || lengths[town] < rules.ShortestLine || lengths[town] > rules.LongestLine || !mayJoin(start, town))
					{
						continue;
					}
					if (lengths[town] > rules.LargestDetour * rules.DistanceBetween(start, town))
					{
						continue;
					}
					float score = carried[town] * MathF.Sqrt(lengths[town]);
					if (score > bestScore)
					{
						bestScore = score;
						bestStart = start;
						bestEnd = town;
					}
				}
			}
			if (bestStart < 0)
			{
				break;
			}
			
			// Take it
			List<int> towns = new();
			List<TownLink> lineLinks = new();
			float length = 0f;
			Tree bestTree = trees[bestStart]!;
			for (int town = bestEnd; town >= 0; town = bestTree.Parents[town])
			{
				towns.Add(town);
				if (bestTree.ParentLinks[town] is { } link)
				{
					link.Tier = tier;
					lineLinks.Add(link);
					length += link.Length;
				}
			}
			TownLine line = new(towns, lineLinks, length);
			lines.Add(line);
			taken += length;
			onTaken(line);
		}
		return lines;
	}
}

/// <summary>How long and how straight the lines of one tier have to be.</summary>
public sealed record RoadTierRules(float ShortestLine, float LongestLine, float LargestDetour, Func<int, int, float> DistanceBetween);
