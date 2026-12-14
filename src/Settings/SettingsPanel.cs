// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using UnityEngine;
using Verse;
using PlanetsmithSettlements.Compatibility;
using PlanetsmithSettlements.Roads;

namespace PlanetsmithSettlements.Settings;

/// <summary>The controls for one set of settings, drawn alike for a single planet and for the defaults in the mod options.</summary>
public static class SettingsPanel
{
	//// Constants
	
	private const float ROW_HEIGHT = 28f;
	private const float STEP = 0.05f;
	
	// How far the controls that belong to a switch stand in from it.
	private const float INDENT = 24f;
	
	private static readonly Color NOTE_COLOR = new(1f, 0.85f, 0.4f, 0.8f);
	
	//// Private Functions
	
	/// <summary>A slider under the label of its value in percent, explained under the mouse.</summary>
	private static void DrawSlider(Listing_Standard listing, string label, string tooltip, ref float value, float least, float most)
	{
		Rect row = listing.GetRect(ROW_HEIGHT);
		row.xMin += INDENT;
		TooltipHandler.TipRegion(row, tooltip);
		Widgets.DrawHighlightIfMouseover(row);
		Widgets.Label(row.LeftPart(0.52f), $"{label}: {value:P0}");
		value = Widgets.HorizontalSlider(row.RightPart(0.46f).ContractedBy(0f, 4f), value, least, most, roundTo: STEP);
	}
	
	private static void DrawNote(Listing_Standard listing, string text)
	{
		GUI.color = NOTE_COLOR;
		Text.Font = GameFont.Tiny;
		listing.Label(text);
		Text.Font = GameFont.Small;
		GUI.color = Color.white;
	}
	
	//// Public API
	
	/// <summary>Draws the controls and writes what the player changes into the settings.</summary>
	public static void Draw(Listing_Standard listing, GenerationSettings settings)
	{
		// Settlements
		listing.CheckboxLabeled("PlanetsmithSettlements_PlaceSettlements".Translate(), ref settings.isPlacingSettlements, "PlanetsmithSettlements_PlaceSettlementsTip".Translate());
		if (settings.isPlacingSettlements)
		{
			DrawSlider(listing, "PlanetsmithSettlements_Gathering".Translate(), "PlanetsmithSettlements_GatheringTip".Translate(), ref settings.gathering, 0f, 1f);
			DrawSlider(listing, "PlanetsmithSettlements_HarshLand".Translate(), "PlanetsmithSettlements_HarshLandTip".Translate(), ref settings.harshLand, 0f, GenerationSettings.MOST_HARSH_LAND);
		}
		
		// Roads
		listing.Gap(12f);
		listing.CheckboxLabeled("PlanetsmithSettlements_LayRoads".Translate(), ref settings.isLayingRoads, "PlanetsmithSettlements_LayRoadsTip".Translate());
		if (!settings.isLayingRoads)
		{
			return;
		}
		DrawSlider(listing, "PlanetsmithSettlements_RoadDensity".Translate(), "PlanetsmithSettlements_RoadDensityTip".Translate(), ref settings.roadDensity, GenerationSettings.LEAST_ROAD_DENSITY, GenerationSettings.MOST_ROAD_DENSITY);
		DrawSlider(listing, "PlanetsmithSettlements_BrokenHighways".Translate(), "PlanetsmithSettlements_BrokenHighwaysTip".Translate(), ref settings.brokenHighways, 0f, 1f);
		if (RoadKinds.IsAnyRailInstalled)
		{
			listing.CheckboxLabeled("PlanetsmithSettlements_LayRailways".Translate(), ref settings.isLayingRailways, INDENT);
		}
		if (Worldbuilder.IsLoaded)
		{
			DrawNote(listing, "PlanetsmithSettlements_WorldbuilderNote".Translate());
		}
	}
}
