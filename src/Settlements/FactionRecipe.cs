// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using PlanetsmithSettlements.Land;
using PlanetsmithSettlements.Roads;
using PlanetsmithSettlements.Tiles;

namespace PlanetsmithSettlements.Settlements;

/// <summary>Where one faction settles: its recipe with everything that makes its people particular worked in.</summary>
public sealed class FactionRecipe
{
	//// Constants
	
	// A xenotype only a few of a faction's people have does not decide where it lives.
	private const float SMALLEST_PART = 0.25f;
	
	// How much of what genes add to the temperatures people find comfortable carries over to
	// the yearly mean they settle in.
	private const float GENE_EFFECT = 0.8f;
	
	// People who stand cold well no longer look for warmth, and the other way round.
	private const float GENE_PULL = 0.4f;
	
	// The land hardly anybody can live on, which the player can have settled more or less.
	private static readonly LandKind[] HARSH_KINDS = { LandKind.Swamp, LandKind.Desert, LandKind.Cold, LandKind.Pollution };
	
	//// References and State
	
	/// <summary>The share of towns for each kind of land, which add up to 1.</summary>
	public readonly float[] Shares;
	
	public readonly FloatRange BearableTemperature;
	public readonly FloatRange LikedTemperature;
	public readonly float HomeWidth;
	public readonly RoadTier BestRoad;
	public readonly FactionRole Role;
	
	//// Private Functions
	
	/// <summary>Makes shares add up to 1. Those who are left with none settle anywhere.</summary>
	private static void Normalize(float[] shares)
	{
		float total = 0f;
		foreach (float share in shares)
		{
			total += share;
		}
		if (total <= 0f)
		{
			shares[(int)LandKind.Anywhere] = 1f;
			return;
		}
		for (int kind = 0; kind < shares.Length; kind++)
		{
			shares[kind] /= total;
		}
	}
	
	private static float[] ReadShares(List<LandShare> lands)
	{
		float[] shares = new float[LandSurvey.KIND_COUNT];
		foreach (LandShare entry in lands)
		{
			shares[(int)entry.land] += entry.share;
		}
		Normalize(shares);
		return shares;
	}
	
	/// <summary>The recipe that fits a faction most closely. Of two that fit as well the one loaded last wins, as everywhere in the game's defs.</summary>
	private static SettlementRecipeDef FindRecipe(FactionDef faction, FactionRole role)
	{
		SettlementRecipeDef? best = null;
		int bestFit = 0;
		foreach (SettlementRecipeDef recipe in DefDatabase<SettlementRecipeDef>.AllDefsListForReading)
		{
			int fit = recipe.FitFor(faction, role);
			if (fit > 0 && fit >= bestFit)
			{
				best = recipe;
				bestFit = fit;
			}
		}
		return best ?? throw new InvalidOperationException($"No settlement recipe fits the faction {faction.defName}. The addon's own defs cover every tech level, so they did not load.");
	}
	
	/// <summary>The part of a faction's people who have one of the named xenotypes.</summary>
	private static float PartOf(FactionDef faction, List<string> xenotypes)
	{
		// Sanity check
		if (!ModsConfig.BiotechActive || faction.xenotypeSet == null)
		{
			return 0f;
		}
		
		float part = 0f;
		for (int index = 0; index < faction.xenotypeSet.Count; index++)
		{
			XenotypeChance chance = faction.xenotypeSet[index];
			if (xenotypes.Contains(chance.xenotype.defName))
			{
				part += chance.chance;
			}
		}
		return Math.Min(1f, part);
	}
	
	/// <summary>
	/// Whether a faction lives by one of the named memes. Without ideologies of their own all
	/// factions share the player's, which says nothing about any of them.
	/// </summary>
	private static bool FollowsAny(Faction faction, List<string> memes)
	{
		// Sanity check
		if (memes.Count == 0 || !ModsConfig.IdeologyActive || Find.IdeoManager.classicMode || faction.ideos?.PrimaryIdeo == null)
		{
			return false;
		}
		
		foreach (MemeDef meme in faction.ideos.PrimaryIdeo.memes)
		{
			if (memes.Contains(meme.defName))
			{
				return true;
			}
		}
		return false;
	}
	
	/// <summary>How far a faction's genes move the coldest and the warmest its people find comfortable, on average.</summary>
	private static FloatRange GeneOffsets(FactionDef faction)
	{
		FloatRange offsets = new(0f, 0f);
		if (!ModsConfig.BiotechActive || faction.xenotypeSet == null)
		{
			return offsets;
		}
		for (int index = 0; index < faction.xenotypeSet.Count; index++)
		{
			XenotypeChance chance = faction.xenotypeSet[index];
			foreach (GeneDef gene in chance.xenotype.AllGenes)
			{
				offsets.min += chance.chance * gene.statOffsets.GetStatOffsetFromList(StatDefOf.ComfyTemperatureMin);
				offsets.max += chance.chance * gene.statOffsets.GetStatOffsetFromList(StatDefOf.ComfyTemperatureMax);
			}
		}
		return offsets;
	}
	
	//// Public API
	
	/// <summary>Works out the recipe of a faction, with harsh land in it as often as asked for, 1 for as often as the recipe says.</summary>
	public FactionRecipe(Faction faction, float harshLand)
	{
		// Find the recipe for this kind of faction
		Role = FactionRoles.RoleOf(faction.def);
		SettlementRecipeDef recipe = FindRecipe(faction.def, Role);
		Shares = ReadShares(recipe.lands);
		HomeWidth = recipe.homeWidth;
		BestRoad = recipe.bestRoad;
		
		// Work in the land its people are drawn to
		foreach (SignatureLandDef signature in DefDatabase<SignatureLandDef>.AllDefsListForReading)
		{
			float part = PartOf(faction.def, signature.xenotypes);
			if (signature.factions.Contains(faction.def.defName) || FollowsAny(faction, signature.memes))
			{
				part = 1f;
			}
			if (part < SMALLEST_PART)
			{
				continue;
			}
			float[] drawnTo = ReadShares(signature.lands);
			for (int kind = 0; kind < Shares.Length; kind++)
			{
				Shares[kind] += (drawnTo[kind] - Shares[kind]) * part * signature.share;
			}
		}
		
		// Work in how much of the harsh land is to be settled
		// Squared, since the other shares give way and take back part of any change.
		foreach (LandKind kind in HARSH_KINDS)
		{
			Shares[(int)kind] *= harshLand * harshLand;
		}
		Normalize(Shares);
		
		// Work in what their genes make of the weather
		FloatRange genes = GeneOffsets(faction.def);
		BearableTemperature = new FloatRange(recipe.bearableTemperature.min + genes.min * GENE_EFFECT, recipe.bearableTemperature.max + genes.max * GENE_EFFECT);
		LikedTemperature = new FloatRange(recipe.likedTemperature.min + genes.min * GENE_EFFECT + genes.max * GENE_PULL, recipe.likedTemperature.max + genes.max * GENE_EFFECT + genes.min * GENE_PULL);
	}
	
	/// <summary>How well the yearly mean temperature suits the faction, from 0 to 1.</summary>
	public float ComfortAt(float temperature)
	{
		return TileMath.Suits(temperature, BearableTemperature.min, LikedTemperature.min, LikedTemperature.max, BearableTemperature.max);
	}
}
