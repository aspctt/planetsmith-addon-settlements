// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using Verse;
using Planetsmith.Addons;

namespace PlanetsmithSettlements.Settings;

/// <summary>
/// What the player can change about the settlements and roads of one planet. The mod options hold
/// another set of the same, which new planets start from.
/// </summary>
public sealed class GenerationSettings : AddonWorldSettings
{
	//// Constants
	
	// Limits on the sliders. Below the least there are too few roads left to call it a network.
	public const float LEAST_ROAD_DENSITY = 0.5f;
	public const float MOST_ROAD_DENSITY = 2f;
	public const float MOST_HARSH_LAND = 2f;
	
	private const float DEFAULT_ROAD_DENSITY = 1f;
	private const float DEFAULT_BROKEN_HIGHWAYS = 0.5f;
	private const float DEFAULT_GATHERING = 0.5f;
	private const float DEFAULT_HARSH_LAND = 1f;
	
	//// References and State
	
	/// <summary>Whether the addon picks the land for settlements. Otherwise the game does, as without the addon.</summary>
	public bool isPlacingSettlements = true;
	
	/// <summary>How closely factions keep to their home regions, from 0 for not at all to 1.</summary>
	public float gathering = DEFAULT_GATHERING;
	
	/// <summary>How much of the deserts, swamps, frozen and polluted land gets settled, next to the usual.</summary>
	public float harshLand = DEFAULT_HARSH_LAND;
	
	/// <summary>Whether the addon lays the roads. Otherwise the game does, as without the addon.</summary>
	public bool isLayingRoads = true;
	
	/// <summary>How many roads there are, next to the usual.</summary>
	public float roadDensity = DEFAULT_ROAD_DENSITY;
	
	/// <summary>How many of the highways that could break off do, from 0 to 1.</summary>
	public float brokenHighways = DEFAULT_BROKEN_HIGHWAYS;
	
	/// <summary>Whether railways are laid, which takes a mod that has any.</summary>
	public bool isLayingRailways = true;
	
	//// Public API
	
	public bool IsSameAs(GenerationSettings other)
	{
		return isPlacingSettlements == other.isPlacingSettlements
			&& gathering == other.gathering
			&& harshLand == other.harshLand
			&& isLayingRoads == other.isLayingRoads
			&& roadDensity == other.roadDensity
			&& brokenHighways == other.brokenHighways
			&& isLayingRailways == other.isLayingRailways;
	}
	
	public void CopyFrom(GenerationSettings other)
	{
		isPlacingSettlements = other.isPlacingSettlements;
		gathering = other.gathering;
		harshLand = other.harshLand;
		isLayingRoads = other.isLayingRoads;
		roadDensity = other.roadDensity;
		brokenHighways = other.brokenHighways;
		isLayingRailways = other.isLayingRailways;
	}
	
	public override AddonWorldSettings Clone()
	{
		GenerationSettings clone = new();
		clone.CopyFrom(this);
		return clone;
	}
	
	//// Event Wiring
	
	public override void ExposeData()
	{
		Scribe_Values.Look(ref isPlacingSettlements, "placeSettlements", defaultValue: true);
		Scribe_Values.Look(ref gathering, "gathering", DEFAULT_GATHERING);
		Scribe_Values.Look(ref harshLand, "harshLand", DEFAULT_HARSH_LAND);
		Scribe_Values.Look(ref isLayingRoads, "layRoads", defaultValue: true);
		Scribe_Values.Look(ref roadDensity, "roadDensity", DEFAULT_ROAD_DENSITY);
		Scribe_Values.Look(ref brokenHighways, "brokenHighways", DEFAULT_BROKEN_HIGHWAYS);
		Scribe_Values.Look(ref isLayingRailways, "layRailways", defaultValue: true);
	}
}
