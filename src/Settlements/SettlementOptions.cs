// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

namespace PlanetsmithSettlements.Settlements;

/// <summary>
/// What the player asked of a planet's settlements: how closely factions keep to their home
/// regions, from 0 to 1, and how much of the harsh land gets settled next to the usual.
/// </summary>
public sealed record SettlementOptions(float Gathering, float HarshLand);
