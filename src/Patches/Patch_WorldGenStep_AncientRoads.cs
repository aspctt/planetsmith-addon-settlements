// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using HarmonyLib;
using RimWorld.Planet;
using PlanetsmithSettlements.Roads;

namespace PlanetsmithSettlements.Patches;

/// <summary>
/// Leaves out the game's ancient roads. They are laid before there is a single settlement, between
/// places nobody can see, and the highways take their part.
/// </summary>
[HarmonyPatch]
public static class Patch_WorldGenStep_AncientRoads
{
	//// Event Wiring
	
	/// <summary>The places the ancient roads run between, which nothing else asks for.</summary>
	[HarmonyPrefix]
	[HarmonyPatch(typeof(WorldGenStep_AncientSites), nameof(WorldGenStep_AncientSites.GenerateFresh))]
	public static bool OnAncientSitesStarting(PlanetLayer layer) => !RoadGeneration.IsWantedOn(layer);
	
	[HarmonyPrefix]
	[HarmonyPatch(typeof(WorldGenStep_AncientRoads), nameof(WorldGenStep_AncientRoads.GenerateFresh))]
	public static bool OnAncientRoadsStarting(PlanetLayer layer) => !RoadGeneration.IsWantedOn(layer);
}
