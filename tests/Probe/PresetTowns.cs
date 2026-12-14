// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections;
using System.Reflection;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithSettlements.Probe;

/// <summary>
/// Fills the test preset for Worldbuilder with every second settlement of the world at hand, as
/// saving a preset in its window does with all of them. The next world made from that preset gets
/// them in place of its own, so roads to anywhere else would end in the wild.
/// </summary>
public static class PresetTowns
{
	//// Constants
	
	private const string PRESET_NAME = "Settlements Test Preset";
	
	//// Private Functions
	
	private static FieldInfo FieldOf(Type type, string name)
	{
		return type.GetField(name, BindingFlags.Instance | BindingFlags.Public) ?? throw new MissingFieldException(type.FullName, name);
	}
	
	//// Public API
	
	/// <summary>Does nothing without Worldbuilder.</summary>
	public static void Fill()
	{
		// Sanity check
		MethodInfo? findPreset = GenTypes.GetTypeInAnyAssembly("Worldbuilder.WorldPresetManager")?.GetMethod("GetPreset", BindingFlags.Static | BindingFlags.Public);
		if (findPreset?.Invoke(null, new object[] { PRESET_NAME }) is not { } preset)
		{
			return;
		}
		
		// Write them into the preset
		FieldInfo townsField = FieldOf(preset.GetType(), "savedSettlementsData");
		Type townType = townsField.FieldType.GetGenericArguments()[0];
		IList towns = (IList)(Activator.CreateInstance(townsField.FieldType) ?? throw new MissingMethodException(townsField.FieldType.FullName, ".ctor"));
		bool isNext = true;
		foreach (Settlement settlement in Find.WorldObjects.Settlements)
		{
			if (isNext && settlement.Faction != null && settlement.Tile.Layer.IsRootSurface)
			{
				object town = Activator.CreateInstance(townType) ?? throw new MissingMethodException(townType.FullName, ".ctor");
				FieldOf(townType, "tileID").SetValue(town, settlement.Tile);
				FieldOf(townType, "faction").SetValue(town, settlement.Faction.def);
				FieldOf(townType, "name").SetValue(town, settlement.Name);
				towns.Add(town);
			}
			isNext = !isNext;
		}
		townsField.SetValue(preset, towns);
		FieldOf(preset.GetType(), "saveBases").SetValue(preset, true);
	}
}
