// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using HarmonyLib;
using RimWorld.Planet;
using Verse;
using PlanetsmithSettlements.Roads;

namespace PlanetsmithSettlements.Patches;

/// <summary>
/// Adds the ruins at the end of broken highways once the game has placed its own landmarks. Put
/// there any earlier, the game could place one of its own over them.
/// </summary>
[HarmonyPatch(typeof(WorldGenStep_Landmarks), nameof(WorldGenStep_Landmarks.GenerateFresh))]
public static class Patch_WorldGenStep_Landmarks
{
	//// Event Wiring
	
	[HarmonyPostfix]
	public static void OnLandmarksPlaced(PlanetLayer layer)
	{
		try
		{
			RoadGeneration.MarkRuins(layer);
		}
		catch (Exception exception)
		{
			Log.Error($"[Planetsmith - Settlements Addon] Could not put ruins at the end of the broken highways. {exception}");
		}
	}
}
