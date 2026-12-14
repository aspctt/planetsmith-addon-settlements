// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;

namespace PlanetsmithSettlements.Tiles;

/// <summary>Small sums that more than one part of the planning rests on.</summary>
public static class TileMath
{
	//// Constants
	
	// How much wider apart the middles of a six-sided pattern are than those of a square one
	// with the same room for each, squared.
	private const float SIX_SIDED_FACTOR = 1.1547f;
	
	//// Public API
	
	/// <summary>How far apart towns would stand if they were spread evenly over so many tiles, in tiles.</summary>
	public static float SpacingOf(int tiles, float towns)
	{
		return MathF.Sqrt(SIX_SIDED_FACTOR * Math.Max(1, tiles) / Math.Max(1f, towns));
	}
	
	/// <summary>1 between the middle two values, falling off to 0 at the outer two.</summary>
	public static float Suits(float value, float tooLow, float low, float high, float tooHigh)
	{
		if (value <= tooLow || value >= tooHigh)
		{
			return 0f;
		}
		if (value < low)
		{
			return (value - tooLow) / (low - tooLow);
		}
		return value <= high ? 1f : (tooHigh - value) / (tooHigh - high);
	}
}
