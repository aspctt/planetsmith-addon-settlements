// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetsmithSettlements.Roads;

namespace PlanetsmithSettlements.UnitTests;

/// <summary>Checks the promises the road network makes, on land small enough to plan in no time.</summary>
[TestFixture]
public class RoadPlannerTests
{
	//// Constants
	
	private const int SIZE = 220;
	private const int TOWNS = 60;
	private const int ROOM = 9;
	private const float REMOTE = 50f;
	
	//// Private Functions
	
	private static (int, int) PairOf(PlannedRoad road) => (Math.Min(road.First, road.Second), Math.Max(road.First, road.Second));
	
	private static Dictionary<int, int> CountLinks(RoadPlanner plan)
	{
		Dictionary<int, int> links = new();
		foreach (PlannedRoad road in plan.Roads)
		{
			links[road.First] = links.GetValueOrDefault(road.First) + 1;
			links[road.Second] = links.GetValueOrDefault(road.Second) + 1;
		}
		return links;
	}
	
	//// Public API
	
	[Test]
	public void OnlyARemoteTownGoesWithoutARoad([Range(1, 8)] int seed)
	{
		FlatLand land = new(SIZE, SIZE);
		List<RoadTown> towns = land.Scatter(TOWNS, ROOM, seed);
		Dictionary<int, int> links = CountLinks(land.Plan(towns, seed, false));
		foreach (RoadTown town in towns)
		{
			// The next town over is about 28 tiles away, and twice that and more is too far to build
			float nearest = float.MaxValue;
			foreach (RoadTown other in towns)
			{
				nearest = other == town ? nearest : Math.Min(nearest, land.Graph.DistanceInTiles(town.TileId, other.TileId));
			}
			Assert.That(links.ContainsKey(town.TileId) || nearest > REMOTE, $"The town on tile {town.TileId} has no road, with another {nearest:F0} tiles away.");
		}
	}
	
	[Test]
	public void RoadsOnlyEndAtTownsAndRuins([Range(1, 5)] int seed)
	{
		FlatLand land = new(SIZE, SIZE);
		List<RoadTown> towns = land.Scatter(TOWNS, ROOM, seed);
		RoadPlanner plan = land.Plan(towns, seed, true);
		HashSet<int> ends = new(plan.Ruins);
		foreach (RoadTown town in towns)
		{
			ends.Add(town.TileId);
		}
		foreach ((int tileId, int count) in CountLinks(plan))
		{
			Assert.That(count > 1 || ends.Contains(tileId), $"A road ends on tile {tileId} for no reason.");
		}
	}
	
	[Test]
	public void NoTwoRoadsShareTheWayBetweenTwoTiles([Range(1, 5)] int seed)
	{
		FlatLand land = new(SIZE, SIZE);
		RoadPlanner plan = land.Plan(land.Scatter(TOWNS, ROOM, seed), seed, true);
		HashSet<(int, int)> pairs = new();
		foreach (PlannedRoad road in plan.Roads)
		{
			Assert.That(land.Graph.FindEntry(road.First, road.Second), Is.GreaterThanOrEqualTo(0), "A road joins two tiles that do not touch.");
			Assert.That(pairs.Add(PairOf(road)), $"Two roads run between tiles {road.First} and {road.Second}.");
		}
	}
	
	[Test]
	public void HighwaysLeadToTheEmpire([Range(1, 5)] int seed)
	{
		FlatLand land = new(SIZE, SIZE);
		List<RoadTown> towns = land.Scatter(TOWNS, ROOM, seed, 8);
		HashSet<int> imperial = new();
		foreach (RoadTown town in towns)
		{
			if (town.IsImperial)
			{
				imperial.Add(town.TileId);
			}
		}
		HashSet<int> onHighway = new();
		foreach (PlannedRoad road in land.Plan(towns, seed, false).Roads)
		{
			if (road.Tier == RoadTier.Highway)
			{
				onHighway.Add(road.First);
				onHighway.Add(road.Second);
			}
		}
		Assert.That(onHighway, Is.Not.Empty);
		Assert.That(onHighway.Overlaps(imperial), "No highway touches a town of the Empire.");
	}
	
	[Test]
	public void NoRoadCrossesAStrait([Range(1, 3)] int seed)
	{
		FlatLand land = new(SIZE, SIZE);
		land.CloseColumn(SIZE / 2);
		foreach (PlannedRoad road in land.Plan(land.Scatter(TOWNS, ROOM, seed), seed, true).Roads)
		{
			Assert.That(road.First % SIZE, Is.Not.EqualTo(SIZE / 2));
			Assert.That(road.Second % SIZE, Is.Not.EqualTo(SIZE / 2));
		}
	}
	
	[Test]
	public void TheSameSeedPlansTheSameRoads()
	{
		FlatLand land = new(SIZE, SIZE);
		List<RoadTown> towns = land.Scatter(TOWNS, ROOM, 3, 8);
		Assert.That(land.Plan(towns, 3, true).Roads, Is.EqualTo(land.Plan(towns, 3, true).Roads));
	}
	
	[Test]
	public void NobodyBuildsARaiderMoreThanADirtRoad([Range(1, 3)] int seed)
	{
		// Every town is a hideout, so there is nobody a greater road could pass through them for
		FlatLand land = new(SIZE, SIZE);
		List<RoadTown> hideouts = new();
		foreach (RoadTown town in land.Scatter(TOWNS, ROOM, seed))
		{
			hideouts.Add(new RoadTown(town.TileId, town.Importance, town.Faction, false, RoadTier.Dirt, RoadTier.Dirt, false));
		}
		foreach (PlannedRoad road in land.Plan(hideouts, seed, true).Roads)
		{
			Assert.That(road.Tier, Is.LessThanOrEqualTo(RoadTier.Dirt));
		}
	}
	
	[TestCase(0)]
	[TestCase(1)]
	public void TooFewTownsHaveNoRoads(int count)
	{
		FlatLand land = new(30, 30);
		Assert.That(land.Plan(land.Scatter(count, 5, 1), 1, true).Roads, Is.Empty);
	}
	
	[Test]
	public void TwoTownsAreJoinedByOneRoad()
	{
		FlatLand land = new(40, 40);
		List<RoadTown> towns = new() { land.Town(5, 20, 0), land.Town(30, 20, 1) };
		RoadPlanner plan = land.Plan(towns, 1, true);
		Assert.That(plan.Roads, Has.Count.EqualTo(25));
	}
	
	[Test]
	public void ARoadBetweenAFactionsOwnTownsMayBeGreaterThanOneToStrangers()
	{
		RoadTown first = new(1, 1f, 1, false, RoadTier.Asphalt, RoadTier.Dirt, false);
		RoadTown second = new(2, 1f, 1, false, RoadTier.Asphalt, RoadTier.Dirt, false);
		RoadTown stranger = new(3, 1f, 2, false, RoadTier.Highway, RoadTier.Highway, true);
		Assert.That(RoadTown.GreatestBetween(first, second), Is.EqualTo(RoadTier.Asphalt));
		Assert.That(RoadTown.GreatestBetween(first, stranger), Is.EqualTo(RoadTier.Dirt));
		Assert.That(RoadTown.GreatestBetween(stranger, second), Is.EqualTo(RoadTier.Dirt));
	}
}
