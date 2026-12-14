// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using NUnit.Framework;
using PlanetsmithSettlements.Roads;

namespace PlanetsmithSettlements.UnitTests;

/// <summary>Checks that the roads follow what the player asked for.</summary>
[TestFixture]
public class RoadOptionsTests
{
	//// Constants
	
	private const int SIZE = 220;
	private const int TOWNS = 60;
	private const int ROOM = 9;
	private const int IMPERIAL_EVERY = 8;
	
	private static readonly RoadOptions USUAL = new(1f, 1f, 0.5f, false);
	
	//// Private Functions
	
	private static RoadPlanner Plan(int seed, RoadOptions options)
	{
		FlatLand land = new(SIZE, SIZE);
		return land.Plan(land.Scatter(TOWNS, ROOM, seed, IMPERIAL_EVERY), seed, options);
	}
	
	private static int CountOf(RoadPlanner plan, RoadTier least)
	{
		int count = 0;
		foreach (PlannedRoad road in plan.Roads)
		{
			if (road.Tier >= least && road.Tier != RoadTier.Rail)
			{
				count++;
			}
		}
		return count;
	}
	
	//// Public API
	
	[Test]
	public void MoreDensityMakesMoreRoads([Range(1, 5)] int seed)
	{
		int few = Plan(seed, USUAL with { Density = 0.5f }).Roads.Count;
		int usual = Plan(seed, USUAL).Roads.Count;
		int many = Plan(seed, USUAL with { Density = 2f }).Roads.Count;
		Assert.That(few, Is.LessThan(usual));
		Assert.That(usual, Is.LessThan(many));
	}
	
	[Test]
	public void NoDensityMakesNoRoads()
	{
		Assert.That(Plan(1, USUAL with { Density = 0f }).Roads, Is.Empty);
	}
	
	[Test]
	public void NoGreatRoadsLeavesTheLesserOnes([Range(1, 3)] int seed)
	{
		RoadPlanner plan = Plan(seed, USUAL with { GreatRoadDensity = 0f });
		Assert.That(CountOf(plan, RoadTier.Asphalt), Is.Zero);
		Assert.That(CountOf(plan, RoadTier.Path), Is.GreaterThan(0));
	}
	
	[Test]
	public void HighwaysBreakAsOftenAsAskedFor()
	{
		int whole = 0;
		int broken = 0;
		for (int seed = 1; seed <= 8; seed++)
		{
			whole += Plan(seed, USUAL with { BrokenHighwayShare = 0f }).Ruins.Count;
			broken += Plan(seed, USUAL with { BrokenHighwayShare = 1f }).Ruins.Count;
		}
		Assert.That(whole, Is.Zero);
		Assert.That(broken, Is.GreaterThan(0));
	}
	
	[Test]
	public void RailwaysOnlyComeWhenAskedFor([Range(1, 3)] int seed)
	{
		bool IsRail(PlannedRoad road) => road.Tier == RoadTier.Rail;
		Assert.That(new List<PlannedRoad>(Plan(seed, USUAL).Roads).Exists(IsRail), Is.False);
		Assert.That(new List<PlannedRoad>(Plan(seed, USUAL with { HasRailways = true }).Roads).Exists(IsRail), Is.True);
	}
}
