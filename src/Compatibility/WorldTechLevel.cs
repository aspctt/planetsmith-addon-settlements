// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Reflection;
using RimWorld;
using Verse;

namespace PlanetsmithSettlements.Compatibility;

/// <summary>
/// Asks World Tech Level how far technology has come on the world being made. It keeps modern
/// things out of worlds before their time and takes the ancient roads out of them, but knows
/// nothing about the roads the addon lays.
/// </summary>
public static class WorldTechLevel
{
	//// Constants
	
	private const string LEVEL_TYPE = "WorldTechLevel.WorldTechLevel";
	private const string LEVEL_PROPERTY = "Current";
	
	//// Public API
	
	/// <summary>The highest tech level of this world, or the highest there is without the mod.</summary>
	public static TechLevel Current
	{
		get
		{
			PropertyInfo? level = GenTypes.GetTypeInAnyAssembly(LEVEL_TYPE)?.GetProperty(LEVEL_PROPERTY, BindingFlags.Static | BindingFlags.Public);
			return level?.GetValue(null) is TechLevel current && current != TechLevel.Undefined ? current : TechLevel.Archotech;
		}
	}
}
