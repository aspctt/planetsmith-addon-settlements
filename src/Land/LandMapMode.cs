// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Planetsmith.Addons;
using Planetsmith.Overlay;

namespace PlanetsmithSettlements.Land;

/// <summary>
/// The map mode that shows what each tile has to offer a settlement, by the reason people would
/// most likely have to live there. Surveyed afresh from the tiles, so it works on any planet
/// and in any save.
/// </summary>
public sealed class LandMapMode : AddonMapMode
{
	//// Types
	
	/// <summary>How a kind of land is shown: its colour, its name, and how much of it a tile needs to count as that.</summary>
	private readonly record struct Look(LandKind Kind, Color32 Color, string LabelKey, float Least);
	
	//// Constants
	
	// Tried from the top, the first a tile has enough of is what it shows. Water comes first, as
	// it is rare and draws the most people, then land only some would pick, and the land for
	// everybody last. Going by the highest value instead hid most rivers under their farmland.
	private static readonly Look[] LOOKS =
	{
		new(LandKind.River, new Color32(60, 130, 255, 255), "PlanetsmithSettlements_LandRiver", 0.3f),
		new(LandKind.Shore, new Color32(70, 215, 235, 255), "PlanetsmithSettlements_LandShore", 0.2f),
		new(LandKind.Pollution, new Color32(205, 60, 205, 255), "PlanetsmithSettlements_LandPollution", 0.25f),
		new(LandKind.Swamp, new Color32(125, 85, 190, 255), "PlanetsmithSettlements_LandSwamp", 0.9f),
		new(LandKind.Mountains, new Color32(120, 95, 80, 255), "PlanetsmithSettlements_LandMountains", 0.6f),
		new(LandKind.Stronghold, new Color32(225, 90, 60, 255), "PlanetsmithSettlements_LandStronghold", 0.5f),
		new(LandKind.Desert, new Color32(245, 205, 110, 255), "PlanetsmithSettlements_LandDesert", 0.3f),
		new(LandKind.Farmland, new Color32(80, 190, 60, 255), "PlanetsmithSettlements_LandFarmland", 0.45f),
		new(LandKind.Pasture, new Color32(190, 225, 90, 255), "PlanetsmithSettlements_LandPasture", 0.45f),
		new(LandKind.Cold, new Color32(190, 220, 245, 255), "PlanetsmithSettlements_LandCold", 0.4f),
		new(LandKind.Forest, new Color32(25, 110, 70, 255), "PlanetsmithSettlements_LandForest", 0.5f),
	};
	
	// Land that is nothing in particular, and land nobody can settle.
	private static readonly Color32 POOR_LAND = new(150, 150, 135, 255);
	private static readonly Color32 NO_LAND = new(60, 60, 65, 255);
	
	// What a tile shows that is no kind of land in particular, or no land anybody can live on.
	private const byte POOR = 254;
	private const byte NONE = 255;
	
	//// References and State
	
	// What each tile shows, as a place in LOOKS. A byte a tile rather than the survey, which is a
	// hundred times the size and would stay in memory after the mode is switched off.
	private byte[] shown = Array.Empty<byte>();
	
	//// Public API
	
	public override string Label => "PlanetsmithSettlements_MapModeLand".Translate();
	
	public override void BeginBuild(PlanetLayer layer)
	{
		LandSurvey survey = new WorldLand(layer).Survey;
		shown = new byte[layer.TilesCount];
		for (int tileId = 0; tileId < shown.Length; tileId++)
		{
			shown[tileId] = survey.Appeal[tileId] <= 0f ? NONE : POOR;
			for (int look = 0; look < LOOKS.Length && shown[tileId] == POOR; look++)
			{
				if (survey.ValueOf(LOOKS[look].Kind, tileId) >= LOOKS[look].Least)
				{
					shown[tileId] = (byte)look;
				}
			}
		}
	}
	
	public override Color32? ColorFor(int tileIndex, Tile tile)
	{
		// Sanity check
		if (tile.WaterCovered || tileIndex >= shown.Length)
		{
			return null;
		}
		
		return shown[tileIndex] switch
		{
			NONE => NO_LAND,
			POOR => POOR_LAND,
			_ => LOOKS[shown[tileIndex]].Color,
		};
	}
	
	public override void AddLegendRows(List<LegendRow> rows)
	{
		foreach (Look look in LOOKS)
		{
			rows.Add(new LegendRow(look.Color, look.LabelKey.Translate()));
		}
		rows.Add(new LegendRow(POOR_LAND, "PlanetsmithSettlements_LandPoor".Translate()));
		rows.Add(new LegendRow(NO_LAND, "PlanetsmithSettlements_LandNone".Translate()));
	}
}
