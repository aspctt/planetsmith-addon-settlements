// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using RimWorld.Planet;
using PlanetsmithSettlements.Tiles;

namespace PlanetsmithSettlements.Land;

/// <summary>
/// One layer's tiles and what they offer, made once for the settlements and used again for the
/// roads. Rivers, hills and biomes are all final by the time either asks.
/// </summary>
public sealed class WorldLand
{
	//// References and State
	
	private readonly PlanetLayer layer;
	
	public readonly TileGraph Graph;
	public readonly LandSurvey Survey;
	
	//// Public API
	
	public WorldLand(PlanetLayer layer)
	{
		this.layer = layer;
		Graph = new TileGraph(layer);
		Survey = new LandSurvey(layer, Graph);
	}
	
	/// <summary>Whether this was made from the layer asked about, rather than from another world's.</summary>
	public bool IsOf(PlanetLayer other) => layer == other;
}
