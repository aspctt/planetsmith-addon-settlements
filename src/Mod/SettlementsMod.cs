// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using UnityEngine;
using Verse;
using Planetsmith.Addons;
using PlanetsmithSettlements.Settings;

namespace PlanetsmithSettlements;

/// <summary>
/// The addon's entry point, made once while the game loads. It registers with Planetsmith and
/// shows the mod options. The game files those under this class's name, so it may not change.
/// </summary>
public class SettlementsMod : Verse.Mod
{
	//// References and State
	
	private readonly SettlementsModSettings settings;
	
	/// <summary>The addon as Planetsmith knows it, which also hands out the settings to generate by.</summary>
	public static SettlementsAddon Addon { get; private set; } = null!;
	
	//// Public API
	
	public SettlementsMod(ModContentPack content) : base(content)
	{
		settings = GetSettings<SettlementsModSettings>();
		Addon = new SettlementsAddon(settings.Defaults);
		PlanetsmithAddons.Register(Addon);
	}
	
	//// Event Wiring
	
	public override string SettingsCategory() => "Planetsmith - Settlements Addon";
	
	public override void DoSettingsWindowContents(Rect inRect)
	{
		// Draw the defaults
		Listing_Standard listing = new();
		listing.Begin(inRect);
		listing.Label("PlanetsmithSettlements_DefaultsNote".Translate());
		listing.GapLine(12f);
		SettingsPanel.Draw(listing, settings.Defaults);
		
		// Draw the reset button
		listing.GapLine(16f);
		if (listing.ButtonText("PlanetsmithSettlements_ResetDefaults".Translate()))
		{
			settings.Defaults.CopyFrom(new GenerationSettings());
		}
		listing.End();
	}
}
