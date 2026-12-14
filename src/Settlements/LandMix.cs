// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using PlanetsmithSettlements.Land;

namespace PlanetsmithSettlements.Settlements;

/// <summary>
/// Keeps a faction's towns in the mix its recipe asks for, however many the game ends up
/// making. The next town is for whichever kind of land has the fewest towns next to its share.
/// A kind that is passed over, because the planet has none or no room is left on it, leaves its
/// part to the others by their own shares.
/// </summary>
public sealed class LandMix
{
	//// References and State
	
	private readonly float[] shares;
	private readonly bool[] isThere;
	private readonly int[] towns;
	
	//// Public API
	
	/// <summary>Takes the share of towns for each kind of land, and which kinds there are on this planet.</summary>
	public LandMix(float[] shares, bool[] isThere)
	{
		this.shares = shares;
		this.isThere = isThere;
		towns = new int[shares.Length];
	}
	
	/// <summary>The kinds of land the faction settles on, the one furthest behind its share first.</summary>
	public List<LandKind> ByNeed()
	{
		List<LandKind> kinds = new();
		for (int kind = 0; kind < shares.Length; kind++)
		{
			if (shares[kind] > 0f && isThere[kind])
			{
				kinds.Add((LandKind)kind);
			}
		}
		
		// Half a town on top lets the larger shares go first when nobody has any
		float NeedOf(LandKind kind) => shares[(int)kind] / (towns[(int)kind] + 0.5f);
		int CompareByNeed(LandKind first, LandKind second)
		{
			int byNeed = NeedOf(second).CompareTo(NeedOf(first));
			return byNeed != 0 ? byNeed : first.CompareTo(second);
		}
		
		kinds.Sort(CompareByNeed);
		return kinds;
	}
	
	/// <summary>Counts a town towards a kind of land.</summary>
	public void Add(LandKind kind)
	{
		towns[(int)kind]++;
	}
}
