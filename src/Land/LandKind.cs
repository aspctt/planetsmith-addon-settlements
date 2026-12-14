// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

namespace PlanetsmithSettlements.Land;

/// <summary>
/// A reason to settle somewhere. Every town is there for one of them, drawn before the place
/// is, and a faction's recipe says how often each comes up.
/// </summary>
public enum LandKind
{
	/// <summary>On a river, the larger the better, and best where two meet.</summary>
	River,
	
	/// <summary>By the sea or a lake, best in a bay or at a river's mouth.</summary>
	Shore,
	
	/// <summary>Warm, wet and flat enough to grow food.</summary>
	Farmland,
	
	/// <summary>Open country that feeds herds.</summary>
	Pasture,
	
	/// <summary>A foot of the mountains that is easy to hold.</summary>
	Stronghold,
	
	/// <summary>Swamps and bogs.</summary>
	Swamp,
	
	/// <summary>Deserts and the dry land around them.</summary>
	Desert,
	
	/// <summary>Cold land where something still grows.</summary>
	Cold,
	
	/// <summary>Under trees.</summary>
	Forest,
	
	/// <summary>In the mountains themselves.</summary>
	Mountains,
	
	/// <summary>Polluted ground.</summary>
	Pollution,
	
	/// <summary>Anywhere people can live.</summary>
	Anywhere,
}
