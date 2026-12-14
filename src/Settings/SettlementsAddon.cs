// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using Verse;
using Planetsmith;
using Planetsmith.Addons;
using PlanetsmithSettlements.Land;

namespace PlanetsmithSettlements.Settings;

/// <summary>What Planetsmith knows the addon by: its button, its settings for every planet and its map mode.</summary>
public sealed class SettlementsAddon : PlanetsmithAddon
{
	//// Constants
	
	/// <summary>The package id, which every save and preset files the settings under.</summary>
	public const string PACKAGE_ID = "aspctt.planetsmithaddonsettlements";
	
	//// References and State
	
	// The settings new planets start from, which the mod options change.
	private readonly GenerationSettings defaults;
	private readonly AddonMapMode[] mapModes = { new LandMapMode() };
	
	//// Private Functions
	
	// Planetsmith only ever holds what CreateSettings made, or a clone of it
	private GenerationSettings In(PlanetsmithWorldSettings world) => (GenerationSettings)world.ForAddon(this);
	
	//// Public API
	
	public SettlementsAddon(GenerationSettings defaults)
	{
		this.defaults = defaults;
	}
	
	public override string Id => PACKAGE_ID;
	
	public override string ButtonLabel => (Pending.IsSameAs(defaults) ? "PlanetsmithSettlements_OpenSettings" : "PlanetsmithSettlements_OpenSettingsAdjusted").Translate();
	
	/// <summary>The settings of the planet being set up.</summary>
	public GenerationSettings Pending => In(PlanetsmithWorldParameters.Pending);
	
	/// <summary>The settings to go by now: the current world's, or those of the planet being set up.</summary>
	public GenerationSettings Active => In(PlanetsmithWorldParameters.Active);
	
	public override IReadOnlyList<AddonMapMode> MapModes => mapModes;
	
	public override AddonWorldSettings CreateSettings() => defaults.Clone();
	
	public override void OpenSettings()
	{
		Find.WindowStack.Add(new Dialog_GenerationSettings(this));
	}
	
	/// <summary>Sets the planet being set up back to what new ones start from.</summary>
	public void ResetPending()
	{
		Pending.CopyFrom(defaults);
	}
}
