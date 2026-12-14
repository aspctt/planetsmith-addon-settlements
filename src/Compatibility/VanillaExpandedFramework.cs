// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Reflection;
using RimWorld;
using Verse;

namespace PlanetsmithSettlements.Compatibility;

/// <summary>
/// Reads what Vanilla Expanded Framework lets mods say about a faction's land. Its rules about
/// where towns may go keep working by themselves, since the game's own search still runs. The
/// one about roads hangs on a method of the game's road step, which the addon replaces.
/// </summary>
public static class VanillaExpandedFramework
{
	//// Constants
	
	private const string EXTENSION_TYPE = "VEF.Factions.FactionDefExtension";
	private const string ROADLESS_FIELD = "neverConnectToRoads";
	
	//// Public API
	
	/// <summary>Whether a faction's towns are never to be joined to a road, as insect hives are not.</summary>
	public static bool IsRoadless(FactionDef faction)
	{
		// Sanity check
		if (faction.modExtensions == null)
		{
			return false;
		}
		
		// Found by name, so the addon needs no reference to a mod most players may not have
		foreach (DefModExtension extension in faction.modExtensions)
		{
			if (extension.GetType().FullName != EXTENSION_TYPE)
			{
				continue;
			}
			FieldInfo? field = extension.GetType().GetField(ROADLESS_FIELD, BindingFlags.Instance | BindingFlags.Public);
			if (field?.GetValue(extension) is true)
			{
				return true;
			}
		}
		return false;
	}
}
