// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;

namespace PlanetsmithSettlements.Tiles;

/// <summary>
/// Hands back what was put in by its cost, the cheapest first. Of two that cost the same the lower
/// number comes first, so what a search finds never depends on the order it started in.
///
/// Cost and number are packed into one whole number, which is what makes it quick. The game
/// plans roads for the whole planet at once, and that takes tens of millions of these.
/// </summary>
public sealed class TileHeap
{
	//// Constants
	
	// Each entry has this many below it. Four keep the tree flat and its children close
	// together in memory.
	private const int WIDTH = 4;
	
	//// References and State
	
	private long[] entries = new long[1024];
	private int count;
	
	//// Public API
	
	public int Count => count;
	
	public void Clear()
	{
		count = 0;
	}
	
	public void Push(int cost, int number)
	{
		if (count == entries.Length)
		{
			Array.Resize(ref entries, entries.Length * 2);
		}
		long entry = ((long)cost << 32) | (uint)number;
		int index = count++;
		while (index > 0)
		{
			int parent = (index - 1) / WIDTH;
			if (entries[parent] <= entry)
			{
				break;
			}
			entries[index] = entries[parent];
			index = parent;
		}
		entries[index] = entry;
	}
	
	public int Pop(out int cost)
	{
		long first = entries[0];
		long last = entries[--count];
		int index = 0;
		while (true)
		{
			int child = index * WIDTH + 1;
			if (child >= count)
			{
				break;
			}
			int smallest = child;
			int end = Math.Min(child + WIDTH, count);
			for (int other = child + 1; other < end; other++)
			{
				if (entries[other] < entries[smallest])
				{
					smallest = other;
				}
			}
			if (entries[smallest] >= last)
			{
				break;
			}
			entries[index] = entries[smallest];
			index = smallest;
		}
		entries[index] = last;
		cost = (int)(first >> 32);
		return (int)(first & 0xffffffff);
	}
}
