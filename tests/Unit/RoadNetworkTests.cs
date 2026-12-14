// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using NUnit.Framework;
using PlanetsmithSettlements.Probe;

namespace PlanetsmithSettlements.UnitTests;

/// <summary>Checks how the probe measures roads, since every in-game test is judged by it.</summary>
[TestFixture]
public class RoadNetworkTests
{
	//// Private Functions
	
	/// <summary>A road over tiles numbered one after the other.</summary>
	private static List<RoadLink> Line(string road, int first, int last)
	{
		List<RoadLink> links = new();
		for (int tile = first; tile < last; tile++)
		{
			links.Add(new RoadLink(tile, tile + 1, road));
		}
		return links;
	}
	
	//// Public API
	
	[Test]
	public void ALengthCountsBothEnds()
	{
		Assert.That(new RoadNetwork(Line("Dirt", 1, 6)).MeasurePieces(), Is.EqualTo(new[] { 6 }));
	}
	
	[Test]
	public void ASideBranchDoesNotAddToALength()
	{
		List<RoadLink> links = Line("Dirt", 1, 10);
		links.Add(new RoadLink(5, 100, "Dirt"));
		links.Add(new RoadLink(100, 101, "Dirt"));
		Assert.That(new RoadNetwork(links).MeasurePieces(), Is.EqualTo(new[] { 10 }));
	}
	
	[Test]
	public void ARingIsAsLongAsHalfOfItsWayRound()
	{
		List<RoadLink> links = Line("Dirt", 1, 8);
		links.Add(new RoadLink(8, 1, "Dirt"));
		Assert.That(new RoadNetwork(links).MeasurePieces(), Is.EqualTo(new[] { 5 }));
	}
	
	[Test]
	public void EndsAreToldApart()
	{
		// A dirt road from a town to where stone carries on, one to a junction and one to nowhere
		List<RoadLink> links = Line("Dirt", 1, 5);
		links.AddRange(Line("Stone", 5, 12));
		links.AddRange(Line("Stone", 20, 30));
		links.Add(new RoadLink(25, 40, "Dirt"));
		links.AddRange(Line("Dirt", 40, 44));
		RoadEnds ends = new RoadNetwork(links).ClassifyEnds("Dirt", new HashSet<int> { 1 });
		Assert.That(ends.AtSettlement, Is.EqualTo(1));
		Assert.That(ends.AtOtherRoad, Is.EqualTo(1));
		Assert.That(ends.AtJunction, Is.EqualTo(1));
		Assert.That(ends.InTheWild, Is.EqualTo(1));
	}
	
	[TestCase("highway dirt highway dirt", false)]
	[TestCase("dirt highway dirt", false)]
	[TestCase("dirt highway dirt highway", true)]
	[TestCase("path dirt highway path dirt", true)]
	public void ATripClimbsTwiceOnlyWhenItGetsOnAgain(string roads, bool isTwice)
	{
		List<RoadLink> path = new();
		foreach (string road in roads.Split(' '))
		{
			path.Add(new RoadLink(path.Count, path.Count + 1, road));
		}
		int PriorityOf(string road) => road switch { "path" => 1, "dirt" => 2, _ => 3 };
		Assert.That(RoadNetwork.IsClimbingTwice(path, PriorityOf), Is.EqualTo(isTwice));
	}
	
	[Test]
	public void APathFollowsTheRoads()
	{
		List<RoadLink> links = Line("Dirt", 1, 5);
		links.Add(new RoadLink(1, 5, "Stone"));
		List<RoadLink>? path = new RoadNetwork(links).FindPath(1, 4);
		Assert.That(path, Is.EqualTo(new[] { new RoadLink(1, 5, "Stone"), new RoadLink(5, 4, "Dirt") }));
		Assert.That(new RoadNetwork(links).FindPath(1, 99), Is.Null);
	}
}
