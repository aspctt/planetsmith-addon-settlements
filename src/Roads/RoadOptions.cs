// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

namespace PlanetsmithSettlements.Roads;

/// <summary>
/// What the player asked of a planet's roads: how many there are next to the usual, how many of
/// the highways and the asphalt among them, how many highways are broken out of those that could
/// be, and whether there are railways.
/// </summary>
public sealed record RoadOptions(float Density, float GreatRoadDensity, float BrokenHighwayShare, bool HasRailways);
