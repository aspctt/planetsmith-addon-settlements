// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Planetsmith.Generation;
using PlanetsmithSettlements.Tiles;

namespace PlanetsmithSettlements.Land;

/// <summary>
/// What every tile of a layer offers a settlement, from 0 for nothing to 1 and a little above
/// for the best there is. Read from the tiles alone, so it works on any planet, whether
/// Planetsmith shaped it or not.
/// </summary>
public sealed class LandSurvey
{
	//// Types
	
	/// <summary>What the survey needs to know about a biome, read once rather than per tile.</summary>
	private readonly struct BiomeTraits
	{
		public readonly float Appeal;
		public readonly bool IsHabitable;
		public readonly bool IsSea;
		public readonly bool IsLake;
		public readonly bool IsWetland;
		public readonly bool IsDry;
		public readonly bool IsBarren;
		
		// How many trees there are, 1 for a thick forest.
		public readonly float Woods;
		
		public BiomeTraits(BiomeDef biome)
		{
			// The game's own weight, taken by its root: a desert's 0.65 already keeps most towns
			// out once everything else is counted against it as well.
			IsHabitable = biome.canBuildBase && biome.implemented && !biome.impassable && !biome.isWaterBiome && biome.settlementSelectionWeight > 0f;
			Appeal = IsHabitable ? MathF.Sqrt(Math.Min(1f, biome.settlementSelectionWeight)) : 0f;
			IsSea = biome == BiomeDefOf.Ocean;
			IsLake = biome == BiomeDefOf.Lake;
			IsWetland = IsHabitable && biome.movementDifficulty >= WETLAND_DIFFICULTY;
			IsDry = DRY_BIOMES.Contains(biome.defName);
			IsBarren = biome.plantDensity < BARREN_PLANT_DENSITY || !biome.allowRoads;
			Woods = Math.Clamp(TreeDensityOf(biome) / FOREST_TREES, 0f, 1f);
		}
	}
	
	//// Constants
	
	public const int KIND_COUNT = (int)LandKind.Anywhere + 1;
	
	// The swamps and bogs are the only biomes of the game this hard to cross, and mods that add
	// wetlands follow them.
	private const float WETLAND_DIFFICULTY = 4f;
	
	// Told by name, since deserts differ from the rest only by how little grows there, and ice
	// shares that.
	private static readonly HashSet<string> DESERT_BIOMES = new() { "Desert", "ExtremeDesert" };
	private static readonly HashSet<string> DRY_BIOMES = new() { "Desert", "ExtremeDesert", "AridShrubland" };
	
	// Ice and bare desert grow next to nothing. Glacial plains do, but no road reaches them.
	private const float BARREN_PLANT_DENSITY = 0.1f;
	
	// How densely a temperate forest is wooded by the game's own count, the measure of a full
	// one. Grassland and desert come out close to nothing.
	private const float FOREST_TREES = 0.06f;
	
	// How good a river is by its place among the game's four, from a creek to a huge river, and
	// what a tile gets beside one or where rivers meet.
	private static readonly float[] RIVER_VALUES = { 0.35f, 0.7f, 0.9f, 1f };
	private const float BESIDE_RIVER_VALUE = 0.12f;
	private const float CONFLUENCE_BONUS = 0.35f;
	
	// How good a shore is by how many of the neighbours are sea. One is an open beach, half of
	// them a bay, and all but one a spit of land.
	private static readonly float[] SHORE_VALUES = { 0f, 0.5f, 0.8f, 1f, 0.9f, 0.5f, 0.2f };
	private const float RIVER_MOUTH_BONUS = 0.5f;
	private const float LAKE_SHORE_FACTOR = 0.55f;
	
	// Swampy ground in an ordinary biome only counts for so much of a real swamp. There is far
	// more of it, so at half a swamp's worth most towns after one ended up in a damp forest.
	private const float SWAMPY_GROUND_FACTOR = 0.3f;
	
	// Yearly rain over land people call dry, in millimetres.
	private const float DRY_RAINFALL = 250f;
	private const float NOT_DRY_RAINFALL = 500f;
	
	//// References and State
	
	private readonly float[][] values = new float[KIND_COUNT][];
	
	/// <summary>How much people like living on a tile whatever the reason, 0 where nobody can.</summary>
	public readonly float[] Appeal;
	
	/// <summary>The size of the river on a tile, from 1 for a creek to 4, and 0 without one.</summary>
	public readonly byte[] RiverSize;
	
	public readonly float[] Temperature;
	public readonly Hilliness[] Hills;
	
	/// <summary>How waterlogged a tile is, 1 for a swamp.</summary>
	public readonly float[] Wetness;
	
	/// <summary>Whether a tile is desert, as opposed to merely dry.</summary>
	public readonly bool[] IsDesert;
	
	public readonly int HabitableCount;
	
	//// Private Functions
	
	/// <summary>
	/// How densely a biome is wooded. The game works that out when first asked, and fails for a
	/// biome that two mods have added the same plant to, even one this planet has none of. It
	/// answers the second time, from what it had got to, so it is asked twice to have every world
	/// come out alike.
	/// </summary>
	private static float TreeDensityOf(BiomeDef biome)
	{
		for (int attempt = 0; attempt < 2; attempt++)
		{
			try
			{
				return biome.TreeDensity;
			}
			catch (Exception exception)
			{
				Log.WarningOnce($"[Planetsmith - Settlements Addon] The plants of the biome {biome.defName} are not in order, so it may count as having fewer trees than it has. {exception.Message}", biome.shortHash ^ 0x5e77);
			}
		}
		return 0f;
	}
	
	private static int CompareByThreshold(RiverDef first, RiverDef second)
	{
		return first.degradeThreshold.CompareTo(second.degradeThreshold);
	}
	
	/// <summary>
	/// Sizes every river by its place among all river defs, from 1 to 4. Going by rank rather
	/// than by name keeps rivers from other mods in their place.
	/// </summary>
	private static Dictionary<RiverDef, byte> SizeRivers()
	{
		List<RiverDef> rivers = new(DefDatabase<RiverDef>.AllDefsListForReading);
		rivers.Sort(CompareByThreshold);
		Dictionary<RiverDef, byte> sizes = new();
		for (int rank = 0; rank < rivers.Count; rank++)
		{
			sizes[rivers[rank]] = (byte)(1 + rank * RIVER_VALUES.Length / rivers.Count);
		}
		return sizes;
	}
	
	private static Dictionary<BiomeDef, BiomeTraits> ReadBiomes()
	{
		Dictionary<BiomeDef, BiomeTraits> traits = new();
		foreach (BiomeDef biome in DefDatabase<BiomeDef>.AllDefsListForReading)
		{
			traits[biome] = new BiomeTraits(biome);
		}
		return traits;
	}
	
	/// <summary>Writes down what one tile offers. Reads its neighbours' biomes, hills and rivers, all of them final.</summary>
	private void SurveyTile(int tileId, Tile tile, in BiomeTraits biome, int seaSides, int lakeSides, int mountainSides, int riverBeside, int riverLinks)
	{
		// What the ground is like
		// Hills cost a farm more than a flock, and nobody builds on the steepest.
		Hilliness hills = Hills[tileId];
		float flatness = hills switch { Hilliness.Flat => 1f, Hilliness.SmallHills => 0.8f, Hilliness.LargeHills => 0.35f, _ => 0.05f };
		float dryFooted = 1f - Wetness[tileId];
		float appeal = Appeal[tileId];
		int riverSize = RiverSize[tileId];
		
		// Water
		float river = riverSize > 0 ? RIVER_VALUES[riverSize - 1] : riverBeside > 1 ? BESIDE_RIVER_VALUE : 0f;
		if (riverLinks >= 3)
		{
			river += CONFLUENCE_BONUS;
		}
		float shore = SHORE_VALUES[Math.Min(seaSides, SHORE_VALUES.Length - 1)];
		if (seaSides > 0 && riverSize > 1)
		{
			shore += RIVER_MOUTH_BONUS;
		}
		shore = Math.Max(shore, LAKE_SHORE_FACTOR * SHORE_VALUES[Math.Min(lakeSides, SHORE_VALUES.Length - 1)]);
		values[(int)LandKind.River][tileId] = appeal * river;
		values[(int)LandKind.Shore][tileId] = appeal * shore;
		
		// Food
		// Degrees over the year and millimetres of rain. The warm end is where heat and leached
		// soil start to cost harvests, the dry end where fields need a river.
		values[(int)LandKind.Farmland][tileId] = appeal * flatness * dryFooted * TileMath.Suits(tile.temperature, 2f, 11f, 25f, 34f) * TileMath.Suits(tile.rainfall, 300f, 700f, 2000f, 3800f);
		values[(int)LandKind.Pasture][tileId] = appeal * flatness * (1f - 0.6f * biome.Woods) * TileMath.Suits(tile.temperature, -14f, 0f, 24f, 33f) * TileMath.Suits(tile.rainfall, 120f, 320f, 950f, 2200f);
		
		// Shelter
		float mountainous = Math.Min(1f, mountainSides / 3f);
		values[(int)LandKind.Stronghold][tileId] = hills <= Hilliness.LargeHills && mountainSides > 0 ? appeal * mountainous : 0f;
		values[(int)LandKind.Mountains][tileId] = hills == Hilliness.Mountainous || hills == Hilliness.LargeHills ? appeal * (hills == Hilliness.Mountainous ? 1f : 0.5f * mountainous) : 0f;
		
		// Land only some would pick, which is judged without the game's dislike of it
		float aridity = Math.Clamp((NOT_DRY_RAINFALL - tile.rainfall) / (NOT_DRY_RAINFALL - DRY_RAINFALL), 0f, 1f);
		values[(int)LandKind.Swamp][tileId] = biome.IsWetland ? 1f : SWAMPY_GROUND_FACTOR * Wetness[tileId];
		values[(int)LandKind.Desert][tileId] = biome.IsDry ? 0.4f + 0.6f * aridity : 0f;
		values[(int)LandKind.Cold][tileId] = biome.IsBarren ? 0f : TileMath.Suits(tile.temperature, -20f, -10f, 0f, 6f);
		values[(int)LandKind.Forest][tileId] = biome.Woods * dryFooted;
		values[(int)LandKind.Pollution][tileId] = tile.pollution;
		values[(int)LandKind.Anywhere][tileId] = appeal * appeal;
	}
	
	//// Public API
	
	public LandSurvey(PlanetLayer layer, TileGraph graph)
	{
		int tileCount = graph.TileCount;
		Appeal = new float[tileCount];
		RiverSize = new byte[tileCount];
		Temperature = new float[tileCount];
		Hills = new Hilliness[tileCount];
		Wetness = new float[tileCount];
		IsDesert = new bool[tileCount];
		for (int kind = 0; kind < KIND_COUNT; kind++)
		{
			values[kind] = new float[tileCount];
		}
		
		// Read the tiles
		Dictionary<BiomeDef, BiomeTraits> biomes = ReadBiomes();
		Dictionary<RiverDef, byte> riverSizes = SizeRivers();
		BiomeTraits[] traits = new BiomeTraits[tileCount];
		byte[] riverLinks = new byte[tileCount];
		for (int tileId = 0; tileId < tileCount; tileId++)
		{
			Tile tile = layer[tileId];
			traits[tileId] = biomes[tile.PrimaryBiome];
			Hills[tileId] = tile.hilliness;
			Temperature[tileId] = tile.temperature;
			Wetness[tileId] = traits[tileId].IsWetland ? 1f : Math.Clamp(tile.swampiness, 0f, 1f);
			IsDesert[tileId] = DESERT_BIOMES.Contains(tile.PrimaryBiome.defName);
			if (traits[tileId].IsHabitable && !tile.WaterCovered && tile.hilliness != Hilliness.Impassable)
			{
				Appeal[tileId] = traits[tileId].Appeal;
				HabitableCount++;
			}
			if (tile is SurfaceTile { Rivers: { Count: > 0 } rivers })
			{
				riverLinks[tileId] = (byte)rivers.Count;
				foreach (SurfaceTile.RiverLink link in rivers)
				{
					RiverSize[tileId] = Math.Max(RiverSize[tileId], riverSizes[link.river]);
				}
			}
		}
		
		// Judge the ones people can live on
		void SurveyRange(int start, int end)
		{
			for (int tileId = start; tileId < end; tileId++)
			{
				if (Appeal[tileId] <= 0f)
				{
					continue;
				}
				int seaSides = 0;
				int lakeSides = 0;
				int mountainSides = 0;
				int riverBeside = 0;
				foreach (int neighbor in graph.NeighborsOf(tileId))
				{
					if (traits[neighbor].IsSea)
					{
						seaSides++;
					}
					else if (traits[neighbor].IsLake)
					{
						lakeSides++;
					}
					else if (Hills[neighbor] >= Hilliness.Mountainous)
					{
						mountainSides++;
					}
					riverBeside = Math.Max(riverBeside, RiverSize[neighbor]);
				}
				SurveyTile(tileId, layer[tileId], traits[tileId], seaSides, lakeSides, mountainSides, riverBeside, riverLinks[tileId]);
			}
		}
		
		TileWork.ForEachRange(tileCount, SurveyRange);
	}
	
	/// <summary>What a tile offers of one kind.</summary>
	public float ValueOf(LandKind kind, int tileId) => values[(int)kind][tileId];
}
