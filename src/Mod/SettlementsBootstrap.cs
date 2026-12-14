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
		Harmony harmony = new(HARMONY_ID);
		harmony.PatchAll(Assembly.GetExecutingAssembly());
		Log.Message("[Planetsmith - Settlements Addon] Loaded and patched.");
	}
}
