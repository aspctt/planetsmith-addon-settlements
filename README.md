# <p align=center style="text-align: center;"> Planetsmith - Settlements Addon </p>

<p align="center" style="text-align: center;">
	<img alt="Version" src="https://img.shields.io/badge/Version-1.0.0-orange">
	<img alt="Available for" src="https://img.shields.io/badge/Available_for-1.7-blue">
	<img alt="License" src="https://img.shields.io/badge/License-GPL--3.0--or--later-red">
</p>

<p align="center" style="text-align: center;">
	<a alt="Buy Me a Coffee" href="https://buymeacoffee.com/aspctt"><img alt="Buy Me a Coffee" height="40" src="https://cdn.jsdelivr.net/npm/@intergrav/devins-badges@3/assets/compact/donate/buymeacoffee-singular_vector.svg"></a>
</p>

<p align="center" style="text-align: center;">
	<a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3856908241"><img src="https://cdn.jsdelivr.net/npm/@intergrav/devins-badges@3/assets/compact-minimal/available/steam_vector.svg" alt="Available on the Steam Workshop"></a>
	<a href="https://github.com/aspctt/planetsmith-addon-settlements"><img src="https://cdn.jsdelivr.net/npm/@intergrav/devins-badges@3/assets/compact-minimal/available/github_vector.svg" alt="Available on GitHub"></a>
</p>

## Description

An addon for [Planetsmith](https://github.com/aspctt/planetsmith) that takes over where factions settle and how roads are laid when a world is made. RimWorld drops settlements almost anywhere and rolls a new kind of road for every stretch between two of them. Here people settle where they could make a living, and the roads between them form one network.

## Features

* **Settlements on land that suits them**: rivers, coasts and farmland for most factions. Pigs take the swamps, impids the desert, yttakin the cold and wasters the ground nobody else wants.
* **Factions with a home region**, gathered loosely enough that a colony still has everybody within reach.
* **One road network**, from long highways down to dirt paths. A road keeps its kind from end to end and lesser roads split off greater ones.
* **Roads that lead somewhere**: they end at a settlement or pass through it on the way to the next one. The exceptions are broken highways, which run out where a city used to be.
* **Highways to the Empire** with Royalty installed.
* **Long railways** with Rails and Roads of the Rim (Continued).
* **Settings for every planet** behind the Planetsmith button on the world creation page: settlements, roads and railways on or off, the number of roads, how many highways are broken, how closely factions gather and how much harsh land gets settled. Planetsmith's presets keep them too.
* **A map mode** that shows what each tile has to offer a settlement.

Worlds keep their settlements and roads when the addon is removed, since it only uses what the game and the road mods already have.

## Compatibility

Works on any planet, including Alien Worlds planet types and worlds Planetsmith leaves alone. Factions from other mods get a recipe by their role and tech level, and mods can write their own (see [below](#recipes)). Land rules from Vanilla Expanded Framework are followed, Worldbuilder's road sliders and its presets with settlements work here too, and with World Tech Level there is no asphalt and no railway before its time.

Factions Redistributed and Sensible Factions hand the settlements to other factions once the world is made. The places and the roads stay this addon's, and the factions gather the way those mods have them.

## Recipes

Where a faction settles is a def, so a mod or a player can change it:

```xml
<PlanetsmithSettlements.SettlementRecipeDef MayRequire="aspctt.planetsmithaddonsettlements">
	<defName>MyFaction_Settlements</defName>
	<factions>
		<li>MyFaction</li>
	</factions>
	<lands>
		<River>3</River>
		<Mountains>5</Mountains>
		<Anywhere>1</Anywhere>
	</lands>
	<bestRoad>Stone</bestRoad>
</PlanetsmithSettlements.SettlementRecipeDef>
```

The numbers under `lands` are shares and need not add up to anything. The kinds of land are River, Shore, Farmland, Pasture, Stronghold, Swamp, Desert, Cold, Forest, Mountains, Pollution and Anywhere. `bestRoad` is the greatest road the faction gets: Path, Dirt, Stone, Asphalt or Highway. The addon's own recipes in [SettlementRecipes.xml](./Mod/Defs/SettlementRecipes.xml) show the rest, and [SignatureLands.xml](./Mod/Defs/SignatureLands.xml) ties land to xenotypes and memes instead.

## Installation

Subscribe on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3856908241), or place the `planetsmith-addon-settlements` folder from the release zip inside your RimWorld `Mods` folder, then enable it below Planetsmith in the in-game mod list. Worlds made before it was installed keep their settlements and roads, so it only changes new ones.

## Dependencies

* [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) (`brrainz.harmony`)
* [Planetsmith](https://steamcommunity.com/sharedfiles/filedetails/?id=3773634615) (`aspctt.planetsmith`), version 2.3.0 or newer

Roads of the Rim (Continued) and Rails and Roads of the Rim (Continued) are supported but not needed.

## Building

The project references Planetsmith's DLL from a checkout next to this one, so clone both into the same folder and build this one.

```powershell
git clone https://github.com/aspctt/planetsmith
git clone https://github.com/aspctt/planetsmith-addon-settlements
dotnet build planetsmith-addon-settlements/src/PlanetsmithSettlements.csproj -c Release
```

RimWorld and Harmony are looked for in the paths at the top of the project file. Set your own with `-p:RimWorldDir=...` and `-p:HarmonyDir=...`, or add `-p:UseReferencePackages=true` to build without the game.

## Licensing

This work is licensed under the [GNU General Public License, version 3 or (at your option) any later version](https://www.gnu.org/licenses/gpl-3.0.en.html). See [LICENSE](./LICENSE), and the copyrights and trademarks in [NOTICE](./NOTICE).

## Credits

* aspctt: design, programming, project lead
* Andreas Pardeike (brrainz): Harmony runtime patching library: [github](https://github.com/pardeike/Harmony)
