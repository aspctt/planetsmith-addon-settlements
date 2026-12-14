// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using Verse;
using PlanetsmithSettlements.Settlements;

namespace PlanetsmithSettlements;

/// <summary>
/// Land that people of one kind are drawn to whatever faction they form: impids to the desert,
/// wasters to polluted ground, tunnelers into the mountains. It takes over a part of the
/// faction's recipe, the larger the more of its people are of that kind.
///
/// Xenotypes, memes and factions are plain names for the same reason as in a recipe, and this
/// class has to stay where it is for the same reason too.
/// </summary>
public class SignatureLandDef : Def
{
	//// References and State
	
	// Who it is for, by any one of these.
	public List<string> xenotypes = new();
	public List<string> memes = new();
	public List<string> factions = new();
	
	// The part of the recipe it takes over for a faction made up of nobody else.
	public float share = 0.5f;
	public List<LandShare> lands = new();
	
	//// Event Wiring
	
	public override IEnumerable<string> ConfigErrors()
	{
		foreach (string error in base.ConfigErrors())
		{
			yield return error;
		}
		if (lands.Count == 0)
		{
			yield return "has no lands, so it would only take shares away";
		}
	}
}
