// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using HarmonyLib;
using RimWorld.Planet;
using Verse;
using PlanetsmithSettlements.Roads;
using PlanetsmithSettlements.Settlements;

namespace PlanetsmithSettlements.Patches;

/// <summary>
/// Opens and closes the choice of settlement tiles around the game's faction step. The step
/// itself always runs: other mods hang on to it, and it decides everything but the tiles.
/// </summary>
[HarmonyPatch(typeof(WorldGenStep_Factions), nameof(WorldGenStep_Factions.GenerateFresh))]
public static class Patch_WorldGenStep_Factions
{
	//// Event Wiring
	
	[HarmonyPrefix]
	public static void OnFactionsStarting(PlanetLayer layer)
	{
		// Sanity check
		if (!SettlementPlacement.IsWantedOn(layer))
		{
			return;
		}
		
		try
		{
			SettlementPlacement.Begin(layer, Find.World);
		}
		catch (Exception exception)
		{
			Log.Error($"[Planetsmith - Settlements Addon] Could not survey the land, so the game places the settlements by itself. {exception}");
		}
	}
	
	/// <summary>
	/// Runs even when the step fails, so a broken world never leaves its choices to the next. The
	/// land is only kept for roads that will use it: nothing else lets go of it again, and it holds
	/// on to the whole planet.
	/// </summary>
	[HarmonyFinalizer]
	public static void OnFactionsFinished(PlanetLayer layer)
	{
		SettlementPlacement? placement = SettlementPlacement.End();
		if (placement != null)
		{
			if (RoadGeneration.IsWantedOn(layer))
			{
				RoadGeneration.KeepLand(placement.Land);
			}
			Log.Message($"[Planetsmith - Settlements Addon] {placement.Describe()}");
		}
	}
}
