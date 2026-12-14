// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using NUnit.Framework;
using PlanetsmithSettlements.Tiles;

namespace PlanetsmithSettlements.UnitTests;

/// <summary>Checks the searches everything else is planned with.</summary>
[TestFixture]
public class TileSearchTests
{
	//// Private Functions
	
	/// <summary>The number the game makes of a world's seed (GenText.StableStringHash).</summary>
	private static int SeedOf(string worldSeed)
	{
		int hash = 23;
		foreach (char character in worldSeed)
		{
			hash = hash * 31 + character;
		}
		return hash;
	}
	
	private static int PlainStep(int tileId, int neighbor, int entry) => 100;
	
	//// Public API
	
	[Test]
	public void TheHeapGivesTheCheapestFirstAndTheLowerNumberOnATie()
	{
		TileHeap heap = new();
		heap.Push(30, 5);
		heap.Push(10, 9);
		heap.Push(10, 2);
		heap.Push(20, 1);
		List<(int, int)> order = new();
		while (heap.Count > 0)
		{
			int number = heap.Pop(out int cost);
			order.Add((cost, number));
		}
		Assert.That(order, Is.EqualTo(new[] { (10, 2), (10, 9), (20, 1), (30, 5) }));
	}
	
	[Test]
	public void TheHeapSortsMoreThanItStartsWithRoomFor()
	{
		TileHeap heap = new();
		for (int index = 0; index < 5000; index++)
		{
			heap.Push((int)(TileRandom.Unit(1, index) * 1000000f), index);
		}
		int last = -1;
		while (heap.Count > 0)
		{
			heap.Pop(out int cost);
			Assert.That(cost, Is.GreaterThanOrEqualTo(last));
			last = cost;
		}
	}
	
	[Test]
	public void ASearchTakesTheShortestWay()
	{
		FlatLand land = new(20, 20);
		TileFlood flood = new(land.Graph);
		int goal = land.TileAt(15, 4);
		bool IsGoal(int tileId, int cost) => tileId == goal;
		Assert.That(flood.Search(land.TileAt(3, 4), PlainStep, IsGoal), Is.EqualTo(goal));
		Assert.That(flood.PathTo(goal), Has.Count.EqualTo(13));
		Assert.That(flood.CostTo(goal), Is.EqualTo(1200));
	}
	
	[Test]
	public void ASearchKnowsNothingOfTheOneBefore()
	{
		FlatLand land = new(20, 20);
		TileFlood used = new(land.Graph);
		TileFlood fresh = new(land.Graph);
		int goal = land.TileAt(2, 17);
		bool Never(int tileId, int cost) => false;
		bool IsGoal(int tileId, int cost) => tileId == goal;
		used.Search(land.TileAt(19, 0), PlainStep, Never);
		used.Search(land.TileAt(6, 6), PlainStep, IsGoal);
		fresh.Search(land.TileAt(6, 6), PlainStep, IsGoal);
		Assert.That(used.PathTo(goal), Is.EqualTo(fresh.PathTo(goal)));
	}
	
	[Test]
	public void AStraitHasNoWayAcross()
	{
		FlatLand land = new(20, 20);
		land.CloseColumn(10);
		
		// A single column of six-sided tiles leaves no gap to slip through
		TileFlood flood = new(land.Graph);
		flood.SpreadOver(new[] { land.TileAt(3, 3) }, land.Costs().Road);
		Assert.That(flood.CostTo(land.TileAt(9, 12)), Is.Not.EqualTo(TileFlood.UNREACHED));
		Assert.That(flood.CostTo(land.TileAt(11, 12)), Is.EqualTo(TileFlood.UNREACHED));
	}
	
	[TestCase("292")]
	[TestCase("2030")]
	[TestCase("8101")]
	public void NoRandomNumberPicksATilePastTheLast(string worldSeed)
	{
		// These seeds once drew a 1, which is a tile too many, while looking for places to live
		int seed = TileRandom.SeedFor(SeedOf(worldSeed), 11);
		for (int draw = 0; draw < 20000; draw++)
		{
			Assert.That(TileRandom.Unit(seed, draw), Is.LessThan(1f));
			Assert.That((int)(TileRandom.Unit(seed, draw) * 590492), Is.LessThan(590492));
		}
	}
	
	[Test]
	public void GroupsGrowAsTheyAreJoined()
	{
		TileGroups groups = new(5);
		groups.Join(0, 1);
		groups.Join(3, 4);
		groups.Join(1, 4);
		Assert.That(groups.AreJoined(0, 3));
		Assert.That(groups.AreJoined(0, 2), Is.False);
		Assert.That(groups.SizeOf(3), Is.EqualTo(4));
		groups.Join(0, 4);
		Assert.That(groups.SizeOf(3), Is.EqualTo(4));
	}
	
	[Test]
	public void RandomNumbersDependOnTheirPurpose()
	{
		int first = TileRandom.SeedFor(7, 1);
		int second = TileRandom.SeedFor(7, 2);
		Assert.That(first, Is.Not.EqualTo(second));
		Assert.That(TileRandom.Unit(first, 12), Is.EqualTo(TileRandom.Unit(first, 12)));
		for (int index = 0; index < 10000; index++)
		{
			Assert.That(TileRandom.Unit(first, index), Is.GreaterThan(0f).And.LessThan(1f));
		}
	}
}
