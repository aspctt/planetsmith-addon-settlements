// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using UnityEngine;

namespace PlanetsmithSettlements.Tiles;

/// <summary>
/// Random numbers that depend on nothing but a seed and what they are for. The game's own come
/// from one running stream, which faction names, ideologies and other mods all draw from
/// first, so a world would change with every mod that names one thing more. They also could
/// not be drawn from several threads.
/// </summary>
public static class TileRandom
{
	//// Constants
	
	// The last number a float holds before 1.
	private const float LARGEST_UNIT = 0.99999994f;
	
	//// Private Functions
	
	private static uint Scramble(uint value)
	{
		value ^= value >> 16;
		value *= 0x7feb352d;
		value ^= value >> 15;
		value *= 0x846ca68b;
		value ^= value >> 16;
		return value;
	}
	
	private static float Smooth(float fraction)
	{
		return fraction * fraction * fraction * (fraction * (fraction * 6f - 15f) + 10f);
	}
	
	private static float Blend(float first, float second, float amount)
	{
		return first + (second - first) * amount;
	}
	
	/// <summary>What the corner of a noise cell adds at a point some way off from it.</summary>
	private static float CornerValue(int seed, int x, int y, int z, float offsetX, float offsetY, float offsetZ)
	{
		uint hash = Scramble((uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791) ^ Scramble((uint)seed));
		float slopeX = (hash & 1023) / 511.5f - 1f;
		float slopeY = ((hash >> 10) & 1023) / 511.5f - 1f;
		float slopeZ = ((hash >> 20) & 1023) / 511.5f - 1f;
		return slopeX * offsetX + slopeY * offsetY + slopeZ * offsetZ;
	}
	
	private static float GradientNoise(int seed, float x, float y, float z)
	{
		int cellX = (int)MathF.Floor(x);
		int cellY = (int)MathF.Floor(y);
		int cellZ = (int)MathF.Floor(z);
		float insideX = x - cellX;
		float insideY = y - cellY;
		float insideZ = z - cellZ;
		float amountX = Smooth(insideX);
		float amountY = Smooth(insideY);
		
		float Layer(int upZ)
		{
			float near = Blend(
				CornerValue(seed, cellX, cellY, cellZ + upZ, insideX, insideY, insideZ - upZ),
				CornerValue(seed, cellX + 1, cellY, cellZ + upZ, insideX - 1f, insideY, insideZ - upZ),
				amountX
			);
			float far = Blend(
				CornerValue(seed, cellX, cellY + 1, cellZ + upZ, insideX, insideY - 1f, insideZ - upZ),
				CornerValue(seed, cellX + 1, cellY + 1, cellZ + upZ, insideX - 1f, insideY - 1f, insideZ - upZ),
				amountX
			);
			return Blend(near, far, amountY);
		}
		
		return Blend(Layer(0), Layer(1), Smooth(insideZ));
	}
	
	//// Public API
	
	/// <summary>A number above 0 and below 1 for one tile, or one of anything else that is counted.</summary>
	public static float Unit(int seed, int index)
	{
		// The very highest few round up to 1, and a tile picked with that would be past the last one
		return Math.Min(LARGEST_UNIT, (Scramble((uint)index * 2654435761u ^ Scramble((uint)seed)) + 0.5f) / 4294967296f);
	}
	
	/// <summary>A seed of its own for one purpose, so two uses of the same tile never share a number.</summary>
	public static int SeedFor(int seed, int purpose)
	{
		return (int)Scramble((uint)seed ^ Scramble((uint)purpose * 2246822519u));
	}
	
	/// <summary>
	/// Smooth noise around 0, rarely beyond -1 and 1, for a place given as a direction from the
	/// planet's centre. A cell of it is as wide as the number of ordinary tiles asked for.
	/// </summary>
	public static float Noise(int seed, Vector3 center, float cellTiles, int octaves)
	{
		// The game's planet has a radius of 100 and tiles half a unit wide
		float scale = 200f / cellTiles;
		float strength = 1f;
		float total = 0f;
		for (int octave = 0; octave < octaves; octave++)
		{
			total += strength * 2f * GradientNoise(seed + octave, center.x * scale, center.y * scale, center.z * scale);
			strength *= 0.5f;
			scale *= 2f;
		}
		return total;
	}
}
