// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithSettlements.Compatibility;

/// <summary>
/// Reads what Worldbuilder has to say about roads. It works the two road sliders of its world
/// creation page into the game's own road steps, which the addon's network takes the place of, so
/// without this they would do nothing. And its presets can bring settlements of their own, which
/// it only puts in once the whole world is made, long after the roads.
/// </summary>
public static class Worldbuilder
{
	//// Constants
	
	private const BindingFlags PUBLIC_STATIC = BindingFlags.Static | BindingFlags.Public;
	private const BindingFlags PUBLIC_INSTANCE = BindingFlags.Instance | BindingFlags.Public;
	
	private const string GENERATION_HOLDER_TYPE = "Worldbuilder.World_ExposeData_Patch";
	private const string GENERATION_FIELD = "worldGenerationData";
	private const string SETTLEMENT_ROADS_FIELD = "factionRoadDensity";
	private const string ANCIENT_ROADS_FIELD = "ancientRoadDensity";
	
	private const string PRESETS_TYPE = "Worldbuilder.WorldPresetManager";
	private const string PRESET_PROPERTY = "CurrentlyLoadedPreset";
	private const string HAS_TOWNS_FIELD = "saveBases";
	private const string TOWNS_FIELD = "savedSettlementsData";
	private const string TOWN_TILE_FIELD = "tileID";
	private const string TOWN_FACTION_FIELD = "faction";
	
	private const int ERROR_KEY = 0x5e7701;
	
	//// Private Functions
	
	private static object? Read(object? holder, string field) => holder?.GetType().GetField(field, PUBLIC_INSTANCE)?.GetValue(holder);
	
	private static float ReadSlider(string field)
	{
		object? data = GenTypes.GetTypeInAnyAssembly(GENERATION_HOLDER_TYPE)?.GetField(GENERATION_FIELD, PUBLIC_STATIC)?.GetValue(null);
		return Read(data, field) is float density ? density : 1f;
	}
	
	//// Public API
	
	public static bool IsLoaded => GenTypes.GetTypeInAnyAssembly(PRESETS_TYPE) != null;
	
	/// <summary>How many roads between settlements there are to be, 1 for as many as usual and 0 for none.</summary>
	public static float SettlementRoadDensity => ReadSlider(SETTLEMENT_ROADS_FIELD);
	
	/// <summary>How many ancient roads there are to be, which are the highways and the asphalt.</summary>
	public static float AncientRoadDensity => ReadSlider(ANCIENT_ROADS_FIELD);
	
	/// <summary>
	/// The settlements a preset will put in place of the ones on the world, or null when there is no
	/// such preset. It finds the faction of each by its kind, the first there is, and leaves out
	/// those whose faction this world does not have and those on tiles the layer has not got, as a
	/// preset made on a larger planet would bring.
	/// </summary>
	public static List<(PlanetTile Tile, Faction Faction)>? PresetTowns(PlanetLayer layer)
	{
		// Sanity check
		object? preset = GenTypes.GetTypeInAnyAssembly(PRESETS_TYPE)?.GetProperty(PRESET_PROPERTY, PUBLIC_STATIC)?.GetValue(null);
		if (Read(preset, HAS_TOWNS_FIELD) is not true || Read(preset, TOWNS_FIELD) is not IEnumerable saved)
		{
			return null;
		}
		
		List<(PlanetTile, Faction)> towns = new();
		int listed = 0;
		foreach (object town in saved)
		{
			object? def = Read(town, TOWN_FACTION_FIELD);
			bool IsItsFaction(Faction faction) => faction.def == def && !faction.IsPlayer;
			listed++;
			if (Read(town, TOWN_TILE_FIELD) is PlanetTile { Valid: true } tile && tile.tileId < layer.TilesCount && Find.FactionManager.AllFactionsListForReading.Find(IsItsFaction) is { } owner)
			{
				towns.Add((tile, owner));
			}
		}
		
		// Say so when Worldbuilder keeps its settlements in some other way by now
		// An error, since a test run then fails on it and a player has something to report.
		if (listed > 0 && towns.Count == 0)
		{
			Log.ErrorOnce($"[Planetsmith - Settlements Addon] None of the {listed} settlements of the Worldbuilder preset could be read, so they get no roads.", ERROR_KEY);
		}
		return towns;
	}
}
