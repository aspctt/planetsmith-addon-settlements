// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld;

namespace PlanetsmithSettlements.Settlements;

//// Types

/// <summary>How a faction gets on with the rest of the planet, as far as towns and roads go.</summary>
public enum FactionRole
{
	/// <summary>Trades with others, at least now and then.</summary>
	Ordinary,
	
	/// <summary>Lives off robbing others, and builds little.</summary>
	Raider,
	
	/// <summary>Always at war with everybody, but organised enough to build for itself.</summary>
	Enemy,
}

/// <summary>
/// Tells the roles apart from what a faction's def says. Tech level is no help with raiders:
/// the game's own pirates count as spacers, the same as a modded army in powered armour.
/// </summary>
public static class FactionRoles
{
	//// Constants
	
	private const string RAIDER_MEME = "Raider";
	private const string PIRATE_BACKSTORIES = "Pirate";
	
	//// Private Functions
	
	/// <summary>Whether most of a faction's people grew up as pirates.</summary>
	private static bool IsMostlyPirates(FactionDef faction)
	{
		// Sanity check
		if (faction.backstoryFilters == null)
		{
			return false;
		}
		
		float pirates = 0f;
		float everybody = 0f;
		foreach (BackstoryCategoryFilter filter in faction.backstoryFilters)
		{
			everybody += filter.commonality;
			if (filter.categories != null && filter.categories.Contains(PIRATE_BACKSTORIES))
			{
				pirates += filter.commonality;
			}
		}
		return pirates > everybody / 2f;
	}
	
	private static bool RequiresRaiding(FactionDef faction)
	{
		List<MemeDef>? memes = faction.requiredMemes;
		if (memes == null)
		{
			return false;
		}
		foreach (MemeDef meme in memes)
		{
			if (meme.defName == RAIDER_MEME)
			{
				return true;
			}
		}
		return false;
	}
	
	//// Public API
	
	public static FactionRole RoleOf(FactionDef faction)
	{
		if (RequiresRaiding(faction) || IsMostlyPirates(faction))
		{
			return FactionRole.Raider;
		}
		return faction.permanentEnemy ? FactionRole.Enemy : FactionRole.Ordinary;
	}
}
