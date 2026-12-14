// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using Verse;

namespace PlanetsmithSettlements.Settings;

/// <summary>The addon's mod options, which are the settings every new planet starts from.</summary>
public class SettlementsModSettings : ModSettings
{
	//// References and State
	
	public readonly GenerationSettings Defaults = new();
	
	//// Event Wiring
	
	public override void ExposeData()
	{
		base.ExposeData();
		Defaults.ExposeData();
	}
}
