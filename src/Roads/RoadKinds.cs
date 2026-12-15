// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using RimWorld;
using Verse;

namespace PlanetsmithSettlements.Roads;

/// <summary>
/// Which of the game's roads stands for each tier. Found by name: what a road def says about
/// itself is no help, as the game calls its highways ancient only, and so do the road mods with
/// everything players can build themselves.
/// </summary>
public sealed class RoadKinds
{
	//// Constants
	
	// From paths to highways.
	private static readonly string[] ROAD_NAMES = { "DirtPath", "DirtRoad", "StoneRoad", "AncientAsphaltRoad", "AncientAsphaltHighway" };
	
	// The railway of Rails and Roads of the Rim, or the one of Trains of the Rim.
	private static readonly string[] RAIL_NAMES = { "Railroad", "TOTR_Railroad" };
	
	//// References and State
	
	private readonly RoadDef?[] roads = new RoadDef?[ROAD_NAMES.Length];
	private readonly RoadDef? rail;
	
	/// <summary>
	/// Whether there are asphalt roads and highways. Without them the lesser roads would stand in,
	/// and a stone road a planet long that runs out where a city never stood makes no sense.
	/// </summary>
	public readonly bool HasGreatRoads;
	
	//// Private Functions
	
	private static RoadDef? FindRail()
	{
		foreach (string name in RAIL_NAMES)
		{
			if (DefDatabase<RoadDef>.GetNamedSilentFail(name) is { } found)
			{
				return found;
			}
		}
		return null;
	}
	
	//// Public API
	
	/// <summary>Looks the roads up. A world whose people never got as far as industry has no asphalt and no railways.</summary>
	public RoadKinds(TechLevel worldLevel)
	{
		HasGreatRoads = worldLevel >= TechLevel.Industrial;
		
		// A road some mod took out is stood in for by the next lesser one
		for (int tier = 0; tier < roads.Length; tier++)
		{
			RoadDef? road = tier >= (int)RoadTier.Asphalt && worldLevel < TechLevel.Industrial ? null : DefDatabase<RoadDef>.GetNamedSilentFail(ROAD_NAMES[tier]);
			roads[tier] = road ?? (tier > 0 ? roads[tier - 1] : null);
		}
		rail = worldLevel < TechLevel.Industrial ? null : FindRail();
	}
	
	/// <summary>Whether a mod that has railways is there at all.</summary>
	public static bool IsAnyRailInstalled => FindRail() != null;
	
	public bool HasRail => rail != null;
	
	/// <summary>The road that stands for a tier, or null when the game has nothing like it.</summary>
	public RoadDef? RoadFor(RoadTier tier)
	{
		return tier == RoadTier.Rail ? rail : roads[(int)tier];
	}
}
