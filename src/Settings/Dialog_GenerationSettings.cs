// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using UnityEngine;
using Verse;
using Planetsmith.UI;

namespace PlanetsmithSettlements.Settings;

/// <summary>The settlements and roads of the planet about to be made, opened from Planetsmith's window.</summary>
public class Dialog_GenerationSettings : PlanetsmithDialog
{
	//// References and State
	
	private readonly SettlementsAddon addon;
	
	public override Vector2 InitialSize => new(640f, 440f);
	
	//// Public API
	
	public Dialog_GenerationSettings(SettlementsAddon addon)
	{
		this.addon = addon;
	}
	
	//// Event Wiring
	
	public override void DoWindowContents(Rect inRect)
	{
		// Draw the title and explanation
		Listing_Standard listing = new();
		listing.Begin(inRect);
		Text.Font = GameFont.Medium;
		listing.Label("PlanetsmithSettlements_SettingsTitle".Translate());
		Text.Font = GameFont.Small;
		listing.Gap(4f);
		listing.Label("PlanetsmithSettlements_SettingsIntro".Translate());
		listing.GapLine(12f);
		
		SettingsPanel.Draw(listing, addon.Pending);
		
		// Draw the reset button
		listing.GapLine(16f);
		if (listing.ButtonText("PlanetsmithSettlements_ResetToModDefaults".Translate()))
		{
			addon.ResetPending();
		}
		listing.End();
	}
}
