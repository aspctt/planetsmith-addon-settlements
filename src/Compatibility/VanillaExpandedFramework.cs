// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithSettlements.Compatibility;

/// <summary>
/// What Vanilla Expanded Framework lets mods say about the land of a faction. ReGrowth 2 keeps most
/// of the game's factions off some biomes this way, and Medieval 2 its clans in the north.
///
/// The framework enforces its rules about towns inside the game's own search, which still runs.
/// They are read here as well so the addon offers no land that would only be turned down. Its
/// rule about roads hangs on a method of the road step that the addon replaces.
/// </summary>
public sealed class VanillaExpandedFramework
{
	//// Constants
	
	// Found by name, so the addon needs no reference to a mod that may not be there.
	private const string EXTENSION_TYPE = "VEF.Factions.FactionDefExtension";
	
	//// References and State
	
	private readonly List<BiomeDef>? allowedBiomes;
	private readonly List<BiomeDef>? disallowedBiomes;
	private readonly List<Hilliness>? requiredHills;
	
	/// <summary>Whether the faction's towns are never to be joined to a road, as insect hives are not.</summary>
	public readonly bool IsRoadless;
	
	//// Private Functions
	
	private static DefModExtension? FindExtension(FactionDef faction)
	{
		// Sanity check
		if (faction.modExtensions == null)
		{
			return null;
		}
		
		foreach (DefModExtension extension in faction.modExtensions)
		{
			if (extension.GetType().FullName == EXTENSION_TYPE)
			{
				return extension;
			}
		}
		return null;
	}
	
	/// <summary>A field of the extension, or null when this version of the framework has none of that name.</summary>
	private static object? Read(DefModExtension extension, string name)
	{
		return extension.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(extension);
	}
	
	//// Public API
	
	public VanillaExpandedFramework(FactionDef faction)
	{
		// Sanity check
		DefModExtension? extension = FindExtension(faction);
		if (extension == null)
		{
			return;
		}
		
		// An empty list means no rule
		allowedBiomes = Read(extension, "allowedBiomes") is List<BiomeDef> { Count: > 0 } allowed ? allowed : null;
		disallowedBiomes = Read(extension, "disallowedBiomes") is List<BiomeDef> { Count: > 0 } disallowed ? disallowed : null;
		requiredHills = Read(extension, "requiredHillLevels") is List<Hilliness> { Count: > 0 } hills ? hills : null;
		IsRoadless = Read(extension, "neverConnectToRoads") is true;
	}
	
	/// <summary>Whether the faction has any rules about the land it settles.</summary>
	public bool HasLandRules => allowedBiomes != null || disallowedBiomes != null || requiredHills != null;
	
	/// <summary>Whether the rules let the faction settle on a tile.</summary>
	public bool Allows(Tile tile)
	{
		return (allowedBiomes == null || allowedBiomes.Contains(tile.PrimaryBiome))
			&& (disallowedBiomes == null || !disallowedBiomes.Contains(tile.PrimaryBiome))
			&& (requiredHills == null || requiredHills.Contains(tile.hilliness));
	}
}
