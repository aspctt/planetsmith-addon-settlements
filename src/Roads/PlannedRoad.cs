// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

namespace PlanetsmithSettlements.Roads;

/// <summary>A road from one tile to the next.</summary>
public readonly record struct PlannedRoad(int First, int Second, RoadTier Tier);
