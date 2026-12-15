// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Reflection;
using HarmonyLib;
using Verse;

namespace PlanetsmithSettlements;

/// <summary>Applies the addon's patches once the game has loaded every mod's defs and assemblies.</summary>
[StaticConstructorOnStartup]
public static class SettlementsBootstrap
{
	//// Constants
	
	private const string HARMONY_ID = "aspctt.planetsmithaddonsettlements";
	
	//// Event Wiring
	
	static SettlementsBootstrap()
	{
		// Sanity check
		// The patches all reach for Planetsmith's newer types, and the mod has said why it waits.
		if (!SettlementsMod.IsPlanetsmithReady)
		{
			return;
		}
		
		Harmony harmony = new(HARMONY_ID);
		harmony.PatchAll(Assembly.GetExecutingAssembly());
		Log.Message("[Planetsmith - Settlements Addon] Loaded and patched.");
	}
}
