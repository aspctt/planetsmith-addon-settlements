// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using UnityEngine;
using PlanetsmithSettlements.Roads;
using PlanetsmithSettlements.Tiles;

namespace PlanetsmithSettlements.UnitTests;

/// <summary>
/// A small patch of six-sided tiles to plan on, all of it open plain until told otherwise. It
/// lies on a planet so large that the patch is as good as flat.
/// </summary>
public class FlatLand
{
	//// Constants
	
	private const int PLAIN_COST = 100;
	private const float TILE_ANGLE = 0.0005f;
	
	// How far one row of tiles is above the next, next to the distance between two in a row.
	private const float ROW_HEIGHT = 0.8660254f;
	
	// The neighbours of a tile in an even and an odd row, going round it in order as on the
	// game's planets.
	private static readonly (int X, int Y)[] EVEN_ROW_SIDES = { (1, 0), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1) };
	private static readonly (int X, int Y)[] ODD_ROW_SIDES = { (1, 0), (1, 1), (0, 1), (-1, 0), (0, -1), (1, -1) };
	
	//// References and State
	
	private readonly int width;
	private readonly int height;
	private readonly int[] road;
	private readonly int[] rail;
	
	public readonly TileGraph Graph;
	
	//// Public API
	
	public FlatLand(int width, int height)
	{
		this.width = width;
		this.height = height;
		int[] offsets = new int[width * height + 1];
		List<int> neighbors = new();
		Vector3[] centers = new Vector3[width * height];
		for (int tileId = 0; tileId < centers.Length; tileId++)
		{
			int x = tileId % width;
			int y = tileId / width;
			foreach ((int sideX, int sideY) in y % 2 == 0 ? EVEN_ROW_SIDES : ODD_ROW_SIDES)
			{
				if (x + sideX >= 0 && x + sideX < width && y + sideY >= 0 && y + sideY < height)
				{
					neighbors.Add(TileAt(x + sideX, y + sideY));
				}
			}
			offsets[tileId + 1] = neighbors.Count;
			float across = (x + (y % 2 == 0 ? 0f : 0.5f) - width / 2f) * TILE_ANGLE;
			float up = (y - height / 2f) * ROW_HEIGHT * TILE_ANGLE;
			centers[tileId] = new Vector3(across, up, 1f).normalized;
		}
		Graph = new TileGraph(offsets, neighbors.ToArray(), centers, TILE_ANGLE);
		road = new int[width * height];
		rail = new int[width * height];
		System.Array.Fill(road, PLAIN_COST);
		System.Array.Fill(rail, PLAIN_COST);
	}
	
	public int TileAt(int x, int y) => y * width + x;
	
	/// <summary>Closes a column of tiles from top to bottom, as a strait of sea would.</summary>
	public void CloseColumn(int x)
	{
		for (int y = 0; y < height; y++)
		{
			road[TileAt(x, y)] = 0;
			rail[TileAt(x, y)] = 0;
		}
	}
	
	/// <summary>The costs as they stand. Planning may change them, so every plan gets its own.</summary>
	public RoadCosts Costs() => new((int[])road.Clone(), (int[])rail.Clone());
	
	/// <summary>Plans the roads between towns on this land, with or without railways.</summary>
	public RoadPlanner Plan(List<RoadTown> towns, int seed, bool hasRails) => Plan(towns, seed, new RoadOptions(1f, 1f, 0.5f, hasRails));
	
	/// <summary>Plans the roads between towns on this land as the player asked for them.</summary>
	public RoadPlanner Plan(List<RoadTown> towns, int seed, RoadOptions options)
	{
		RoadPlanner planner = new(Graph, Costs(), null, towns, 1f, seed, options);
		planner.Plan();
		return planner;
	}
	
	/// <summary>A town any road may lead to, whose importance falls with its number.</summary>
	public RoadTown Town(int x, int y, int number, bool isImperial = false)
	{
		return new RoadTown(TileAt(x, y), 1f / (1 + number), number % 4, isImperial, RoadTier.Highway, RoadTier.Highway, true);
	}
	
	/// <summary>Towns scattered over the land with some room between them, the same ones for the same seed.</summary>
	public List<RoadTown> Scatter(int count, int room, int seed, int imperialEvery = 0)
	{
		List<RoadTown> towns = new();
		for (int draw = 0; towns.Count < count && draw < count * 200; draw++)
		{
			int tileId = (int)(TileRandom.Unit(seed, draw) * width * height);
			bool hasRoom = road[tileId] > 0;
			foreach (RoadTown town in towns)
			{
				hasRoom &= Graph.DistanceInTiles(town.TileId, tileId) >= room;
			}
			if (hasRoom)
			{
				towns.Add(Town(tileId % width, tileId / width, towns.Count, imperialEvery > 0 && towns.Count % imperialEvery == 0));
			}
		}
		return towns;
	}
}
