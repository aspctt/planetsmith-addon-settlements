// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using Planetsmith.TestRunner;
using RimWorld;

namespace PlanetsmithSettlements.Probe;

/// <summary>Where a world's settlements stand, as a whole and for every faction.</summary>
public class SettlementSection : IReportSection
{
	//// Types
	
	/// <summary>Counts of settlements, or of tiles, by what land they are on.</summary>
	private class LandTally
	{
		public int Count;
		private readonly Dictionary<LandTraits, int> byTrait = new();
		public readonly Dictionary<string, int> ByBiome = new();
		public int Harsh;
		
		public void Add(LandTraits traits, string biome)
		{
			Count++;
			foreach (LandTraits trait in REPORTED_TRAITS)
			{
				if ((traits & trait) != 0)
				{
					byTrait[trait] = byTrait.GetValueOrDefault(trait) + 1;
				}
			}
			if ((traits & WorldSurvey.HARSH) != 0)
			{
				Harsh++;
			}
			ByBiome[biome] = ByBiome.GetValueOrDefault(biome) + 1;
		}
		
		public void Write(JsonWriter writer)
		{
			foreach (LandTraits trait in REPORTED_TRAITS)
			{
				writer.Property(LowerFirst(trait.ToString()), ShareOf(byTrait.GetValueOrDefault(trait), Count));
			}
			writer.Property("harsh", ShareOf(Harsh, Count));
		}
	}
	
	/// <summary>One faction's settlements.</summary>
	private class FactionTally
	{
		public readonly string DefName;
		public readonly LandTally Land = new();
		public int KinAmongNearest;
		
		public FactionTally(string defName)
		{
			DefName = defName;
		}
	}
	
	//// Constants
	
	private static readonly LandTraits[] REPORTED_TRAITS =
	{
		LandTraits.River,
		LandTraits.SeaCoast,
		LandTraits.LakeShore,
		LandTraits.Desert,
		LandTraits.Ice,
		LandTraits.Tundra,
		LandTraits.Swamp,
		LandTraits.Barren,
		LandTraits.Polluted,
		LandTraits.Mountainous,
	};
	
	// How many of a settlement's nearest neighbours are asked for their faction.
	private const int NEAREST_ASKED = 3;
	
	//// References and State
	
	private readonly LandTally settled = new();
	private readonly LandTally habitable = new();
	private readonly List<FactionTally> factions = new();
	private readonly float meanNearest;
	private readonly float closest;
	private readonly float kinShare;
	private readonly float kinByChance;
	private readonly int onForbiddenLand;
	
	/// <summary>Where every settlement stands and whose it is, as one hash.</summary>
	public readonly string SettlementFingerprint;
	
	//// Private Functions
	
	private static float ShareOf(int count, int total)
	{
		// Whole counts, so one side becomes a float to keep the division from rounding down
		return total == 0 ? 0f : (float)count / total;
	}
	
	private static string LowerFirst(string text)
	{
		return char.ToLowerInvariant(text[0]) + text[1..];
	}
	
	private static int CompareByDefName(FactionTally first, FactionTally second)
	{
		return string.CompareOrdinal(first.DefName, second.DefName);
	}
	
	private static int CompareByCount(KeyValuePair<string, int> first, KeyValuePair<string, int> second)
	{
		int byCount = second.Value.CompareTo(first.Value);
		return byCount != 0 ? byCount : string.CompareOrdinal(first.Key, second.Key);
	}
	
	//// Public API
	
	public string Name => "settlements";
	
	public SettlementSection(WorldSurvey survey)
	{
		// Tally the land there was to choose from
		for (int tileId = 0; tileId < survey.IsHabitable.Length; tileId++)
		{
			if (survey.IsHabitable[tileId])
			{
				habitable.Add(survey.TraitsOf(tileId), survey.Layer[tileId].PrimaryBiome.defName);
			}
		}
		
		// Tally the settlements, overall and by faction
		// A world can hold two factions of one kind, which are told apart here and then share
		// a name in the report.
		Dictionary<Faction, FactionTally> tallies = new();
		ulong hash = Fingerprint.EMPTY;
		foreach (SurveyedSettlement settlement in survey.Settlements)
		{
			if (!tallies.TryGetValue(settlement.Faction, out FactionTally? tally))
			{
				tallies[settlement.Faction] = tally = new FactionTally(settlement.Faction.def.defName);
				factions.Add(tally);
			}
			LandTraits traits = survey.TraitsOf(settlement.TileId);
			string biome = survey.Layer[settlement.TileId].PrimaryBiome.defName;
			if (!survey.RulesOf(settlement.Faction.def).Allows(survey.Layer[settlement.TileId]))
			{
				onForbiddenLand++;
			}
			settled.Add(traits, biome);
			tally.Land.Add(traits, biome);
			hash = Fingerprint.Add(hash, settlement.TileId);
			hash = Fingerprint.Add(hash, tally.DefName);
		}
		factions.Sort(CompareByDefName);
		SettlementFingerprint = Fingerprint.Format(hash);
		
		// Measure how far apart they stand and how far factions keep together
		// Every pair is compared, which is a few hundred thousand distances on a whole planet.
		int count = survey.Settlements.Count;
		float[] distances = new float[count];
		int[] others = new int[count];
		double nearestTotal = 0d;
		int kinTotal = 0;
		closest = count > 1 ? float.MaxValue : 0f;
		for (int index = 0; index < count; index++)
		{
			SurveyedSettlement settlement = survey.Settlements[index];
			for (int other = 0; other < count; other++)
			{
				others[other] = other;
				distances[other] = other == index ? float.MaxValue : survey.Layer.ApproxDistanceInTiles(settlement.TileId, survey.Settlements[other].TileId);
			}
			Array.Sort(distances, others);
			if (count > 1)
			{
				nearestTotal += distances[0];
				closest = Math.Min(closest, distances[0]);
			}
			for (int rank = 0; rank < Math.Min(NEAREST_ASKED, count - 1); rank++)
			{
				if (survey.Settlements[others[rank]].Faction == settlement.Faction)
				{
					kinTotal++;
					tallies[settlement.Faction].KinAmongNearest++;
				}
			}
		}
		meanNearest = count > 1 ? (float)(nearestTotal / count) : 0f;
		kinShare = ShareOf(kinTotal, count * NEAREST_ASKED);
		
		// Work out how often neighbours would share a faction if places were handed out blindly
		foreach (FactionTally tally in factions)
		{
			kinByChance += ShareOf(tally.Land.Count, count) * ShareOf(tally.Land.Count - 1, Math.Max(1, count - 1));
		}
	}
	
	public void Write(JsonWriter writer)
	{
		writer.Property("fingerprint", SettlementFingerprint);
		writer.Property("count", settled.Count);
		writer.Property("habitableTiles", habitable.Count);
		writer.Property("meanNearest", meanNearest);
		writer.Property("closest", closest);
		writer.Property("kinShare", kinShare);
		writer.Property("kinByChance", kinByChance);
		
		// Towns where a mod's rules for their faction do not let them be, which has to stay at zero
		writer.Property("onForbiddenLand", onForbiddenLand);
		
		// The share of settlements on every kind of land, against the share of the land itself
		writer.BeginObject("settled");
		settled.Write(writer);
		writer.EndObject();
		writer.BeginObject("land");
		habitable.Write(writer);
		writer.EndObject();
		
		// Biomes by how many settlements they hold
		List<KeyValuePair<string, int>> biomes = new(settled.ByBiome);
		biomes.Sort(CompareByCount);
		writer.BeginArray("biomes");
		foreach (KeyValuePair<string, int> biome in biomes)
		{
			writer.BeginObject();
			writer.Property("biome", biome.Key);
			writer.Property("settlements", biome.Value);
			writer.Property("landShare", ShareOf(habitable.ByBiome.GetValueOrDefault(biome.Key), habitable.Count));
			writer.EndObject();
		}
		writer.EndArray();
		
		writer.BeginArray("factions");
		foreach (FactionTally faction in factions)
		{
			writer.BeginObject();
			writer.Property("faction", faction.DefName);
			writer.Property("settlements", faction.Land.Count);
			writer.Property("kinShare", ShareOf(faction.KinAmongNearest, faction.Land.Count * NEAREST_ASKED));
			faction.Land.Write(writer);
			writer.EndObject();
		}
		writer.EndArray();
	}
}
