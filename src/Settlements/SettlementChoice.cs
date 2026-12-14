// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using PlanetsmithSettlements.Land;

namespace PlanetsmithSettlements.Settlements;

/// <summary>
/// One question from the game about where a faction's next town goes.
///
/// The game draws tiles at random and asks about each whether it will do, up to 500 times a
/// hundred tiles, before it gives up, logs an error and settles on the first tile of the planet.
/// So this says yes to a list of good tiles, and to more and more the longer the game has been
/// asking. Leaving the drawing to the game keeps whatever other mods have to say about a
/// faction's towns.
/// </summary>
public sealed class SettlementChoice
{
	//// Constants
	
	// How many tiles are offered at once, as a part of the planet. The game finds one of them
	// within a few hundred draws.
	private const int TILES_PER_OFFER = 700;
	private const int SMALLEST_OFFER = 40;
	
	// How much of the game's patience passes before the offer grows, before anywhere with some
	// room will do and before anywhere at all will. Counted against the questions it can ask
	// on this planet, since one that is mostly sea gets far fewer.
	private const float PATIENCE_PER_OFFER = 0.1f;
	private const float PATIENCE_BEFORE_ANY_ROOM = 0.5f;
	private const float PATIENCE_BEFORE_ANYWHERE = 0.7f;
	
	//// References and State
	
	private readonly SettlementPlanner planner;
	private readonly FactionPlan plan;
	private readonly List<LandKind> kinds;
	private readonly int offerSize;
	private readonly bool isAway;
	private readonly int questionsPerOffer;
	private readonly int questionsBeforeAnyRoom;
	private readonly int questionsBeforeAnywhere;
	
	// The kind of land each tile on offer was offered for.
	private readonly Dictionary<int, LandKind> offered = new();
	private int kindsOffered;
	private int questions;
	
	//// Private Functions
	
	/// <summary>Adds the best tiles with room left for one kind of land, and returns whether there were any.</summary>
	private bool Offer(LandKind kind, bool isKeepingAway)
	{
		int before = offered.Count;
		foreach (int tileId in plan.Candidates[(int)kind])
		{
			if (offered.Count - before >= offerSize)
			{
				break;
			}
			if (planner.HasRoom(tileId, plan, 0) && (!isKeepingAway || planner.IsAway(tileId, plan)))
			{
				offered.TryAdd(tileId, kind);
			}
		}
		return offered.Count > before;
	}
	
	/// <summary>
	/// Adds the tiles for the next reason in line that has any. A town meant to go out on its own
	/// looks for a place to do so first, and gives that up rather than its reason.
	/// </summary>
	private void OfferMore()
	{
		while (kindsOffered < kinds.Count)
		{
			LandKind kind = kinds[kindsOffered++];
			if ((isAway && Offer(kind, true)) || Offer(kind, false))
			{
				return;
			}
		}
	}
	
	//// Public API
	
	public SettlementChoice(SettlementPlanner planner, FactionPlan plan, int tileCount)
	{
		this.planner = planner;
		this.plan = plan;
		offerSize = Math.Max(SMALLEST_OFFER, tileCount / TILES_PER_OFFER);
		isAway = planner.IsNextAway(plan);
		questionsPerOffer = Math.Max(1, (int)(planner.ExpectedQuestions * PATIENCE_PER_OFFER));
		questionsBeforeAnyRoom = (int)(planner.ExpectedQuestions * PATIENCE_BEFORE_ANY_ROOM);
		questionsBeforeAnywhere = (int)(planner.ExpectedQuestions * PATIENCE_BEFORE_ANYWHERE);
		
		plan.OweOneMore();
		kinds = plan.KindsByNeed();
		OfferMore();
	}
	
	/// <summary>Whether the town may go on a tile. Counts every question, and is less picky the more there were.</summary>
	public bool Accepts(int tileId)
	{
		questions++;
		if (questions % questionsPerOffer == 0)
		{
			OfferMore();
		}
		if (offered.ContainsKey(tileId) || questions > questionsBeforeAnywhere)
		{
			return true;
		}
		return questions > questionsBeforeAnyRoom && planner.HasRoom(tileId, plan, 2);
	}
	
	/// <summary>Whether a tile was offered at all, rather than taken for want of anything better.</summary>
	public bool IsOffered(int tileId) => offered.ContainsKey(tileId);
	
	/// <summary>Whether a tile is on the kind of land the town was meant for.</summary>
	public bool IsFirstChoice(int tileId) => offered.TryGetValue(tileId, out LandKind kind) && kind == kinds[0];
	
	/// <summary>Writes down where the town went in the end, which another mod may have moved since.</summary>
	public void Settle(int tileId)
	{
		plan.AddTown(tileId, offered.TryGetValue(tileId, out LandKind kind) ? kind : kinds.Count > 0 ? kinds[0] : null);
		planner.NoteTown(tileId, plan);
	}
}
