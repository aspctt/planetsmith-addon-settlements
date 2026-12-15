// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Runtime.CompilerServices;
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
	//// Constants
	
	// A type only Planetsmith 2.3.0 and newer have, which everything here builds on.
	private const string PLANETSMITH_ADDONS_TYPE = "Planetsmith.Addons.PlanetsmithAddons";
	
	//// References and State
	
	// Null while Planetsmith is too old, since the settings are made of its types.
	private readonly SettlementsModSettings? settings;
	
	/// <summary>Whether Planetsmith is new enough for the addon. Without it the addon does nothing at all.</summary>
	public static bool IsPlanetsmithReady { get; private set; }
	
	/// <summary>
	/// The addon as Planetsmith knows it, which also hands out the settings to generate by. Set
	/// before any def or world exists, and only asked for by the patches, which are not applied
	/// while Planetsmith is too old.
	/// </summary>
	public static SettlementsAddon Addon { get; private set; } = null!;
	
	//// Private Functions
	
	/// <summary>
	/// Reads the settings and registers with Planetsmith. Kept out of the constructor, which
	/// would otherwise fail before it can check anything: the runtime loads the types a method
	/// names when it first runs that method.
	/// </summary>
	[MethodImpl(MethodImplOptions.NoInlining)]
	private SettlementsModSettings Register()
	{
		SettlementsModSettings loaded = GetSettings<SettlementsModSettings>();
		Addon = new SettlementsAddon(loaded.Defaults);
		PlanetsmithAddons.Register(Addon);
		return loaded;
	}
	
	/// <summary>The controls of the mod options, apart from the constructor for the same reason as Register.</summary>
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void DrawDefaults(Listing_Standard listing, SettlementsModSettings shown)
	{
		listing.Label("PlanetsmithSettlements_DefaultsNote".Translate());
		listing.GapLine(12f);
		SettingsPanel.Draw(listing, shown.Defaults);
		
		// Draw the reset button
		listing.GapLine(16f);
		if (listing.ButtonText("PlanetsmithSettlements_ResetDefaults".Translate()))
		{
			shown.Defaults.CopyFrom(new GenerationSettings());
		}
	}
	
	//// Public API
	
	public SettlementsMod(ModContentPack content) : base(content)
	{
		// Sanity check
		// An older Planetsmith would otherwise fail to load the addon's types with an error that
		// names none of this.
		if (GenTypes.GetTypeInAnyAssembly(PLANETSMITH_ADDONS_TYPE) == null)
		{
			Log.Error("[Planetsmith - Settlements Addon] Needs Planetsmith 2.3.0 or newer, so it does nothing until Planetsmith is updated.");
			return;
		}
		
		settings = Register();
		IsPlanetsmithReady = true;
	}
	
	//// Event Wiring
	
	public override string SettingsCategory() => "Planetsmith - Settlements Addon";
	
	public override void DoSettingsWindowContents(Rect inRect)
	{
		Listing_Standard listing = new();
		listing.Begin(inRect);
		if (settings != null)
		{
			DrawDefaults(listing, settings);
		}
		else
		{
			listing.Label("PlanetsmithSettlements_NeedsNewerPlanetsmith".Translate());
		}
		listing.End();
	}
}
