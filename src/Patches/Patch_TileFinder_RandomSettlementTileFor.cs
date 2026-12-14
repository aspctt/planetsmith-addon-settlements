// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using PlanetsmithSettlements.Settlements;

namespace PlanetsmithSettlements.Patches;

/// <summary>
/// Narrows down which tiles the game may settle a faction on while a world is being made.
///
/// The game's method runs as ever and only gets a stricter test to ask. Vanilla Expanded
/// Framework and others patch the inside of it for rules of their own, which a method that
/// picked the tile itself would pass by.
/// </summary>
[HarmonyPatch(typeof(TileFinder), nameof(TileFinder.RandomSettlementTileFor), typeof(PlanetLayer), typeof(Faction), typeof(bool), typeof(Predicate<PlanetTile>))]
public static class Patch_TileFinder_RandomSettlementTileFor
{
	//// Event Wiring
	
	[HarmonyPrefix]
	public static void OnTileWanted(PlanetLayer layer, Faction faction, ref Predicate<PlanetTile>? extraValidator, out SettlementChoice? __state)
	{
		__state = null;
		try
		{
			__state = SettlementPlacement.Current?.Choose(layer, faction);
		}
		catch (Exception exception)
		{
			Log.ErrorOnce($"[Planetsmith - Settlements Addon] Could not choose land for {faction}, so the game settles it by itself. {exception}", 1387203114);
		}
		if (__state == null)
		{
			return;
		}
		
		// Ask whoever else had a say first
		SettlementChoice choice = __state;
		Predicate<PlanetTile>? otherValidator = extraValidator;
		bool IsWanted(PlanetTile tile) => (otherValidator == null || otherValidator(tile)) && choice.Accepts(tile.tileId);
		extraValidator = IsWanted;
	}
	
	/// <summary>Last among the postfixes, since Vehicle Framework may move a town to the water next to it.</summary>
	[HarmonyPostfix]
	[HarmonyPriority(Priority.Last)]
	public static void OnTileFound(PlanetTile __result, SettlementChoice? __state)
	{
		if (__state != null)
		{
			SettlementPlacement.Current?.Settle(__state, __result.tileId);
		}
	}
}
