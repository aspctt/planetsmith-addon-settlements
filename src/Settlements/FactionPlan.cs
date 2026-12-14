// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using PlanetsmithSettlements.Land;

namespace PlanetsmithSettlements.Settlements;

/// <summary>What one faction still wants to settle: where its home is, the tiles it would take and how many towns each reason is owed.</summary>
public sealed class FactionPlan
{
	//// References and State
	
	public readonly FactionRecipe Recipe;
	
	/// <summary>The middle of the faction's home region.</summary>
	public readonly int Home;
	
	/// <summary>The tiles the faction would take for each kind of land, the most wanted first. Empty where there is none of it.</summary>
	public readonly int[][] Candidates;
	
	/// <summary>The towns placed so far.</summary>
	public readonly List<int> Towns = new();
	
	/// <summary>How far one of its towns would be from the next if they were spread evenly over all land, in tiles.</summary>
	public readonly float OwnSpacing;
	
	// How many towns each kind of land is owed. It grows by the recipe with every town and
	// shrinks by one for the kind that gets it, so the mix stays right however many towns the
	// game ends up asking for.
	private readonly float[] owed = new float[LandSurvey.KIND_COUNT];
	
	//// Public API
	
	public FactionPlan(FactionRecipe recipe, int home, int[][] candidates, float ownSpacing)
	{
		Recipe = recipe;
		Home = home;
		Candidates = candidates;
		OwnSpacing = ownSpacing;
	}
	
	/// <summary>Adds what the recipe owes every kind of land for one more town.</summary>
	public void OweOneMore()
	{
		for (int kind = 0; kind < owed.Length; kind++)
		{
			// A kind the planet has none of would be owed forever
			if (Candidates[kind].Length > 0)
			{
				owed[kind] += Recipe.Shares[kind];
			}
		}
	}
	
	/// <summary>The kinds of land the faction settles on, the one owed most first.</summary>
	public List<LandKind> KindsByNeed()
	{
		List<LandKind> kinds = new();
		for (int kind = 0; kind < owed.Length; kind++)
		{
			if (Recipe.Shares[kind] > 0f && Candidates[kind].Length > 0)
			{
				kinds.Add((LandKind)kind);
			}
		}
		
		int CompareByNeed(LandKind first, LandKind second)
		{
			int byNeed = owed[(int)second].CompareTo(owed[(int)first]);
			return byNeed != 0 ? byNeed : first.CompareTo(second);
		}
		
		kinds.Sort(CompareByNeed);
		return kinds;
	}
	
	/// <summary>Writes down a new town and which kind of land it was placed for, if any.</summary>
	public void AddTown(int tileId, LandKind? kind)
	{
		Towns.Add(tileId);
		if (kind != null)
		{
			owed[(int)kind.Value] -= 1f;
		}
	}
}
