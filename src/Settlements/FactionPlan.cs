// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using PlanetsmithSettlements.Land;

namespace PlanetsmithSettlements.Settlements;

/// <summary>What one faction wants to settle and has settled so far: its home, the tiles it would take and its towns.</summary>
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
	
	private readonly LandMix mix;
	
	//// Public API
	
	public FactionPlan(FactionRecipe recipe, int home, int[][] candidates, float ownSpacing)
	{
		Recipe = recipe;
		Home = home;
		Candidates = candidates;
		OwnSpacing = ownSpacing;
		bool[] isThere = new bool[candidates.Length];
		for (int kind = 0; kind < candidates.Length; kind++)
		{
			isThere[kind] = candidates[kind].Length > 0;
		}
		mix = new LandMix(recipe.Shares, isThere);
	}
	
	/// <summary>The kinds of land the next town could be for, the one needed most first.</summary>
	public List<LandKind> KindsByNeed() => mix.ByNeed();
	
	/// <summary>Writes down a new town and which kind of land it counts for, if any.</summary>
	public void AddTown(int tileId, LandKind? kind)
	{
		Towns.Add(tileId);
		if (kind != null)
		{
			mix.Add(kind.Value);
		}
	}
}
