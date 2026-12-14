// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using Planetsmith.TestRunner;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PlanetsmithSettlements.Probe;

/// <summary>What a world's roads look like: how long each kind runs, where they end and what they join.</summary>
public class RoadSection : IReportSection
{
	//// Types
	
	/// <summary>One kind of road.</summary>
	private class RoadTally
	{
		public string Road = "";
		public int Links;
		
		// From end to end for each connected piece, shortest first.
		public List<int> Lengths = new();
		public RoadEnds Ends = new();
	}
	
	//// Constants
	
	// Railways are a network of their own. Nobody reaches a town by road over one, and a road
	// that stops at the tracks ends nowhere.
	private static readonly string[] RAILS = { "Railroad", "TOTR_Railroad" };
	
	// A piece shorter than this is what the addon exists to get rid of.
	private const int SHORT_PIECE_TILES = 7;
	
	// Trips between two random settlements, the same ones on every run of a world.
	private const int TRIP_COUNT = 400;
	private const int TRIP_SEED = 1;
	
	//// References and State
	
	private readonly int links;
	private readonly int networks;
	private readonly float largestNetworkShare;
	private readonly List<RoadTally> roads = new();
	private readonly int deadEnds;
	private readonly int deadEndsInTheWild;
	private readonly float settlementsOnRoad;
	private readonly float settlementsPassedThrough;
	private readonly int trips;
	private readonly float tripMedianLinks;
	private readonly float tripChangesPer100Links;
	private readonly float tripsClimbingTwice;
	private readonly float tripMedianDetour;
	private readonly int brokenLinks;
	private readonly int linksOnWater;
	private readonly int linksOnImpassable;
	private readonly int hiddenLinks;
	private readonly int roadlessTownsOnRoad;
	private readonly float mountainousLinkShare;
	
	/// <summary>Every link and its kind of road, as one hash.</summary>
	public readonly string RoadFingerprint;
	
	public int LinkCount => links;
	
	//// Private Functions
	
	private static float ShareOf(int count, int total)
	{
		return total == 0 ? 0f : (float)count / total;
	}
	
	private static float MedianOf(List<float> values)
	{
		// Sanity check
		if (values.Count == 0)
		{
			return 0f;
		}
		
		values.Sort();
		int middle = values.Count / 2;
		return values.Count % 2 == 1 ? values[middle] : (values[middle - 1] + values[middle]) / 2f;
	}
	
	private static int PriorityOf(string road)
	{
		return DefDatabase<RoadDef>.GetNamed(road).priority;
	}
	
	private static int CompareRoads(string first, string second)
	{
		int byPriority = PriorityOf(first).CompareTo(PriorityOf(second));
		return byPriority != 0 ? byPriority : string.CompareOrdinal(first, second);
	}
	
	//// Public API
	
	public string Name => "roads";
	
	public RoadSection(WorldSurvey survey)
	{
		RoadNetwork everything = new(survey.Roads);
		RoadNetwork network = everything.Without(RAILS);
		links = everything.LinkCount;
		brokenLinks = survey.BrokenLinks;
		
		// Look for links no road should have
		int mountainousLinks = 0;
		ulong hash = Fingerprint.EMPTY;
		HashSet<string> kinds = new();
		foreach (RoadLink link in survey.Roads)
		{
			Tile first = survey.Layer[link.First];
			Tile second = survey.Layer[link.Second];
			if (first.WaterCovered || second.WaterCovered)
			{
				linksOnWater++;
			}
			if (first.hilliness == Hilliness.Impassable || second.hilliness == Hilliness.Impassable)
			{
				linksOnImpassable++;
			}
			if (!first.PrimaryBiome.allowRoads || !second.PrimaryBiome.allowRoads)
			{
				hiddenLinks++;
			}
			if (first.hilliness == Hilliness.Mountainous || second.hilliness == Hilliness.Mountainous)
			{
				mountainousLinks++;
			}
			kinds.Add(link.Road);
			hash = Fingerprint.Add(hash, link.First);
			hash = Fingerprint.Add(hash, link.Second);
			hash = Fingerprint.Add(hash, link.Road);
		}
		mountainousLinkShare = ShareOf(mountainousLinks, links);
		RoadFingerprint = Fingerprint.Format(hash);
		
		// Measure every kind of road by itself, least first
		List<string> sortedKinds = new(kinds);
		sortedKinds.Sort(CompareRoads);
		foreach (string road in sortedKinds)
		{
			RoadNetwork part = everything.Only(road);
			bool isRail = Array.IndexOf(RAILS, road) >= 0;
			roads.Add(new RoadTally
			{
				Road = road,
				Links = part.LinkCount,
				Lengths = part.MeasurePieces(),
				Ends = (isRail ? everything : network).ClassifyEnds(road, survey.SettlementTiles),
			});
		}
		
		// Count the networks and find which one each tile is on
		Dictionary<int, int> networkOf = new();
		int largest = 0;
		foreach (List<int> piece in network.FindPieces())
		{
			foreach (int tile in piece)
			{
				networkOf[tile] = networks;
			}
			networks++;
			largest = Math.Max(largest, piece.Count);
		}
		largestNetworkShare = ShareOf(largest, network.TileCount);
		
		// See where roads stop
		foreach (int tile in network.Tiles)
		{
			if (network.LinksAt(tile) == 1)
			{
				deadEnds++;
				if (!survey.SettlementTiles.Contains(tile))
				{
					deadEndsInTheWild++;
				}
			}
		}
		
		// See which settlements have one
		List<int> onRoad = new();
		int passedThrough = 0;
		foreach (SurveyedSettlement settlement in survey.Settlements)
		{
			int linksHere = network.LinksAt(settlement.TileId);
			if (everything.LinksAt(settlement.TileId) > 0 && survey.RulesOf(settlement.Faction.def).IsRoadless)
			{
				roadlessTownsOnRoad++;
			}
			if (linksHere > 0)
			{
				onRoad.Add(settlement.TileId);
			}
			if (linksHere > 1)
			{
				passedThrough++;
			}
		}
		settlementsOnRoad = ShareOf(onRoad.Count, survey.Settlements.Count);
		settlementsPassedThrough = ShareOf(passedThrough, onRoad.Count);
		
		// Travel between settlements on one network
		System.Random random = new(TRIP_SEED);
		List<float> lengths = new();
		List<float> detours = new();
		int changes = 0;
		int tripLinks = 0;
		int climbingTwice = 0;
		for (int draw = 0; draw < TRIP_COUNT && onRoad.Count > 1; draw++)
		{
			int start = onRoad[random.Next(onRoad.Count)];
			int goal = onRoad[random.Next(onRoad.Count)];
			if (start == goal || networkOf[start] != networkOf[goal] || network.FindPath(start, goal) is not { } path)
			{
				continue;
			}
			
			trips++;
			tripLinks += path.Count;
			lengths.Add(path.Count);
			detours.Add(path.Count / survey.Layer.ApproxDistanceInTiles(start, goal));
			for (int index = 1; index < path.Count; index++)
			{
				if (path[index].Road != path[index - 1].Road)
				{
					changes++;
				}
			}
			if (RoadNetwork.IsClimbingTwice(path, PriorityOf))
			{
				climbingTwice++;
			}
		}
		tripMedianLinks = MedianOf(lengths);
		tripMedianDetour = MedianOf(detours);
		tripChangesPer100Links = 100f * ShareOf(changes, tripLinks);
		tripsClimbingTwice = ShareOf(climbingTwice, trips);
	}
	
	public void Write(JsonWriter writer)
	{
		writer.Property("fingerprint", RoadFingerprint);
		writer.Property("links", links);
		writer.Property("networks", networks);
		writer.Property("largestNetworkShare", largestNetworkShare);
		writer.Property("settlementsOnRoad", settlementsOnRoad);
		writer.Property("settlementsPassedThrough", settlementsPassedThrough);
		writer.Property("deadEnds", deadEnds);
		writer.Property("deadEndsInTheWild", deadEndsInTheWild);
		writer.Property("mountainousLinkShare", mountainousLinkShare);
		
		// Faults, which have to stay at zero
		writer.Property("brokenLinks", brokenLinks);
		writer.Property("linksOnWater", linksOnWater);
		writer.Property("linksOnImpassable", linksOnImpassable);
		writer.Property("hiddenLinks", hiddenLinks);
		writer.Property("roadlessTownsOnRoad", roadlessTownsOnRoad);
		
		writer.BeginObject("trips");
		writer.Property("count", trips);
		writer.Property("medianLinks", tripMedianLinks);
		writer.Property("medianDetour", tripMedianDetour);
		writer.Property("changesPer100Links", tripChangesPer100Links);
		writer.Property("climbingTwice", tripsClimbingTwice);
		writer.EndObject();
		
		writer.BeginArray("kinds");
		foreach (RoadTally road in roads)
		{
			int shortPieces = 0;
			foreach (int length in road.Lengths)
			{
				if (length < SHORT_PIECE_TILES)
				{
					shortPieces++;
				}
			}
			writer.BeginObject();
			writer.Property("road", road.Road);
			writer.Property("links", road.Links);
			writer.Property("pieces", road.Lengths.Count);
			writer.Property("shortPieces", shortPieces);
			writer.Property("shortest", road.Lengths[0]);
			writer.Property("median", (road.Lengths[(road.Lengths.Count - 1) / 2] + road.Lengths[road.Lengths.Count / 2]) / 2f);
			writer.Property("longest", road.Lengths[^1]);
			writer.Property("endsAtSettlement", road.Ends.AtSettlement);
			writer.Property("endsAtJunction", road.Ends.AtJunction);
			writer.Property("endsAtOtherRoad", road.Ends.AtOtherRoad);
			writer.Property("endsInTheWild", road.Ends.InTheWild);
			writer.EndObject();
		}
		writer.EndArray();
	}
}
