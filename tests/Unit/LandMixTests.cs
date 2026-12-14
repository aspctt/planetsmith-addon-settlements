// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using NUnit.Framework;
using PlanetsmithSettlements.Land;
using PlanetsmithSettlements.Settlements;

namespace PlanetsmithSettlements.UnitTests;

/// <summary>Checks that a faction's towns come out in the mix its recipe asks for.</summary>
[TestFixture]
public class LandMixTests
{
	//// Constants
	
	private const int TOWNS = 100;
	private const int KINDS = (int)LandKind.Anywhere + 1;
	
	//// Private Functions
	
	private static float[] Shares(params (LandKind Kind, float Share)[] entries)
	{
		float[] shares = new float[KINDS];
		foreach ((LandKind kind, float share) in entries)
		{
			shares[(int)kind] = share;
		}
		return shares;
	}
	
	private static bool[] Everything()
	{
		bool[] isThere = new bool[KINDS];
		System.Array.Fill(isThere, true);
		return isThere;
	}
	
	/// <summary>Places towns one after the other, none of them on a kind that has no room.</summary>
	private static Dictionary<LandKind, int> Settle(LandMix mix, LandKind? full = null)
	{
		Dictionary<LandKind, int> towns = new();
		for (int town = 0; town < TOWNS; town++)
		{
			List<LandKind> kinds = mix.ByNeed();
			LandKind kind = kinds[0] == full ? kinds[1] : kinds[0];
			mix.Add(kind);
			towns[kind] = towns.GetValueOrDefault(kind) + 1;
		}
		return towns;
	}
	
	//// Public API
	
	[Test]
	public void TheMixFollowsTheShares()
	{
		Dictionary<LandKind, int> towns = Settle(new LandMix(Shares((LandKind.River, 0.5f), (LandKind.Shore, 0.3f), (LandKind.Farmland, 0.2f)), Everything()));
		Assert.That(towns[LandKind.River], Is.EqualTo(50).Within(1));
		Assert.That(towns[LandKind.Shore], Is.EqualTo(30).Within(1));
		Assert.That(towns[LandKind.Farmland], Is.EqualTo(20).Within(1));
	}
	
	[Test]
	public void LandThePlanetLacksIsSplitByTheOtherShares()
	{
		bool[] isThere = Everything();
		isThere[(int)LandKind.Pollution] = false;
		Dictionary<LandKind, int> towns = Settle(new LandMix(Shares((LandKind.Pollution, 0.5f), (LandKind.Stronghold, 0.4f), (LandKind.River, 0.1f)), isThere));
		Assert.That(towns[LandKind.Stronghold], Is.EqualTo(80).Within(1));
		Assert.That(towns[LandKind.River], Is.EqualTo(20).Within(1));
	}
	
	[Test]
	public void LandWithNoRoomLeftIsSplitTheSameWay()
	{
		Dictionary<LandKind, int> towns = Settle(new LandMix(Shares((LandKind.Swamp, 0.5f), (LandKind.River, 0.4f), (LandKind.Shore, 0.1f)), Everything()), LandKind.Swamp);
		Assert.That(towns[LandKind.River], Is.EqualTo(80).Within(1));
		Assert.That(towns[LandKind.Shore], Is.EqualTo(20).Within(1));
	}
}
