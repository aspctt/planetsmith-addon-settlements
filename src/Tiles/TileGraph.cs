// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using RimWorld.Planet;
using UnityEngine;

namespace PlanetsmithSettlements.Tiles;

/// <summary>
/// A layer's tiles with their neighbours in plain arrays. Planning walks over the planet many
/// times and from several threads, and the game's own lookup copies a tile's neighbours into a
/// list on every call.
/// </summary>
public sealed class TileGraph
{
	//// References and State
	
	// Where each tile's neighbours start in the list below, with one more entry at the end.
	// They go round the tile in order, which is what tells a bend from a straight line.
	private readonly int[] offsets;
	private readonly int[] neighbors;
	
	// The middle of each tile as a direction from the planet's centre.
	private readonly Vector3[] centers;
	
	// How far apart the middles of two tiles are on average, as an angle in radians.
	private readonly float tileAngle;
	
	//// Public API
	
	public TileGraph(PlanetLayer layer)
	{
		offsets = new int[layer.TilesCount + 1];
		centers = new Vector3[layer.TilesCount];
		tileAngle = layer.AverageTileSize / layer.Radius;
		List<int> all = new(layer.TilesCount * 6);
		List<PlanetTile> tileNeighbors = new();
		for (int tileId = 0; tileId < layer.TilesCount; tileId++)
		{
			layer.GetTileNeighbors(tileId, tileNeighbors);
			foreach (PlanetTile neighbor in tileNeighbors)
			{
				all.Add(neighbor.tileId);
			}
			offsets[tileId + 1] = all.Count;
			centers[tileId] = layer.GetTileCenter(tileId).normalized;
		}
		neighbors = all.ToArray();
	}
	
	/// <summary>A graph from arrays of its own, for tests that have no planet.</summary>
	public TileGraph(int[] offsets, int[] neighbors, Vector3[] centers, float tileAngle)
	{
		this.offsets = offsets;
		this.neighbors = neighbors;
		this.centers = centers;
		this.tileAngle = tileAngle;
	}
	
	public int TileCount => offsets.Length - 1;
	
	/// <summary>The number of entries over all tiles, for arrays that hold something per neighbour.</summary>
	public int EntryCount => neighbors.Length;
	
	public float TileAngle => tileAngle;
	
	public int FirstEntry(int tileId) => offsets[tileId];
	public int EndEntry(int tileId) => offsets[tileId + 1];
	public int NeighborAt(int entry) => neighbors[entry];
	public Vector3 CenterOf(int tileId) => centers[tileId];
	
	public ReadOnlySpan<int> NeighborsOf(int tileId)
	{
		return new ReadOnlySpan<int>(neighbors, offsets[tileId], offsets[tileId + 1] - offsets[tileId]);
	}
	
	/// <summary>The entry that leads from one tile to its neighbour, or -1 when they do not touch.</summary>
	public int FindEntry(int tileId, int neighbor)
	{
		for (int entry = offsets[tileId]; entry < offsets[tileId + 1]; entry++)
		{
			if (neighbors[entry] == neighbor)
			{
				return entry;
			}
		}
		return -1;
	}
	
	/// <summary>The straight distance between two tiles, counted in tiles.</summary>
	public float DistanceInTiles(int first, int second)
	{
		return MathF.Acos(Math.Clamp(Vector3.Dot(centers[first], centers[second]), -1f, 1f)) / tileAngle;
	}
}
