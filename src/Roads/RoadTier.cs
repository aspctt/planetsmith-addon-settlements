// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

namespace PlanetsmithSettlements.Roads;

/// <summary>The kinds of road the network is made of, from the least to the greatest, with rails apart from them.</summary>
public enum RoadTier
{
	Path,
	Dirt,
	Stone,
	Asphalt,
	Highway,
	Rail,
}
