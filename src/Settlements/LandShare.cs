// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Globalization;
using System.Xml;
using PlanetsmithSettlements.Land;

namespace PlanetsmithSettlements.Settlements;

/// <summary>
/// How much of a faction settles on one kind of land. Written in a def as
/// <c>&lt;River&gt;34&lt;/River&gt;</c>. The shares of a recipe only count against each other, so
/// they need not add up to anything.
/// </summary>
public class LandShare
{
	//// References and State
	
	public LandKind land;
	public float share;
	
	//// Event Wiring
	
	/// <summary>Called by the game's def loader, which finds it by this name.</summary>
	public void LoadDataFromXmlCustom(XmlNode xmlRoot)
	{
		land = Enum.Parse<LandKind>(xmlRoot.Name);
		share = float.Parse(xmlRoot.InnerText, CultureInfo.InvariantCulture);
	}
}
