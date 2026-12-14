// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;

namespace PlanetsmithSettlements.Roads;

/// <summary>A settlement as the road network sees it.</summary>
public sealed class RoadTown
{
	//// References and State
	
	public readonly int TileId;
	
	/// <summary>How much draws people here, for who the greatest roads go to. Only counts against other towns.</summary>
	public readonly float Importance;
	
	/// <summary>Tells the towns of one faction from another's.</summary>
	public readonly int Faction;
	
	/// <summary>Whether this is a town of the Empire, which the highways lead to.</summary>
	public readonly bool IsImperial;
	
	/// <summary>The greatest road that may end here, coming from the faction's own towns and from anybody else's.</summary>
	public readonly RoadTier RoadFromOwn;
	public readonly RoadTier RoadFromOthers;
	
	/// <summary>Whether a railway would stop here.</summary>
	public readonly bool CanHaveRail;
	
	//// Public API
	
	public RoadTown(int tileId, float importance, int faction, bool isImperial, RoadTier roadFromOwn, RoadTier roadFromOthers, bool canHaveRail)
	{
		TileId = tileId;
		Importance = importance;
		Faction = faction;
		IsImperial = isImperial;
		RoadFromOwn = roadFromOwn;
		RoadFromOthers = roadFromOthers;
		CanHaveRail = canHaveRail;
	}
	
	/// <summary>The greatest road that may run between two towns from end to end.</summary>
	public static RoadTier GreatestBetween(RoadTown first, RoadTown second)
	{
		return first.Faction == second.Faction ? first.RoadFromOwn : (RoadTier)Math.Min((int)first.RoadFromOthers, (int)second.RoadFromOthers);
	}
}
