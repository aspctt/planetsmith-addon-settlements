// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

namespace PlanetsmithSettlements.Tiles;

/// <summary>Keeps track of which things hang together as they are joined up one pair at a time.</summary>
public sealed class TileGroups
{
	//// References and State
	
	// Each points at another of its group, and the last in line at itself.
	private readonly int[] leaders;
	private readonly int[] sizes;
	
	//// Private Functions
	
	private int LeaderOf(int member)
	{
		while (leaders[member] != member)
		{
			// Point at the next but one on the way, which keeps the lines short
			leaders[member] = leaders[leaders[member]];
			member = leaders[member];
		}
		return member;
	}
	
	//// Public API
	
	public TileGroups(int count)
	{
		leaders = new int[count];
		sizes = new int[count];
		for (int member = 0; member < count; member++)
		{
			leaders[member] = member;
			sizes[member] = 1;
		}
	}
	
	public bool AreJoined(int first, int second) => LeaderOf(first) == LeaderOf(second);
	
	/// <summary>How many hang together with one of them, itself included.</summary>
	public int SizeOf(int member) => sizes[LeaderOf(member)];
	
	public void Join(int first, int second)
	{
		int from = LeaderOf(first);
		int to = LeaderOf(second);
		if (from != to)
		{
			leaders[from] = to;
			sizes[to] += sizes[from];
		}
	}
}
