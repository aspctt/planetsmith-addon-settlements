# <p align=center style="text-align: center;"> Planetsmith - Settlements Addon </p>

<p align="center" style="text-align: center;">
	<img alt="Status" src="https://img.shields.io/badge/Status-In_development-orange">
	<img alt="Available for" src="https://img.shields.io/badge/Available_for-1.7-blue">
	<img alt="License" src="https://img.shields.io/badge/License-GPL--3.0--or--later-red">
</p>

## Description

An addon for [Planetsmith](https://github.com/aspctt/planetsmith) that takes over settlement placement and road generation when a world is made. It is in development and there is no release yet.

## Planned

* **Settlements on land that suits them**: rivers, coasts and farmland for most factions, and other ground for those that would pick it.
* **One road network** instead of random roads, from long highways down to dirt paths, with lesser roads splitting off greater ones.
* **Roads that lead somewhere**: they end at a settlement or pass through it on the way to the next one. Places deep in the mountains may go without.
* **Long railways** with Rails and Roads of the Rim (Continued).

## Dependencies

* [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) (`brrainz.harmony`)
* [Planetsmith](https://steamcommunity.com/sharedfiles/filedetails/?id=3773634615) (`aspctt.planetsmith`)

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
