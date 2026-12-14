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
/// Lays the addon's roads instead of the game's. The step stays in place and only its work is
/// taken over: Worldbuilder and World Tech Level look for it by name.
/// </summary>
[HarmonyPatch(typeof(WorldGenStep_Roads), nameof(WorldGenStep_Roads.GenerateFresh))]
public static class Patch_WorldGenStep_Roads
{
	//// Event Wiring
	
	/// <summary>Returns whether the game is to lay its own roads, which it does when the addon's failed.</summary>
	[HarmonyPrefix]
	public static bool OnRoadsStarting(PlanetLayer layer)
	{
		// Sanity check
		if (!RoadGeneration.IsWantedOn(layer))
		{
			return true;
		}
		
		try
		{
			RoadGeneration.Run(layer, Find.World);
			return false;
		}
		catch (Exception exception)
		{
			Log.Error($"[Planetsmith - Settlements Addon] Could not lay the roads, so the game lays its own. {exception}");
			return true;
		}
	}
}
