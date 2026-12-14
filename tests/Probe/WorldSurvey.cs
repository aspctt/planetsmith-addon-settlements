// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;
using PlanetsmithSettlements.Compatibility;
using PlanetsmithSettlements.Tiles;

namespace PlanetsmithSettlements.Probe;

//// Types

/// <summary>A settlement of a faction that is not the player's.</summary>
public readonly record struct SurveyedSettlement(int TileId, Faction Faction);

/// <summary>What the land offers a settlement, as far as the probe tells land apart.</summary>
[System.Flags]
public enum LandTraits
{
	None = 0,
	River = 1,
	SeaCoast = 2,
	LakeShore = 4,
	Desert = 8,
	Ice = 16,
	Tundra = 32,
	Swamp = 64,
	
	// Lava fields and scarlands, where hardly anything grows.
	Barren = 128,
	Polluted = 256,
	Mountainous = 512,
}

/// <summary>
/// Everything the probe's measurements share, read once from a finished world: its tiles as a
/// graph, its settlements and its roads.
/// </summary>
public class WorldSurvey
{
	//// Constants
	
	/// <summary>Land few factions would pick, counted together as harsh. Tundra is left out, since herders live there.</summary>
	public const LandTraits HARSH = LandTraits.Desert | LandTraits.Ice | LandTraits.Swamp | LandTraits.Barren | LandTraits.Polluted;
	
	// By name, since most of them come with an expansion. Biomes from other mods count as none
	// of these, and show up by name in the report's list.
	private static readonly Dictionary<string, LandTraits> BIOME_TRAITS = new()
	{
		["Desert"] = LandTraits.Desert,
		["ExtremeDesert"] = LandTraits.Desert,
		["IceSheet"] = LandTraits.Ice,
		["SeaIce"] = LandTraits.Ice,
		["GlacialPlain"] = LandTraits.Ice,
		["Tundra"] = LandTraits.Tundra,
		["TemperateSwamp"] = LandTraits.Swamp,
		["TropicalSwamp"] = LandTraits.Swamp,
		["ColdBog"] = LandTraits.Swamp,
		["LavaField"] = LandTraits.Barren,
		["Scarlands"] = LandTraits.Barren,
	};
	
	//// References and State
	
	public readonly PlanetLayer Layer;
	public readonly TileGraph Graph;
	public readonly List<SurveyedSettlement> Settlements = new();
	public readonly HashSet<int> SettlementTiles = new();
	public readonly List<RoadLink> Roads = new();
	
	// Tiles the game would let a faction settle: land with a biome to build in that is not
	// impassable.
	public readonly bool[] IsHabitable;
	
	// Links that are only known to one of their two tiles, known to both as different roads or
	// listed more than once. The game draws and saves a link from one side and travels it from
	// either, so all of these would look and play differently depending on the side.
	public readonly int BrokenLinks;
	
	// What mods have to say about the land and roads of each kind of faction.
	private readonly Dictionary<FactionDef, VanillaExpandedFramework> rules = new();
	
	//// Private Functions
	
	private static bool IsSettleable(Tile tile)
	{
		return !tile.WaterCovered && tile.PrimaryBiome.canBuildBase && tile.PrimaryBiome.implemented && tile.hilliness != Hilliness.Impassable;
	}
	
	/// <summary>The road a tile has to one of its neighbours, or null without one.</summary>
	private static string? RoadBetween(SurfaceTile tile, int neighbor)
	{
		// Sanity check
		if (tile.potentialRoads == null)
		{
			return null;
		}
		
		foreach (SurfaceTile.RoadLink link in tile.potentialRoads)
		{
			if (link.neighbor.tileId == neighbor)
			{
				return link.road.defName;
			}
		}
		return null;
	}
	
	private static int CompareByTile(SurveyedSettlement first, SurveyedSettlement second)
	{
		return first.TileId.CompareTo(second.TileId);
	}
	
	//// Public API
	
	public WorldSurvey(World world)
	{
		Layer = world.grid.Surface;
		Graph = new TileGraph(Layer);
		
		// List the settlements by tile, so their order never depends on how they were made
		foreach (Settlement settlement in world.worldObjects.Settlements)
		{
			if (settlement.Tile.Layer == Layer && settlement.Faction != null && !settlement.Faction.IsPlayer)
			{
				Settlements.Add(new SurveyedSettlement(settlement.Tile.tileId, settlement.Faction));
				SettlementTiles.Add(settlement.Tile.tileId);
			}
		}
		Settlements.Sort(CompareByTile);
		
		// List the land and the roads
		// Every link is kept at both of its tiles, and taken here from the lower one.
		IsHabitable = new bool[Layer.TilesCount];
		HashSet<(int, int)> found = new();
		for (int tileId = 0; tileId < Layer.TilesCount; tileId++)
		{
			Tile tile = Layer[tileId];
			IsHabitable[tileId] = IsSettleable(tile);
			if (tile is not SurfaceTile { potentialRoads: not null } surfaceTile)
			{
				continue;
			}
			
			foreach (SurfaceTile.RoadLink link in surfaceTile.potentialRoads)
			{
				int neighbor = link.neighbor.tileId;
				if (Layer[neighbor] is not SurfaceTile other || RoadBetween(other, tileId) != link.road.defName)
				{
					BrokenLinks++;
				}
				else if (!found.Add((tileId, neighbor)))
				{
					BrokenLinks++;
				}
				else if (tileId < neighbor)
				{
					Roads.Add(new RoadLink(tileId, neighbor, link.road.defName));
				}
			}
		}
	}
	
	/// <summary>The rules Vanilla Expanded Framework holds a faction to, which are none without it.</summary>
	public VanillaExpandedFramework RulesOf(FactionDef faction)
	{
		if (!rules.TryGetValue(faction, out VanillaExpandedFramework? found))
		{
			rules[faction] = found = new VanillaExpandedFramework(faction);
		}
		return found;
	}
	
	public LandTraits TraitsOf(int tileId)
	{
		// What the tile itself is
		Tile tile = Layer[tileId];
		LandTraits traits = BIOME_TRAITS.GetValueOrDefault(tile.PrimaryBiome.defName);
		if (tile is SurfaceTile surfaceTile && !surfaceTile.Rivers.NullOrEmpty())
		{
			traits |= LandTraits.River;
		}
		if (tile.pollution > 0f)
		{
			traits |= LandTraits.Polluted;
		}
		if (tile.hilliness == Hilliness.Mountainous)
		{
			traits |= LandTraits.Mountainous;
		}
		
		// What it lies next to
		// A shore that is frozen over is sea ice and counts as neither.
		foreach (int neighbor in Graph.NeighborsOf(tileId))
		{
			BiomeDef biome = Layer[neighbor].PrimaryBiome;
			if (biome == BiomeDefOf.Ocean)
			{
				traits |= LandTraits.SeaCoast;
			}
			else if (biome == BiomeDefOf.Lake)
			{
				traits |= LandTraits.LakeShore;
			}
		}
		return traits;
	}
}
