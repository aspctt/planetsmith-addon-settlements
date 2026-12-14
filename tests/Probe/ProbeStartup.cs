// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using Planetsmith.TestRunner;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithSettlements.Probe;

/// <summary>
/// Adds the probe's measurements to the reports of Planetsmith's test runner. The runner only
/// raises its events in a test run, so nothing happens in an ordinary game. It queues its run
/// behind the rest of loading, so every static constructor, this one included, is done before
/// the first world.
/// </summary>
[StaticConstructorOnStartup]
public static class ProbeStartup
{
	//// Event Wiring
	
	private static void OnWorldMeasured(World world, WorldReport report)
	{
		WorldSurvey survey = new(world);
		report.sections.Add(new SettlementSection(survey));
		report.sections.Add(new RoadSection(survey));
		report.sections.Add(new TravelSection(survey));
		PresetTowns.Fill();
	}
	
	private static void OnWorldReloaded(World world, WorldReport report)
	{
		report.sections.Add(new ReloadSection(report, new WorldSurvey(world)));
	}
	
	static ProbeStartup()
	{
		TestRun.WorldMeasured += OnWorldMeasured;
		WorldRoundTrip.WorldReloaded += OnWorldReloaded;
	}
}
