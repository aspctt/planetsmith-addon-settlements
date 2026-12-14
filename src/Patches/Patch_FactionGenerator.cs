// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using PlanetsmithSettlements.Settlements;

namespace PlanetsmithSettlements.Patches;

/// <summary>
/// Keeps a seed giving the same factions and the same number of settlements.
///
/// The game draws everything in its faction step from one run of random numbers. Making a leader
/// does not always use up as many of them, even from the same seed, so now and then every faction
/// after it came out with another ideology, and every town somewhere else. The numbers start
/// afresh at each of these points instead.
/// </summary>
[HarmonyPatch]
public static class Patch_FactionGenerator
{
	//// Event Wiring
	
	/// <summary>Before a faction is made, its ideology first of all.</summary>
	[HarmonyPrefix]
	[HarmonyPatch(typeof(FactionGenerator), nameof(FactionGenerator.NewGeneratedFaction), typeof(PlanetLayer), typeof(FactionGeneratorParms))]
	public static void OnFactionStarting(PlanetLayer layer)
	{
		if (layer.IsRootSurface)
		{
			SettlementPlacement.Current?.SteadyFaction();
		}
	}
	
	/// <summary>Once all of them are made, right before the game draws how many more settlements there will be.</summary>
	[HarmonyPostfix]
	[HarmonyPatch(typeof(FactionGenerator), "InitializeFactions")]
	public static void OnFactionsMade(PlanetLayer layer)
	{
		if (layer.IsRootSurface)
		{
			SettlementPlacement.Current?.SteadyTownCount();
		}
	}
}
