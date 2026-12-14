// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld;
using Verse;
using PlanetsmithSettlements.Roads;
using PlanetsmithSettlements.Settlements;

namespace PlanetsmithSettlements;

/// <summary>
/// Where a kind of faction settles. Every faction gets the recipe that fits it most closely:
/// one that names it, then one for its category, then one for its role, then one for its tech
/// level alone. Mods and players can add recipes or patch these. Of two that fit equally well the
/// one loaded last is taken.
///
/// Factions and categories are plain names rather than references, so a recipe for a mod that
/// is not there does no harm. Other mods' XML names this class, so it has to stay where it is.
/// </summary>
public class SettlementRecipeDef : Def
{
	//// Constants
	
	// How closely a recipe fits, by what it asks for. A recipe that does not fit gets none.
	private const int NO_FIT = 0;
	private const int TECH_LEVEL_FIT = 1;
	private const int ROLE_FIT = 2;
	private const int CATEGORY_FIT = 3;
	private const int FACTION_FIT = 4;
	
	//// References and State
	
	// Who it is for. Everything left empty fits anybody.
	public List<string> factions = new();
	public List<string> categories = new();
	public List<FactionRole> roles = new();
	public TechLevel minTechLevel = TechLevel.Undefined;
	public TechLevel maxTechLevel = TechLevel.Archotech;
	
	// How much of the faction settles on each kind of land.
	public List<LandShare> lands = new();
	
	// The mean temperatures over the year the faction puts up with, and the ones it likes. Genes
	// that keep people warm or cool move them.
	public FloatRange bearableTemperature = new(-10f, 34f);
	public FloatRange likedTemperature = new(6f, 25f);
	
	// How far the faction spreads from its home region, 1 for an ordinary one.
	public float homeWidth = 1f;
	
	// The greatest road it keeps up to its own towns. Greater ones may still pass through.
	public RoadTier bestRoad = RoadTier.Highway;
	
	//// Public API
	
	/// <summary>How closely this recipe fits a faction, higher for a closer fit and 0 for none.</summary>
	public int FitFor(FactionDef faction, FactionRole role)
	{
		if (faction.techLevel < minTechLevel || faction.techLevel > maxTechLevel)
		{
			return NO_FIT;
		}
		if (factions.Count > 0)
		{
			return factions.Contains(faction.defName) ? FACTION_FIT : NO_FIT;
		}
		if (categories.Count > 0)
		{
			return categories.Contains(faction.categoryTag ?? "") ? CATEGORY_FIT : NO_FIT;
		}
		if (roles.Count > 0)
		{
			return roles.Contains(role) ? ROLE_FIT : NO_FIT;
		}
		return TECH_LEVEL_FIT;
	}
	
	//// Event Wiring
	
	public override IEnumerable<string> ConfigErrors()
	{
		foreach (string error in base.ConfigErrors())
		{
			yield return error;
		}
		if (lands.Count == 0)
		{
			yield return "has no lands, so nobody following it could settle anywhere";
		}
	}
}
