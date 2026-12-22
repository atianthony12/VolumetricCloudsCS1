<div align="center">

# Volumetric Weather

**Volumetric clouds, weather and fog for Cities: Skylines.**

<img src="Workshop/Screenshots/SunriseLightning.jpg" width="820" alt="Clouds lit by the rising sun over a city, with a lightning bolt">

[![Cities: Skylines](https://img.shields.io/badge/Cities%3A%20Skylines-mod-01ABF8)](https://store.steampowered.com/app/255710/Cities_Skylines/)
[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-subscribe-1b2838?logo=steam)](https://steamcommunity.com/sharedfiles/filedetails/?id=3805863507)
[![Requires Harmony](https://img.shields.io/badge/requires-Harmony-blue)](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402)
![Platforms](https://img.shields.io/badge/platforms-Windows%20%C2%B7%20Mac%20%C2%B7%20Linux-informational)
![Languages](https://img.shields.io/badge/languages-EN%20%C2%B7%20ES%20%C2%B7%20FR%20%C2%B7%20ZH-informational)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)

</div>

Real 3D clouds that cast shadows on your city and follow the game's weather, with their own rain,
lightning, rainbows and fog.

**Install:** subscribe on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3805863507)
(it needs [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402)). Without
Steam, put the `VolumetricClouds` folder from the latest [release](../../releases) in
`%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\` and enable it in Content Manager →
Mods. Use one copy only. In a city, **F4** opens the panel and **Shift+F4** hides the weather while
you build.

## Features

- **Clouds**: volumetric clouds with real shadows on the ground and buildings, 5 cloud styles,
  glowing sunsets and your own cloud colors. Optional distant clouds and clouds curving down to the
  horizon.
- **Weather**: follows the game's weather, or set it yourself. Rain falls from the clouds that are
  raining, and its sound and the wet roads follow the showers (snow on winter maps). Lightning,
  rainbows and waterspouts.
- **Fog** (optional): volumetric fog that changes with the weather, lifts in the morning, fills
  valleys and drifts in from the sea.
- **Extras** (optional): smaller light halos at night, trees that move in the wind.
- **Settings**: different values for day, sunset, night and overcast, profiles for your favorite
  skies, 4 panel looks, and English, Spanish, French and Simplified Chinese.

<table>
  <tr>
    <td><img src="Workshop/Screenshots/PlaneView.jpg" alt="A city seen through a gap in the clouds from above"></td>
    <td><img src="Workshop/Screenshots/VolumetricFog.jpg" alt="Volumetric fog over a city"></td>
  </tr>
  <tr>
    <td><img src="Workshop/Screenshots/Halos.jpg" alt="Street light halos at night"></td>
    <td><img src="Workshop/Screenshots/TreesMovement.jpg" alt="Trees moving in the wind"></td>
  </tr>
</table>

## Settings

The panel has seven tabs: Now, Clouds, Distant clouds, Fog, Light, Weather and Halos. Every row has
a reset button, and some have a **clock** button (different values for day, sunset and night) or a
**cloud** button (clear sky and full overcast). **Profiles** at the top save the whole sky under a
name, as plain XML files that are easy to share.

Graphics options are in Options → Volumetric Weather: a **Quality preset** (Low, Medium, High or
Custom), **Smoother clouds**, and **Simpler clouds** for older graphics cards, which the mod also
switches to by itself when it needs to. The quality preset is on the panel's **Now** tab too. Classic is the cheapest cloud style, and the fog is off by
default.

## Compatibility

Tested with AD Cloud Replacer, Render It!, Theme Mixer, Play It! (its sliders drive the sky), Fog
Controller, Intersection Marking Tool, Tree Control and
[Unified UI](https://steamcommunity.com/sharedfiles/filedetails/?id=2966990700). The game's weather
is only read, never changed, and everything the mod changes on the game's objects is put back when
the city unloads. It doesn't run in the editors or in scenarios.

- **Platforms**: Windows (Direct3D 11, or OpenGL with `-force-glcore`), Mac (Metal) and native
  Linux (OpenGL 3.3). Proton and the Steam Deck run the Windows version. Mac and Linux get less
  testing.
- **Saves**: each city keeps a small record of its sky (the cloud pattern and where you moved it)
  under the mod's own key. Removing the mod shouldn't corrupt your saves, but keep backups of the
  cities you care about.
- **Limitations**: cloud shadows come from the sun only, 100% intensity is a heavy overcast rather
  than a sealed one, and other cameras (such as reflections) draw the clouds too.
- **For mod authors**: other mods can read the city's wind from `VolumetricClouds.Sky.WeatherWind`.

## Reporting a bug

[Open an issue](../../issues) with what happened, the game's log and the mod's log. Both start fresh
at every launch, so copy them before restarting the game.

- **The game's log**: `output_log.txt` in the game's `Cities_Data` folder (Steam → Manage → Browse
  local files). On a Mac `~/Library/Logs/Unity/Player.log`, on Linux
  `~/.config/unity3d/Colossal Order/Cities_Skylines/Player.log`.
- **The mod's log**: `VolumetricClouds.log`, after ticking **Detailed logging** in the options. It
  sits in the game's data folder with the settings (`VolumetricClouds.xml`) and profiles
  (`VolumetricCloudsProfiles`): `%LOCALAPPDATA%\Colossal Order\Cities_Skylines` on Windows,
  `~/Library/Application Support/Colossal Order/Cities_Skylines` on a Mac,
  `~/.local/share/Colossal Order/Cities_Skylines` on Linux.

## Translations

Every text is in [`VolumetricClouds/Localization/en.xml`](VolumetricClouds/Localization/en.xml). To
add a language, copy it under the game's code for it (`de.xml`, `pt.xml`...) and translate the text
between the tags; the comment at the top explains the rest. Corrections from native speakers are
welcome.

## Building

Clone with `--recurse-submodules`, then `dotnet build VolumetricClouds/VolumetricClouds.csproj`
(it deploys to the game's Mods folder). The compiled shaders are in the repo; after changing one,
run `.\build-bundle.ps1` (Unity 5.6.6). Details in [BUILDING.md](BUILDING.md).

## Credits

Written from scratch on published techniques, mainly Guerrilla Games' Horizon Zero Dawn clouds and
blackrack's EVE-Redux (no code from them is included). Distant-cloud photos from
[Poly Haven](https://polyhaven.com) (CC0), icons based on [Lucide](https://lucide.dev) (ISC).
Includes UnifiedUILib by kianzarrin and CitiesHarmony.API by boformer, thanks to both. Everything
is credited in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

This mod was made with substantial help from AI. I set the goals, made the design decisions, and
did all of the in-game testing and tuning.

## License

[MIT](LICENSE), copyright © 2026 ant8163, except the halo shaders (`LightHalo.shader`,
`LightHaloDynamic.shader` and a few lines of `FogLamps.shader`) and the parts of the tree shaders
(`Trees*.shader`, `TreesDefault.cginc`, `TreesGroup.cginc`) rebuilt from the game's own shaders for
compatibility. Those are the work of Colossal Order Ltd., see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

<sub>Cities: Skylines is © Colossal Order Ltd., published by Paradox Interactive AB. Unity is a
trademark of Unity Technologies. This is an unofficial fan-made mod, not affiliated with or
endorsed by either. Apart from the ported shader code, this repository holds no game code or
assets: the game's DLLs are referenced from your own installation and never copied.</sub>
