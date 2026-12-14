// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using Planetsmith.TestRunner;

namespace PlanetsmithSettlements.Probe;

/// <summary>Whether a world's settlements and roads came back from a save as they went in.</summary>
public class ReloadSection : IReportSection
{
	//// References and State
	
	private readonly bool isSettlementsKept;
	private readonly bool isRoadsKept;
	private readonly int linksBefore;
	private readonly int linksAfter;
	
	//// Public API
	
	public string Name => "reload";
	
	public ReloadSection(WorldReport report, WorldSurvey loaded)
	{
		SettlementSection settlementsAfter = new(loaded);
		RoadSection roadsAfter = new(loaded);
		linksAfter = roadsAfter.LinkCount;
		foreach (IReportSection section in report.sections)
		{
			if (section is SettlementSection settlementsBefore)
			{
				isSettlementsKept = settlementsBefore.SettlementFingerprint == settlementsAfter.SettlementFingerprint;
			}
			else if (section is RoadSection roadsBefore)
			{
				isRoadsKept = roadsBefore.RoadFingerprint == roadsAfter.RoadFingerprint;
				linksBefore = roadsBefore.LinkCount;
			}
		}
	}
	
	public void Write(JsonWriter writer)
	{
		writer.Property("settlementsKept", isSettlementsKept);
		writer.Property("roadsKept", isRoadsKept);
		writer.Property("linksBefore", linksBefore);
		writer.Property("linksAfter", linksAfter);
	}
}
