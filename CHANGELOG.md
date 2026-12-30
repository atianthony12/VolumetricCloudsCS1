# Changelog

Notable changes to Volumetric Weather. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Each Workshop upload is one version
below; the mods list shows it after the mod's name, and the first line of
`VolumetricClouds.log` gives it with the exact build.

## 1.7.1 — 2026-12-30

### Changed

- The *Auto*, *Mixed*, *Soft* and *Cumulus* cloud styles draw a layer of Classic clouds beside their own, and that layer now
  has the shape the *Classic* style got in 1.7.0: clouds of different heights with uneven tops, instead of blocks with steep
  sides and one flat top. A little more sun gets through between the clouds. There is no setting for it: everyone who uses
  one of these styles sees it from the Medium quality preset up (*Auto* is what High's defaults use). On the Low preset and
  with *Simpler clouds* these four styles look as before, and so does the *Classic* style.

- With Light and Shade's sky and a profile tuned for it, daylight clouds have **white, sunlit sides** and keep the shadow in
  their folds. Scattered clouds take the most sun, up to about 40% cover, and it eases down as the sky closes to a full
  overcast. Light and Shade 0.1.8 makes them whiter still. Without Light and Shade nothing changes here.

- With Light and Shade, rain streaks and distant showers look less bright in strong daylight. Rain still catches
  light from streetlights and lightning.

### Fixed

- Removed the Quality preset tooltip that overflowed the Now tab.

## 1.7.0 — 2026-12-22

Clouds that form and fade, better looking Classic clouds, a soft horizon, defaults that follow the quality preset, sharper
and steadier clouds on large screens, and fixes for snow, fog, wet roads, lights and Macs. No setting is new; the
*Quality preset* is now in the in-game panel too. Your changed settings, profiles and saved cities carry over; only *Distant
clouds* are stored in a new way, and converted for you (see Changed). Waterspouts are gone (see Removed). **If you use the mod's defaults and never
changed anything, you get the new defaults the first time you start this version** (see Changed). Two looks change for
everyone: the shape of the Classic clouds (one slider for it is gone, see Changed), and the clouds near the horizon.

### Added

- Clouds form and fade: clouds slowly fade away and new ones grow in their place, at different times in different
  parts of the sky, while the amount of cloud stays the same. About one cycle every 8 minutes of game time; it follows
  the game's speed and stops while paused. It is simply how the clouds behave now, with no setting: every player on
  the Medium quality preset or higher sees it, in every city and save, including the far sky of *Curved clouds* and
  cloud fragments. The Low preset and *Simpler clouds* keep still clouds as before. A save keeps where the clouds
  were in their cycle.
- A soft horizon: near the horizon the clouds dissolve into the air instead of ending on a line, in every cloud style
  and on every quality preset, with no setting. Where *Curved clouds* are on, they draw the sky down to the horizon as
  before and the haze stays away. Not drawn with *Simpler clouds*. In an open sky, clouds more than about 4 km away also
  keep more of their light and shade than in 1.6.1, where the distance washed it out; a closed sky and the near clouds don't
  change.
- A view from the clouds' height and over them (a camera mod such as ACME gets there): the clouds are bright and solid instead
  of dark, grainy and see-through, the soft horizon stays (the haze starts past the map's edge, never on the map), and the
  clouds thin out past the map instead of repeating without end. For everyone, with no setting, at about 0.3 ms a frame at 4K, only up
  there; from the city nothing changes. Where *Curved clouds* are on, the clouds still go on to the horizon and the end of the
  map shows as before. Not with *Simpler clouds*.
- A safe stop after a game update: at start-up the mod checks that the game still has everything it changes and
  reads. If a game update has changed any of it, or the mod's changes to the game can't be put in place (another
  mod in the way, for example), the mod undoes its changes, runs nothing, and says so once in a message and on its
  options page, instead of risking errors. The message names a game update only as a possible cause. Only this
  mod's own changes are undone, never another mod's, and an undo that fails is tried again later. Your settings,
  profiles and the sky saved in your cities are left untouched, and the mod works again once it is updated.

### Changed

- The *Classic* cloud style looks more like real clouds: a broad base under a narrower, uneven top and softer edges, instead
  of flat, blocky slabs. Small clouds stay lower than big ones, and a wide cloud has humps of different heights instead of
  one flat top. It is built in, on every quality preset (Low too), at about the same cost. Everyone who uses *Classic* sees
  it, more so with a thicker cloud layer. A fully covered sky, and *Simpler clouds*, look as before.
- The other cloud styles (*Auto*, *Mixed*, *Soft*, *Cumulus*) draw a layer of Classic clouds beside their own, and that layer
  always has the natural shape now. The *Natural Classic clouds* slider that set it is gone: it is built in, as at 100%. If
  you had it lower (it was 0% for everyone who had the mod before 1.6.0), that layer looks thinner toward its edges and
  rounder than before. On the Low quality preset and with *Simpler clouds*, which never drew it, nothing changes. The value
  in `VolumetricClouds.xml` and in your profiles is ignored; nothing else in them changes.
- The mod's defaults follow the *Quality preset*. Low and Medium use the lighter ones (until now *(old defaults)*, with the
  Classic clouds); High uses the more detailed ones (until now *(new defaults)*). The profile list shows one *(mod
  defaults)* entry in place of those two. Picking another preset changes the look too, but only while *(mod defaults)* is
  picked with nothing changed: your own profiles and unsaved changes stay as they are.
  New installs and *Reset all* get the defaults of the preset picked for the computer (Low or Medium), and the welcome
  message offers High.
- **Players on the mod's defaults move to the new ones**, once, the first time this version starts: only if the sky is still
  exactly 1.6.1's *(new defaults)* or *(old defaults)*, with nothing changed. You get the ones for your *Quality preset*, so on
  Low and Medium the more detailed clouds of *(new defaults)* become Classic clouds; pick High to have them back. On *Custom*
  you keep the kind of clouds you have, with the new values. Your own profiles, and a sky with any change of yours, stay
  exactly as they are.
- The *Quality preset* is also on the *Now* tab of the in-game panel, so you see the change as you pick it. It is the same
  setting as on the options page. *Custom* shows the settings behind it in both places: *Cloud and fog quality*, *Cloud
  shadow resolution*, *Cloud shadow updates* and *Cloud drawing size*.
- The one-time message offering existing players the new defaults is gone, now that there is one set of *(mod defaults)*.
  The welcome message for new installs stays, with shorter text.
- The defaults for High no longer curve the clouds under an overcast sky (*Curved clouds* was 150% there): the soft horizon
  takes its place. A sky that has *Curved clouds* on keeps them.
- New default values, for new installs, *Reset all*, everyone who picks *(mod defaults)* and players who never changed the
  defaults (see above):
  - Clouds are brighter in clear and partly cloudy weather. *Cloud brightness* under a clear sky is 275% by day and 200% at sunset
    on Low and Medium (150% before), and 240% by day on High (205% before). The values for an overcast sky are the same.
  - On Low and Medium the clouds are higher and thicker: 1300 m up and 700 m thick, as on High (750 m and 400 m before).
  - Light halos (*Use the replacement light halos*), *Wet roads and ground in rain* and *Trees move in the wind* are on, on
    every quality preset. Low and Medium had them off. They look the same as on High.
  - *Dynamic distant clouds* is on, on every quality preset. While distant clouds are on they take about 53 MB of graphics
    memory, and the game may pause for about half a second when they are first needed.
- With Light and Shade 0.1.5 or later drawing its own sky, *(mod defaults)* are tuned for that sky: other values for the
  brightness of the clouds, rain and fog, and for the light halos. The cloud style still follows the *Quality preset*: Classic
  clouds on Low and Medium, the more detailed ones on High. It is checked when a city loads, and the defaults go back to the
  usual ones when Light and Shade, or its sky, is off. Only *(mod defaults)* with nothing changed follow along: your own
  profiles (a "Light and Shade" profile too) and unsaved changes stay as they are. Without Light and Shade nothing changes.
- *Dynamic distant clouds* shows distant clouds more often: about two thirds of the time in fair weather, instead of a
  third, with shorter waits between them. Everyone who has it on sees this.
- *Ignore the game's weather* on the Now tab is now called *Override cloud cover*: it only sets how cloudy the sky
  is, and never changed the game's own weather. It works as before, and your setting is kept.
- *Wind direction* on the Now tab no longer offers *Follow the game slowly*. If you had picked it, the clouds now follow
  the game's wind (*Follow the game*); pick *Fixed* to keep them moving one way.
- Distant clouds show one picture at a time. Each kind's slider now fades its one picture in and out, so the
  clouds keep their shapes at every value (until now the slider swapped one photographed sky for another, and
  values in between laid two over each other). The sky
  changes picture now and then as it travels, with a short fade, instead of always showing two at once.
  Existing values are carried over as about the same amount of cloud (the four rows are stored under new names in
  `VolumetricClouds.xml` and profiles; older files and profiles are read and converted). Cirrus shows one picture
  for now, a thinner one than before: a cirrus value set before this update shows less cloud. With *Dynamic
  distant clouds* on, the same amounts now thin and thicken one sky instead of blending skies.
- Distant clouds look much better. They have light and shade of their own now (bright tops, gray undersides, folds) instead
  of one flat white. They are no longer drawn out into long smears as they travel: a cloud was stretched up to almost five
  times its length, most of all right after a city was loaded, and is now stretched by less than half at most (a little more
  for a moment after the wind turns sharply). For that they
  drift more slowly across the sky, and the picture changes more often. All six pictures were cut out of their photos
  again: poles, treetops and smudges left in them are gone (a slanted white stick stood alone in the *Cirrus* sky), and dark
  undersides are no longer see-through. Every player who has distant clouds on sees this, with no setting to change. The mod
  gets about 1.5 MB smaller; distant clouds take about 11 MB more graphics memory while they are on.
- Thunderstorms on Macs with Apple Silicon no longer stutter now and then. Lightning keeps a map of where the clouds
  are, and each update of it froze the game for a moment; the map is now copied in the background. Windows, Linux and
  Intel Macs keep reading it as before. Thanks to [thedevdavid](https://github.com/thedevdavid) for the fix.
- Sharper clouds on 4K and other large screens (1600 lines or more) with *Cloud drawing size* on *Balanced*,
  *Fastest* or *Automatic*: the clouds are drawn as before but built up over the frames at a finer size, so they look
  a little crisper, most of all while the camera moves, at about the same cost. *Sharpest* and smaller screens look
  exactly as before.
- The mod's own work on the processor is a little lighter. Until now every version went out without the compiler's
  optimizations; they are on from this version. Nothing looks different, and settings, profiles and the sky saved in
  your cities stay exactly the same. Thanks to [thedevdavid](https://github.com/thedevdavid) for finding it.

### Removed

- Waterspouts, and *Waterspout chance* on the Now tab. The small funnels under clouds over the sea were only to look at,
  few players ever noticed them, and the mod had to check extra code for them each time a city loads. Nothing else changes:
  the value in `VolumetricClouds.xml` is ignored, and your other settings, profiles and saved cities load as before. The
  tornadoes of the Natural Disasters DLC are the game's own and stay as they are.

### Fixed

- The in-game panel can no longer get lost above the top of the screen. A tab with many groups open could grow taller
  than the screen, and dragging the panel then pushed its title bar out of reach, until the city was loaded again. The
  panel now always stays on the screen, also after a change of resolution or UI size, and a tab too tall for the screen
  scrolls. Tabs that fit look and work as before.
- Grainy, blocky clouds while the camera moves. With *Smoother clouds* on, sliding the camera sideways or circling a spot
  could turn the clouds grainy, with blocky edges, most of all at low frame rates and on 4K and other large
  screens (1600 lines or more). The clouds are now rebuilt smoothly there. A still or turning camera looks the same as
  before, and no setting changes.
- Rain and fog together: buildings in fog no longer show as lighter cut-outs when it rains where you stand (rain
  alone and fog alone look exactly as before).
- Wet roads no longer turn grainy as they dry. Each spot's material (hard and shiny, or porous and darker) is now
  judged from its surroundings, not pixel by pixel, so a road's texture no longer flickers between the two. Where the
  lights are a different colour from the one assumed (white street lamps at night, for example), roads are no longer
  taken for soil: they stay shiny and keep their puddles. Where the light is the colour assumed, the puddles stay where
  they were.
- Trees, poles and cars mirrored in puddles keep their shape instead of trailing dark smudges down the water.
- Wet roads near water no longer flicker, even while the game is paused, with an anti-aliasing that shifts the picture a
  little each frame (Light and Shade's temporal one, for example). How wet such a road looked changed with every shift.
- Light flares: the rays and the glow close around lights that shine in every direction no longer fade away when
  seen from one side. They now show at full strength from every side. Street lamps and other spotlights look exactly
  as before.
- Snow on winter maps: the falling snowflakes near the camera show over the whole view again. The clouds, fog and
  distant snowfall were drawn over them, so they only showed against the sky and nearby buildings. Rain was not affected.
- Clouds with Light and Shade's own sky (its *Sky override* on) no longer have to wash out into flat white by day:
  their sunlit tops can stay brighter than the sky while their shaded parts keep their depth. The mod defaults turn it on
  with Light and Shade 0.1.5 or later (see Changed), and so does Light and Shade's own profile for this mod once that
  update has changed it. Until then, with any other profile, and without Light and Shade, the clouds look exactly as before.
- Quality preset on Macs with an Apple Pro, Max or Ultra chip: a new install and *Reset all* now start on Medium
  instead of Low. The game reads the same small amount of graphics memory on every Apple chip, so all of them started
  on Low. Macs with a base M1, M2, M3 or M4 chip still start on Low, and existing settings keep the preset they have.
  Thanks to [thedevdavid](https://github.com/thedevdavid) for the fix.

## 1.6.1 — 2026-11-20

Fixes for lightning, wet ground and cloud shadows, new mod defaults for a few settings, the old defaults back as
a built-in profile, a switch for wet ground, and quality presets that do more. One setting is added (*Wet roads
and ground in rain*, on for everyone) and none is removed or renamed: profiles and saved cities stay exactly as
they are, and so does `VolumetricClouds.xml`, except for the *Cloud drawing size* of players on the *Low* or
*Medium* quality preset (see Changed).

### Changed

- New mod defaults: *Rain curtains under clouds* 200% (was 100%); *Rain curtain brightness* at night 200% (was
  100%); *Shadow fullness* 1.75x (was 0.5x); the flare's *Distant lights: strength* 100% (was 70%); *Brightness
  difference between clouds* 50% (was 0%); *Glow and softer shade* 100% at night and under an overcast sky by day
  and at night (was 150%); *Clouds hide the sky* 50% at every time and weather (was 0% by day and at sunset, 100%
  at night); *Trees move in the wind* on (was off), at moderate values: *Wind strength on trees*, *Gusts*, *Leaves
  and branches move*, *Leaves blown about in strong wind* and *Dust in strong wind* 75% (were 100%), *Wind covers the whole map* on. Existing players keep their own values; the one-time message offering the new defaults shows once
  more (to players who already answered it in 1.6.0 too), and new installs start with them.
- Two built-in profiles at the top of the profile list, in place of *(mod defaults)*: *(new defaults)*, the
  mod's defaults, and *(old defaults)*, the defaults from before 1.6, lighter on the graphics card. They work like
  saved profiles (unsaved changes, *Revert* and each row's reset button follow them) but can't be saved over or
  deleted; *Save* on one makes a new profile. A new install and *Reset all* start on *(new defaults)*. An
  existing player with no profile picked whose sky is one of them sees it picked; everyone else keeps their pick.
  Going back to an older version with one of them picked simply leaves no profile picked.
- *Wet roads and ground in rain* (Weather tab, heading the *Wet ground* group): a switch for the whole wet ground,
  roads, puddles, grass and trees; off, everything stays dry and the three sliders under it are greyed. On for
  everyone, so nothing changes for existing players; off in *(old defaults)*.
- The one-time message offering the new defaults now says, in yellow, that they ask a bit more of the graphics
  card and that *(old defaults)* is there if the game feels slower. New installs get a welcome message the first
  time they open the panel, with *Keep new defaults* and *Try old defaults*.
- The *Quality preset* now also sets the *Cloud drawing size*: *Low* draws the clouds at a quarter of the screen,
  *Medium* at a third, *High* at half (the size everyone had). *Low* also leaves out *Softer cumulus*, *Natural
  Classic clouds*, *Cloud variety* and the glow above 100% of *Glow and softer shade*; their rows are greyed under
  it and come back with any other preset. Until now *Low* only took fewer steps, and was still slow on a weaker
  graphics card with the mod defaults' sky. *Cloud drawing size* shows on the options page under *Custom*, with
  the preset's other settings. For existing players: on *High* nothing changes; on *Low* or *Medium* the clouds
  are drawn at the preset's smaller size from now on (faster, the finest wisps softer); whoever chose a drawing
  size by hand keeps it, and the preset reads *Custom*.

### Fixed

- Our own lightning now lights the city. Until now only the game's few strikes did; the many strikes of ours
  flashed in the clouds and left the ground dark. A stroke to the ground lights the city as the game's own strike
  does, a flash inside the cloud more faintly, both following *Lightning brightness*. Nothing changes with
  lightning off or an info view open.
- Wet roads, puddles and spray from wheels only where it has actually rained. The game keeps one wetness for the
  whole map, so the whole city was wet, even far from the rain under a clear sky. Each part of the city now gets
  wet under the rain and dries afterwards by the game's own rule. With *Rain sound, wet roads and road snow follow
  the clouds* off, the whole city is wet as before.
- Lightning comes out of the clouds as they are drawn: a stroke to the ground starts inside thick cloud instead of
  sometimes above the cloud or in clear sky, and bolts running sideways (crawlers, cloud-to-cloud bows) run along
  the underside of the clouds instead of under them. The game's own strikes still land where the game puts them.
- Cloud shadows of tall clouds (*Cumulus*, *Mixed*, *Auto*, especially with *Cumulus height* and *Cloud variety*)
  have soft edges again instead of blocky ones. *Classic* clouds up to 800 m thick (the default is 700 m) cast
  exactly the shadows they did; thicker ones get the same finer shadows. These finer shadows are redrawn a little
  less often, so they cost about what they did.
- Fog and rain curtains seen together blend by distance: from inside a fog layer in heavy rain, the far fog no
  longer shows as a bright band in front of the rain, and nothing jumps as the camera rises out of the fog. Rain
  alone or fog alone looks exactly as before.
- *Cloud variety* now works on its own. In 1.6.0 it only showed when *Softer cumulus*, *Natural Classic clouds* or
  a *Glow and softer shade* over 100% was also on; with all of those off, the row changed nothing.
- With the game's classic fog switched on by another mod (for example a "static fog" option), the far clouds near
  the horizon no longer turn teal over a grey sky: they fade into the fogged sky behind them. Without it, nothing
  changes.
- While our bolt replaces the game's, the light of the game's own strikes keeps its colour (it turned white).
- The distant clouds near the horizon no longer turn grainy while lightning flashes somewhere in a storm: only the
  clouds a flash lights catch up with it quickly; the rest of the sky stays as smooth as without the flash.

## 1.6.0 — 2026-11-19

New cloud shapes (*Cloud variety*, *Softer cumulus*, *Rounded cumulus bases*, *Natural Classic clouds*), rain that
leans with the wind with finer drops, wet roads and puddles, spray from wheels, travelling storms and more varied
lightning, a flare around lights, much faster *Smoother clouds* at 4K and under supersampling, and new mod defaults
with a one-time message offering them. Existing players keep their sky: every new cloud-shape row reads 0% from an
older file, and their profiles read the same. What they do see change: the rain, lightning, wet ground and storm
rows come in on at 100% (0% gives the old look), soft clouds under Mixed and Auto are as bright as the heaps, and
the flare shows on lamps for players with the replacement halos, and the in-game panel shows every tab. Two rows
leave `VolumetricClouds.xml`: `ShowAdvancedInPanel` and the test row `SmootherCloudsSharp`. Nothing in saved cities changes.

### Added

- *Cloud variety* (Clouds tab, under the cumulus rows, 0%): some stretches of sky grow tall towering cumulus, others
  keep flat, small ones, the cloud bottoms on one level. Cumulus, Mixed and Auto. `VolumetricClouds.xml` gains one
  line, `CloudVariety` (0% for existing players: nobody's sky changes; 50% in the new mod defaults).
- *Wind covers the whole map* (Weather tab, Trees, off): with *Trees move in the wind* on, every tree on the
  map sways with the full wind wherever it stands. Off, as before, each tree gets the game's share by its
  height, so trees in hollows and among tall buildings barely move or stand still. On, Tree Control's sway
  factors no longer change our wind; gusts still roll across the map and small trees still move less.
  `VolumetricClouds.xml` gains one line, `TreeWindEverywhere` (off): nobody's trees change.
- *Lightning variety* (Weather tab, Lightning, 100%): bolts come in many shapes (forked into limbs that land
  apart, heavy single strokes, thin bushy ones, strokes that die in the air, crawlers running in the cloud base,
  short bows from cloud to cloud, both only where there is cloud overhead), a faint leader crawls down before most strokes flash, colours range from
  blue-white to violet, pink and warm white, far strikes look dimmer and pinker, strikes come in bursts and
  twins, and thunder cracks up close and rumbles far off. 0% gives every player's strikes exactly as before.
  This is on for everyone.
- *Storms* (Now tab, under the lightning): lightning now comes from storm cells that form upwind, pass over where you
  look and move away downwind (*Travelling storms*, the new default for everyone). *Around the camera* gives the
  lightning as it was. Like the rest of the Now tab it is not saved in profiles.
- *Wind on the rain* (Weather tab, 100% for existing players, 105% in the new mod defaults): the rain streaks lean
  with the city's wind instead of always leaning like the rain curtains. In the weather's own wind that is about
  as much as before (20 to 25 degrees in full rain), less in a light breeze; only a gale set on the Now tab or a
  waterspout nearby leans them steeply, and never past 50 degrees (60 in a gust). Gusts sway the rain a little
  and sweep heavier bands past. 0% = the streaks exactly as before.
  *Finer rain* (on): drops of different sizes, speeds, lengths and brightness, a few falling right in front of
  the camera, twice the drops near the camera and a middle distance of its own, sheets of heavier and lighter
  rain drifting by with the wind, drops that wind a little on the way down so no two streaks are quite parallel,
  splashes where drops land on the ground, rain lit by street lights and car headlights at night and by
  lightning (with the fog off too; the fog is lit only by its own setting, as before; the lit drops show whatever
  *Streak brightness* says, down to half), and no rain or splashes under roofs, canopies, bridges and elevated
  roads (a strong wind still blows some in under the edges).
  *Storm mist* (100%): in heavy rain and a strong wind, mist rolls low along the streets with the wind.
- *Wet roads and puddles* (Weather tab, new Wet ground group, 100%): in and after rain, roads and ground get
  darker and shiny, mirror the city and the sky, puddles form on flat ground and drops make rings in them.
  Bare ground and trees have their own sliders, *Wet grass and soil* and *Wet trees* (both 10%), so the
  countryside and the trees keep their colour while roads, paved and gravel lots and everything built get fully
  wet; wet leaves darken a little and shine instead of turning gray.
  *Spray from wheels* (100%): cars throw up spray and a trail of mist from wet roads.
- *Rain curtain brightness* (Weather tab, Rain, 100%, with a clock): how bright the rain curtains under the
  clouds are, by day, at sunset and at night, so they can dim a city's lights at night instead of glowing over
  them. `VolumetricClouds.xml` gains three lines (`RainCurtainLight`, `...Sunset`, `...Night`, all 100%): nobody's
  rain changes.
- *Rounded cumulus bases* (Clouds tab, under *Cumulus height*, shown with Cumulus, Mixed and Auto, 0%): the bottoms
  of the Cumulus heaps form the way their tops do, rounded and uneven from heap to heap, instead of every heap
  sitting on one flat line, widest right at the bottom. Nothing is cut away or bent: the heaps grow from a rounder
  shape, about as tall as before, and the sky holds about as much cloud, so their shadows follow by themselves. The flat slabs of the Classic layer among the heaps are not changed. Off under *Simpler clouds*.
  `VolumetricClouds.xml` gains one line, `CumulusBases` (0% for existing players: nobody's clouds change; 70% in the
  new mod defaults).
- *Softer cumulus* (Clouds tab, under *Rounded cumulus bases*, shown with Cumulus, Mixed and Auto, 0%): the edges of
  the Cumulus heaps go soft and wispy, frayed into strands near their bottoms and billows higher up, with a faint
  see-through fringe, like the Soft style's clouds, instead of hard-edged blocks. Their shadows follow. Off under
  *Simpler clouds*. `VolumetricClouds.xml` gains one line, `CumulusSoftness` (0% for existing players: nobody's clouds
  change; 60% in the new mod defaults).
- *Natural Classic clouds* (Clouds tab, under *Layer thickness*, 0%): the Classic clouds get thinner toward their edges,
  rounded on top and underneath, instead of flat slabs as thick at their edge as in their middle. No cloud gets taller
  than before and the sky holds about as much cloud; their shadows follow. It shapes the Classic clouds wherever they
  are drawn: the Classic style, and the Classic clouds beside the other styles' clouds. Off under *Simpler clouds*.
  `VolumetricClouds.xml` gains one line, `ClassicShape` (0% for existing players: nobody's clouds change; 70% in the
  new mod defaults).
- *Brightness difference between clouds* (Light tab, shown with Mixed and Auto, 0%): under Mixed and Auto the soft
  clouds were lit about half as brightly as the heaped clouds beside them, so they looked dark gray next to them.
  Now they are just as bright where the sun reaches them, while the sky as a whole keeps about its brightness (at
  low cloud cover the heaped clouds get a little dimmer to keep it). Raise the row for the difference back; 100% is
  the sky as it was. Near a full overcast it does nothing. This changes every Mixed and Auto sky.
  `VolumetricClouds.xml` gains one line, `CloudLightGap` (0%).
- *Smoother clouds* blends its frames a new way, so cloud edges, sides and tops no longer trail behind a moving
  camera. A small warning under it on the options page says that turning it off hurts performance, and the
  *Cloud drawing size* choices have plainer names (Sharpest, Automatic, Balanced, Fastest).
- Every new row above is a new line in `VolumetricClouds.xml`, and every one of them is ON for every existing player,
  at its middle value (100%), with travelling storms: set a row to 0% (or untick it) for the look from before. The
  new mod defaults (below) set some of them differently.
- **New mod defaults**, and a one-time message about them. A new install starts on a new sky: the Auto cloud style
  with taller, softer Cumulus clouds with rounded bases and more variety in their heights, natural Classic clouds,
  higher and thicker clouds, brighter clouds and fog, more glow inside the clouds, fainter shadows under thin
  clouds, a stronger glow under them at night, curved clouds under a full overcast, thinner and faster rain
  streaks, stronger and more varied lightning, and the replacement light halos with a softer flare. *Reset all* and *(Mod defaults)* in
  the profile list give it too. Existing players keep their sky exactly as it was, and their saved profiles too;
  the first time they open the mod's panel after the update, a message (in the panel's look) offers to try the new defaults. *Try new
  defaults* first saves any unsaved changes, into the picked profile or, without one, as a new profile named
  *Unsaved profile pre-1.6.0*, so you can always go back; *No thanks* keeps everything as it is. The message shows
  once. Your quality setting is not changed. `VolumetricClouds.xml` gains one line, `ModVersion`, the version that
  last showed its news.
- **Quality for a new install follows the computer**: Medium (it was High), or Low where the game's own shadows,
  level of detail or textures were lowered or the graphics card has under 4 GB. Never High on its own: pick it on
  the options page. Existing players keep their quality.
- *Cloud drawing size* (options page, under *Smoother clouds*, *Sharpest*): how large Smoother clouds draws
  the clouds before blending them. *Balanced* draws them nearly twice as fast at 4K, *Fastest* faster still,
  *Automatic* is the sharpest up to 1440p and Balanced above; the finest wisps get softer. `VolumetricClouds.xml`
  gains one line, `SmootherCloudsSize` (0, Sharpest, as before): nothing changes for existing players.
- *Flare around lights* (Halos tab, its own group): with the replacement light halos on, street and building lamps
  throw thin rays out from their light, as the eye sees a bright light at night: a few long spikes and many fine
  rays, in the lamp's own colour. The nearer and brighter the lamp, the longer its rays; far lamps get short
  sparkles. A lamp hidden behind a building throws none. Its rows: *strength* and *size* each for near lights
  (closer than *Near lights: closer than*) and for distant ones, *Ray thickness*, *Long spikes or fine rays*
  (0% only the fine rays, 200% only the spikes) and how many *Long spikes* (4, 6 or 8). Vehicles' headlights and
  tail lights get a slight flare too (*Vehicles: strength* 50%, *Vehicles: size* 75%). These rows can be set with
  the replacement halos off as well (except the two for vehicles): other mods that draw a flare round their own
  lights can take theirs from here, so one set of rows controls every flare.
  `VolumetricClouds.xml` gains nine lines: `HaloFlareNear` and `HaloFlareFar` (both 100%), `HaloFlareSizeNear`,
  `HaloFlareSizeFar`, `HaloFlareThickness`, `HaloFlareSpikes` (all 100%), `HaloFlareSpikeCount` (6),
  `HaloFlareVehicles` (50%) and `HaloFlareSizeVehicles` (75%). Players who use the replacement halos see the flare
  at once; 0% on the three strengths gives their lights exactly as before. Players without the replacement halos
  see no change. *Near lights: closer than* is no longer greyed with the halos off.
- Lightning bolts for other mods' reflections: a mod that draws its own reflection of the sky (Real Glass &
  Water's water) can now draw our bolts into it, so strikes reflect in the water.

### Changed

- The in-game panel always has every tab: *Show advanced options in the in-game panel* is gone from the options
  page. Weather and Halos are there for everyone, every tab's headings fold, and a row that does nothing at the
  moment shows grayed out instead of hidden. Its line, `ShowAdvancedInPanel`, leaves `VolumetricClouds.xml`.
- *Cloud position X / Y* moved from the Weather tab to the bottom of the Now tab, where everyone sees it (still
  this city's own, saved with it). *Override the wind* is now *Override wind*, and the Weather tab's heading *How
  the game's weather sets the cloud cover* is now *Weather cloud cover*.
- Rain at street lights is the mod's own. The glow round every light used to carry the game's own rain: a
  streak picture scrolling through it, the last of the game's rain still drawn. While the mod's rain is on, the
  glow keeps swelling in the rain as much as it did on average but shows no streaks; the rain seen at a lamp is
  the mod's drops, lit by the lamp (with *Finer rain* on, at night). This reaches every player with *Rain* on,
  with the replacement halos or the game's. On winter maps, where the game's snowflakes stay, nothing changes.
- *Glow and softer shade* (Light tab), a trial above 100%: from 100% to 200% the slider now lets the sun's light
  soak into the clouds the way it does in real ones, instead of making the glow and the shade stronger still.
  The clouds' bodies get brighter and softer, they shade like lit balls instead of bright shells (so their
  sunlit tops are a little dimmer), and thin cloud glows with the sun behind it. Up to 100%, where it is for
  everyone by default, nothing changes. A value over 100% in a settings file or profile now gets this light,
  with the glow and the shade at their 100% look. Not under *Simpler clouds* or the Classic style.
  Between 100% and 200% the shade inside the clouds is also softer: where one bump of a cloud shades the next,
  the grey no longer stops on a crisp line against the sunlit white but fades into it, as light scattered
  through a real cloud does, and the sunlit parts of the clouds get about a third brighter (up to twice as
  bright looking towards a low sun). It is strongest at 150% and fades out towards 200%, where the light
  through the clouds is already that soft by itself: 200% looks as before. A closed overcast keeps its light.
  Up to 100% nothing changes.
- The clouds draw faster for everyone, with the picture the same to the eye: the sun's light inside a cloud is
  worked out from fewer looks, the sky's from one, and a short way through a thin layer takes fewer steps. At
  4K the cloud pass is about 5 to 17% faster under Cumulus, Soft, Mixed and Auto, and about 18 to 36% faster
  under Classic at the mod's defaults. No setting changes; *Simpler clouds* draws as before. With *Glow and
  softer shade* over 100%, the sunlit sides of the clouds under Auto come out 2 to 3% darker.
- *Softer cumulus* costs 20 to 33% less than when it was added: the faint fringe and skin of the heaps take a
  simpler light. The clouds it draws are the same.
- With a mod that renders the game larger than the screen (Dynamic Resolution over 100%), *Smoother clouds* now
  draws the clouds for the screen's size, not for the larger render: at 200% it drew four times the pixels of
  any other player's clouds, to have them scaled back down. The clouds cost about a third of what they did there
  (and, with the next change, about an eighth: Auto with *Softer cumulus* at 4K and 200%, 71 to 94 ms a frame
  became 9 to 11), and their finest wisps are as soft as they are for everyone else. At 100% and under nothing
  changes.
- On a 4K screen (1600 lines or more), *Smoother clouds* now marches a quarter of the pixels it did and builds
  the picture up over a few frames, each frame's rays landing on other pixels. The clouds cost about a third of
  what they did there (Auto with *Softer cumulus* at 4K: 20 to 26 ms a frame became 7 to 9; Classic 4 to 8
  became 1 to 2). Cloud edges keep their detail, still and with the camera moving; the smallest holes of a far
  layer are a little softer, and after a jump of the camera the clouds sharpen over a few frames. Smaller
  screens draw as before. The faster choices of *Cloud drawing size* are smaller again there (Balanced: 640 x 360
  at 4K).

### Fixed

- Rain curtains no longer follow *Cloud brightness*. Raised at night to show the moon on the clouds' tops, it
  lit the rain under them up like day. The curtains now stay at the light they have at that row's default
  (150%), at every time of day and weather. Players who never moved *Cloud brightness* see no change; with it
  above 150% the curtains are dimmer than before, below it brighter. No settings file changes.
- A long profile name with an emoji in it could stop the game from drawing any new text until a restart (the
  profile list cut it short in the middle of the emoji); names are now never cut through one. A profile file
  whose name holds a broken emoji is no longer listed: the log says so, rename the file.
- A lightning bolt no longer shows dark lines in the rain and clouds behind it. Its faint parts (thin branches,
  the flicker between strokes) cut out the lit rain and cloud behind them; now only as much of the bolt does as
  is bright enough to be seen, so the clouds behind a faint part stay as they are.

## 1.5.3 — 2026-11-07

A new cloud style, Auto, that follows the sky; *Smoother clouds* much faster and now on for everyone;
all three kinds of cloud in Mixed; *Curved clouds* by the hour and the weather. `VolumetricClouds.xml`
gains six lines and loses two: `SmootherClouds` (on), and `CurvedCloudsSunset`, `CurvedCloudsNight`,
`CurvedCloudsOvercast`, `CurvedCloudsSunsetOvercast` and `CurvedCloudsNightOvercast` (each the value
`CurvedClouds` had); `CloudTemporal` and `CloudsToHorizon` leave it. What existing players see change:
*Smoother clouds* turns on once, Mixed gets heaps, and *Clouds to the horizon*'s band is gone. Profiles
saved before read the new rows the same way. Nothing in saved cities changes.

### Added

- *Cloud style* has a new choice, **Auto**: the style follows the sky. It is the Mixed sky with its
  proportions following the cover: mostly Soft's puffs in fair weather with a few stretches of Cumulus
  heaps, the heaps spreading as the cover rises, and exactly Cumulus from 92%, with no jump. *Classic
  layer* and the Cumulus rows apply. The other styles stay yours to pick, and nobody's style changes.
  Under *Simpler clouds* Auto is drawn Classic, as Soft and Mixed are. `VolumetricClouds.xml` gains no
  lines: `CloudStyle` takes the new value 4.

### Fixed

- *Smoother clouds* was much slower than it should have been: every pixel was also marched at full
  size and the result thrown away. With it on, frames take about a quarter of the time in a sky full of
  cloud, in every cloud style, and the picture is the same.

### Changed

- The clouds cost about 15-20% less to draw, with *Smoother clouds* on or off: far clouds and the depths of
  a cloud use a little less of their light. The picture is very nearly the same.

- *Smoother clouds* is now on, as it is now the faster way to draw the clouds. **It is on for everyone after
  this update, including players who had it off**: the setting is saved under a new name
  (`SmootherClouds`; the old `CloudTemporal` line is read no more and leaves the file). To get the old
  clouds back, untick *Smoother clouds* on the mod's options page; it then stays off.

- *Mixed* now has all three kinds of cloud at once: a third of the sky leans to Cumulus's heaps, beside
  the stretches of Soft's puffs and of the Classic layer, each lit at its own level. The heaps go at the
  top, so a full overcast is what it was. *Cumulus size*, *height* and *amount* now show under Mixed.
  **Anyone already on Mixed sees heaps appear** after this update, and Mixed costs more to draw. Their
  files and saves are untouched; rain falls as it did.

- *Curved clouds*: the noise that carves the clouds no longer repeats across the far sky. Past 20 km from
  the map's centre it is read in cells about 2.5 km wide, each from its own place, so its grid stops
  showing as a regular texture toward the horizon. The weather map's own patches are as they were.
- *Curved clouds* under Light and Shade's sky below the horizon: the clouds carry on past the curved
  ground's horizon, down to the map's edge, instead of ending there on a straight line. Without Light
  and Shade, or with its haze look, they end at the horizon as before.
- *Curved clouds* has the clock and cloud buttons now, so it can differ by day, sunset and night and
  between clear sky and overcast. Its Overcast values come in between 70% and 90% cloud cover, half way
  at 80%: Clear sky 0% with Overcast 100% is flat clouds until the sky closes up. A settings file or
  profile without them gives every one of the six the value it had, so nobody's sky changes.
- *Curved clouds* under 25%: the clouds come out to the horizon gradually over 0-25% instead of all at
  once at the first step above 0, so a value that changes with the weather or the hour never jumps.
  From 25% up they are as they were.

### Removed

- *Clouds to the horizon*: the band of cloud under a full overcast. *Curved clouds*, now settable for
  overcast alone, takes real clouds to the horizon instead. A file or profile that has it still loads
  and the value is ignored; players who had it on lose the band.

## 1.5.2 — 2026-11-02

Curved clouds out to the horizon (a trial), glare round near lamps, trees that move in the wind
(experimental), one wind for the whole city that other mods can read, simpler clouds for older
graphics cards, a check that the clouds really draw, and a new round button. `VolumetricClouds.xml`
gains sixteen lines and loses one: `CurvedClouds` (0%), `SimplerClouds` (off), `TreeWind` (off) with
`TreeWindStrength`, `TreeGusts`, `TreeFlutter`, `TreeStorms`, `TreeLeaves` and `TreeDust` (100%),
`WindOverride` (off) with `WindStrength`, `HaloGlare` (10%), `HaloGlareSize` (170%),
`HaloGlareDistance` (600 m) and `HaloGlareDynamic` (on), and `IconPlace`, which takes the place of
`ShowInUnifiedUI` (with that off, the mod's own button stays). Off, the new rows change nothing; the
one new look players already get is the faint glare round near lamps, and only with the replacement
halos on. Profiles saved before read the new rows at those values. Nothing in saved cities changes.

### Added

- *Curved clouds* (the panel's Weather tab, a trial; its final form is not decided yet): the cloud layer
  follows the curve of the Earth, so the clouds carry on down to the horizon at any intensity instead
  of ending a degree or two above it. 100% is the real Earth; higher bends them down sooner. Past
  ~20 km from the city's centre the sky no longer repeats the same clouds: it is made of large
  patches, each a different part of the pattern, turned its own way, and weather fronts out there
  leave stretches of clear sky and of overcast whatever the city has. The city's own sky, its
  shadows and its rain are unchanged. While it is on, *Clouds to the horizon*'s band is not drawn. Off by default: a `VolumetricClouds.xml` or a
  profile without it reads it as off, and nothing changes until a player moves the slider.
- *Glare around near lamps* (the Halos tab, with *Glare: size* and *Glare: closer than*): with the
  replacement light halos on, street and building lamps near the camera get a soft glow that hugs
  the lamp and is gone within a few metres, fading out with distance (full within 600 m, none past
  1200 m) so far lamps don't blur into a haze. A lamp hidden behind a wall throws none over it. This
  reaches players who already use the replacement halos (a `VolumetricClouds.xml` without it reads
  10%, size 170%); 0% puts the halos back exactly as before. Players without the replacement halos see no change.
- *Glare: grows in fog and rain* (the Halos tab, on by default): the glare round near lamps brightens
  and spreads in fog and rain the way the halos do; off, it is the same in any weather. In clear
  weather it looks as before either way.
- *Trees move in the wind* (experimental, opt-in; the Weather tab, under the heading *Trees (experimental)*, with *Wind strength on trees*, *Gusts*, *Leaves and
  branches move* and *Rain and storms strengthen the wind*): trees lean downwind and sway, each at
  its own uneven pace (smaller trees faster, and less: bushes and small trees are stiffer), gusts
  roll across forests along the wind's direction, each part of a crown swings on its own, and the
  leaves are thrown about more and more as the wind rises; cloud, rain and a waterspout about make
  the wind stronger, and when the wind turns the trees come round over several seconds. Near trees,
  mid and far billboards and their shadows move alike. In a strong wind, leaves are torn off and
  blown out of the woods near the camera, and dust lifts off dry open ground (blowing snow on a
  winter map; none on wet ground): *Leaves blown about in strong wind* and *Dust in strong wind*. Off by default: a `VolumetricClouds.xml` without it reads it as off and the trees keep the
  game's own sway; while it is off the mod adds nothing for it to the game (no tree shaders, no
  leaves or dust, no wind worked out). Tree Control's sway factor and "disable distant sway" still apply (they scale
  each tree's own wind). The game's own tree shaders are used in info views.
- *Override the wind* and *Wind strength* (the Now tab, under the wind direction): set the city's
  wind by hand, from calm to a gale, instead of the weather's. They only show while something
  follows the wind (*Trees move in the wind* on, or a mod such as Real Flag reading it); otherwise
  they are hidden, or greyed out with the advanced options on.
- One wind for the whole city: its strength (from the weather or the Now tab), its direction and
  its gusts, which the trees follow and other mods can read (`VolumetricClouds.Sky.WeatherWind`:
  `Ready`, `Direction`, `Speed` in m/s at 10 m, `Gusts`, `SpeedAt(x, z)`, `GustAt(x, z)`,
  `Overridden`; `ApiVersion` 1). Real Flag's flags fly in it. It only runs while the trees' wind is
  on or another mod has read `Ready` in this city (reading it asks for the wind; it is ready from
  the next frame on). With neither, nothing of it runs.
- *Where to show mod icon* (the options page): Unified UI, Toolbar (the mod's own button) or Never
  (the panel's key alone opens it). It replaces *Show icon in Unified UI*; with that off, the mod's
  own button stays.
- *Simpler clouds for older graphics cards* (the mod's options page, under *How the clouds are
  drawn*; off by default): a lighter cloud shader, about the size of 1.4's. The mod picks it by
  itself where the full one doesn't draw (see Fixed below); a player can also tick it, for example
  on a card that draws the full clouds too slowly. It starts with the next city you load. It has no
  *Soft* or *Mixed* style (those draw as *Classic*), *Curved clouds*, *Smoother clouds*, *Clouds to
  the horizon*, fog that fills valleys or lies over water, or waterspouts; those rows are greyed out
  while it is in use, and their settings stay as you set them for when the full clouds are back.
  Everything else (Classic and Cumulus clouds, cloud detail, rain, fog, lightning, rainbows, cloud
  shadows) is drawn as before. A `VolumetricClouds.xml` without it reads it as off.

### Changed

- With Light and Shade's sky drawn, the far clouds no longer hold back the game's sun glow from the sky
  behind them, eased out together with the painted sky. The game's glow is far larger at a low sun
  than Light and Shade's, so at sunrise and sunset it left a dark disc round the sun in the far clouds.
  Light and Shade draws its own sun after the clouds, so the sun is still hidden behind them. Without
  Light and Shade nothing changes.

- Rain curtains (and snow) are lit by the sun only where it reaches them: under the cloud the rain
  falls from, the cloud takes the sun's beam (read from the cloud shadow map, as the fog's sun shafts
  are), so a curtain is lit by the sky there and glows only where the sun gets in under the edge of
  the shower. With cloud shadows off, or *Shadow darkness* at 0%, every drop is in the sun as before.
  Under Light and Shade's sky the curtains no longer take the extra light that sky gives the clouds (x3-4
  by day and at dusk): they are seen against the city, which is no brighter for it, and they glowed
  well over the cloud base above them. Without Light and Shade that part changes nothing.

- *Dynamic distant clouds* is off by default. This reaches new installs and *Reset all* only: a
  `VolumetricClouds.xml` written by 1.5.0 or 1.5.1 already holds
  `<DynamicDistantClouds>true</DynamicDistantClouds>` and keeps it, so players who have it stay as
  they are. A profile saved before 1.5.0 has no such line and now reads it off, as it looked then.
  With it off and the four *Distant clouds* sliders at 0%, no photographed sky is loaded at all.

- A new button icon, on a round button: the mod's button (and its Unified UI icon) shows a white
  cloud, sun and rain glyph in place of the coloured cloud picture, and the button is the game's
  round one in every panel look, matching Play It!'s and Render It's buttons beside it. It was a
  rounded square in the See-through, Blue and Frosted looks.

### Fixed

- The mod's button shows its name when the mouse rests on it, in Unified UI's bar and on its own:
  neither had a tooltip.
- Clouds could vanish without any message on some graphics cards since 1.5.0 (reported on a 2017
  iMac with a Radeon Pro 555): the cloud shader grew past what that card's driver could build, and
  the mod never knew. Now, when a city loads, the mod checks that its cloud shader really draws on
  this computer. If it doesn't, the mod draws *Simpler clouds* instead (see Added), and if even
  those don't draw, it shows its "not supported" message rather than a sky with nothing in it.
  Computers where the clouds already worked keep drawing them exactly as before.

## 1.5.1 — 2026-10-21

A fix for players whose game draws with OpenGL: native Linux, and the game started with
`-force-glcore`. Nothing changes in `VolumetricClouds.xml`, profiles or saves, and on Windows
(Direct3D 11) the clouds are drawn exactly as before.

### Fixed

- Under OpenGL the clouds were invisible since 1.5.0, in every style and at any intensity, while
  their shadows, the distant clouds, rain and fog still showed. The graphics driver handed the
  cloud pass the wrong position for every pixel, so each ray looked straight down and never
  reached the clouds. The part of the cloud shader behind it, added for *Smoother clouds*, is
  written another way now, and OpenGL draws the clouds again.

## 1.5.0 — 2026-10-20

A new look for the in-game panel, fog that changes on its own, two new cloud styles, more say over
cumulus clouds, distant clouds from photographed skies, clouds that can hide the sky by day, smoother
clouds, a wind direction of your own, a larger weather pattern for zooming far out, the mod's
defaults in the profile list, waterspouts, and a key that hides the weather while you build.
`VolumetricClouds.xml` gains seventy-five lines and loses eleven; profiles saved before are read the
same way. Twenty-four are new settings: `WeatherKey` (Shift+F4), `WaterspoutChance` (100%: everyone may now see a
waterspout now and then), `LargerWeatherPattern` (off), `CloudsToHorizon` (off), `DynamicDistantClouds`
(on: everyone gets the distant clouds now and then, following the weather), `SkyCirrus`, `SkySheepClouds`, `SkyFarClouds` and
`SkyCloudLayers` at 0%, `PanelSkin`
(3: the new *Frosted glass* look, the one change everybody sees; *Vanilla* puts the old panel
back), `PanelOpenGroups` (the advanced panel's open headings), `DynamicFog` (off), `FogChangesWithWeather`, `MorningFog`,
`MistAfterRain`, `FogInValleys`, `FogOverWater` and `CloudDayOpacity`, all at 0%, `CloudTemporal`
(off), `WindDirection` (0: follow the game) with `WindAngle`, and `CumulusSize`, `CumulusHeight` and
`CumulusAmount` at 100%. At those values the fog, the clouds and the wind are exactly as
before, so apart from the distant clouds and the waterspouts nothing changes for anyone until they
move one. Profiles saved before read the new
sliders at those values. Eleven rows get a value at sunset and at night (*Day, sunset and
night*): a Sunset and a Night line each (`CloudNightOpacity`, the old *Clouds hide the stars at
night*, is already one of them), each written with the player's own value of that row, so their
sky is the same at every hour, and `PanelOpenClocks` (empty). The seven lines of the two 1.3.0 night
switches go (`CloudNightBrightness` and its three values, `CloudNightColors`, `CloudMoonlitColor`,
`CloudNightShadeColor`): where a switch was on, its night values move into the new lines and draw
exactly what they drew. Nine of those rows get a value under an overcast sky too (*Clear sky and
overcast*): three Overcast lines each, one per time of day, written with the player's own clear-sky
value, so their sky is the same in every weather, and `PanelOpenWeather` (empty). The four
cloud brightness rows become one, *Cloud brightness* (`CloudLight`, with its sunset, night and
overcast lines among those): with *Brightness
follows the cloud intensity* on, as it is for nearly everyone, its clear sky and full overcast values
move in and draw exactly what they drew; with it off, the fixed brightness moves in under both, dimmed
under an overcast sky by *Clouds dim at full overcast to* -- the same sunlit sides, while the shaded
undersides at full overcast now dim with it too (they didn't). The four old lines go
(`CloudBrightnessAuto`, `CloudBrightness`, `CloudBrightnessClear`, `CloudBrightnessOvercast`). *Clouds dim at full
overcast to* leaves the panel and stays in the settings file, now dimming only the fog's sunlight, as
it always did for anyone with the automatic brightness on. *Cloud style* gains two choices, *Mixed* and *Soft*: nobody's style
changes with the update. Nothing in saved cities changes. The download grows from 1.3 MB to about 6.5 MB (the
photographed skies).

### New: the panel's look

The in-game panel and the mod's button have a new look, *Frosted glass*, after the photo mode of
Cities: Skylines II: blue-grey glass over a blurred view of the city, a dark title bar, tabs with the
open one in blue, names in capitals with a faint line between rows, choices as a row of buttons (a
list when the names don't fit), thin sliders with a blue fill, and *Save* turning blue while there
are unsaved changes. *Panel look* on the options page (under *The in-game panel*) picks it, or
*See-through* (a dark panel the sky shows through, switches, values in a small box), *Blue*, or
*Vanilla*, the panel exactly as it was. What every row stores is unchanged, so settings, profiles and
saved cities are untouched. *Frosted glass* blurs a small copy of the screen only while the panel is
open.

Every setting in the panel now ends in a small reset button (a round arrow) that puts that one
setting back to how the picked profile has it, or to its default when no profile is picked (and for
the *Now* tab, which profiles don't carry); its tooltip says which, and it is faded while the
setting is already there. The colour rows' text
button *Default* is now the same icon. Long setting names are no longer cut off: each tab's name
column is as wide as its longest name needs, and a name that still doesn't fit is drawn smaller.

In the new looks the tabs are icons (a clock for *Now*, a cloud, two clouds for *Distant clouds*,
fog, a sun, a rain cloud for *Weather*, a light bulb for *Halos*), each tab's name its tooltip, and
the open tab's name stands beside the panel's title; *Vanilla* keeps its named tabs. Every icon in
the panel is Lucide's (ISC licence, credited in THIRD-PARTY-NOTICES.md). The *Clouds* and *Fog* tabs
have headings of their own now (*Height and shape*; *Thickness and height*, *Look and movement*,
*City lights in the fog*, now last on the Fog tab with *Fog lit by the city's lights* at its top
instead of under the fog switch). With *Show advanced options* on, a click on a heading folds its settings
away and back. Each tab starts with its first heading open and the rest folded (also open:
*Cloud brightness* on the Light tab, *Cloud position* on Weather, *Near lights* on Halos), so the
advanced panel opens about as short as the basic one. Which are open is kept in `PanelOpenGroups`,
never in a profile. *Frosted glass* no longer loses its blur in cities where another mod keeps something in
the screen's alpha.

### New: changing fog

Three sliders at the bottom of the Fog tab, under *Changing fog*, each 0% to 100%, 0% by default,
and a *Dynamic fog* switch above them (off) that turns all three on and off at once without losing their
values. *Override fog* on the Now tab overrides them too, and *Fog over water* and *Fog fills
valleys* as well: with it on, the fog is the amount set there and nothing else adds to it or
changes it. With any of them on, *Fog density*, *Fog starts at*, *Fog height* and *Fog break-up* are the most fog
you get: these only ever make it thinner, lower or wispier than that.

- *Fog changes with the weather*: the fog is thickest at night and in heavy fog. On a sunny
  afternoon it is thinner, lower and wispier, and a light foggy spell is lighter than a heavy one.
- *Morning fog*: thick, low fog forms overnight and is thickest around sunrise. During the morning
  it lifts off the ground, thins and breaks up, and by mid-morning it is gone. Some mornings are
  foggier than others. Needs the day/night cycle.
- *Mist after rain*: when a rain ends, light, wispy mist rises over the wet ground and fades as the
  ground dries over the next few hours. Not after snow.

Light halos glow in the fog by how thick it is, so thin mist blooms them less than heavy fog.

### New: fog in valleys and over water

Two more sliders on the Fog tab, 0% to 100%, 0% by default.

- *Fog fills valleys*, under *Fog follows the ground* (it needs it): fog gathers in valleys, river
  gorges and at the foot of slopes, filling them up towards the level of the land around them,
  while hilltops and open high ground stay clear. At 100% there is fog only in hollows.
- *Fog over water*, last under *Changing fog*: fog banks over the sea, lakes and rivers that drift
  ashore with the wind and thin out a few hundred meters inland. The number is how much of the
  water has banks. They come whatever the weather, and take the fog's look.

### New: clouds hide the sky by day

- *Clouds hide the sky* on the Light tab, 0% to 100%, by day 0% by default: the daytime twin of
  what was *Clouds hide the stars at night* (now the same row at night, see *Day, sunset and night*). Far clouds fade into the sky behind them, so with a cubemap (or
  any sky that isn't the game's) that sky, its sun included, showed through a full overcast. At
  100% the far clouds stay solid, and only toward the horizon thin out gently into the haze of
  whatever sky is behind them, so a full overcast doesn't end on a line above the horizon. The Light
  tab's *At night* heading is now *Day and night*.
- Even with *Clouds hide the sky* at 0%, a cubemap (or any sky that isn't the game's) no longer
  shows through far clouds: where they fade into the distance they now fade into the game's own
  sky, without the sun's glow, instead of letting through whatever is behind them. With the game's
  sky that's what showed there anyway, so the clouds look as before. For everyone, nothing to turn
  on. Under Light and Shade's sky the far clouds fade into it as before.
- *Clouds to the horizon* on the Weather tab (advanced panel), off by default: with it on, under a
  full overcast (95% cover or more, fading in from 90%), the cloud deck carries on all the way to
  the horizon, following the curve of the Earth, instead of ending a few degrees above it with clear
  sky underneath. Seen from high up, it also covers the sky beyond the edge of the map. It hides a
  low sun too. Off, as everyone has it after the update, the clouds end above the horizon, as before.

### New: the Mixed cloud style

A third choice for *Cloud style* on the Clouds tab, next to *Classic* and *Cumulus*: one style for
every kind of weather, so there's no need to switch between the other two.

- In a light sky the clouds are the *Soft* style's (below): puffs of many sizes with soft, wispy
  edges, fewer of them than under *Soft* at the same intensity.
- As the intensity rises they grow and gather, and the Classic layer comes in under and between
  them. From about 85% the layer takes over, with puffs rising out of it.
- At 100% the sky is as fully covered as *Classic* at 100%.
- The mix isn't the same everywhere: some stretches of sky lean toward puffs, others toward the
  layer, and the balance changes as the weather moves through.
- Rain, lightning, the cloud shadows and the rainbows follow the clouds as they're drawn. The
  layer's settings (*Layer thickness*, *Cloud detail*, *Break-up*, *Cloud fragments*) shape its
  layer, as they do under *Cumulus*; *Layer thickness* also sets how tall the puffs can get (twice
  the thickness). *Classic layer* sets how much of the layer comes in, as it does under *Cumulus*.
- The clouds are lit at their own level, as under *Soft*, so at the same *Cloud brightness* a *Mixed*
  sky is about as bright as a *Cumulus* one.

### New: the Soft cloud style

A fourth choice for *Cloud style*: fair-weather clouds made of many puffs, with soft, wispy edges.

- Each cloud is a bunch of rounded puffs of different sizes, with sky showing between them, instead
  of one smooth shape. Small loose puffs float around and between the bigger clouds.
- The edges fray into faint, see-through wisps, like cotton candy, most of all along the bottoms.
  The middles of the biggest clouds stay solid.
- A cloud's height follows how strong the weather is there: in a light sky the clouds are small and
  low, and in heavier weather they grow taller. Their bases are nearly flat.
- About as much of the sky is cloudy as under *Cumulus* at the same intensity.
- From about 60% the Classic layer comes in among the puffs, as under *Cumulus*, and from about 80%
  the puffs stop spreading: the layer, which follows the weather's big shapes, carries the heavy end,
  so a full sky doesn't show the same pattern of puffs over and over. At full intensity the sky is a
  broken overcast. *Classic layer* sets how much of the layer comes in (0%: none).
- The clouds are lit at their own level, so at the same *Cloud brightness* a *Soft* sky is about as
  bright as a *Cumulus* one.
- Rain, lightning, the cloud shadows and the rainbows follow the clouds as they do under *Classic*.
- *Layer thickness* sets how tall the clouds can get (twice the thickness). The rows that shape the
  Classic layer (*Cloud detail*, *Break-up*, *Break-up detail*, *Cloud fragments*) shape its layer
  here too; cloud fragments come in with the layer.
- Like *Cumulus*, it takes a few seconds after you pick it (or load a city) to get ready; the clouds
  are drawn *Classic* until then.

### New: cumulus size, height and amount

Three sliders on the Clouds tab, shown under *Cumulus*, 100% by default (the clouds as before). They
shape the heaps; the Classic layer keeps its own settings.

- *Cumulus size*, 50% to 200%: smaller or bigger clouds, wider and taller together, their lobes with them.
- *Cumulus height*, 50% to 200%: flatter or taller for their width.
- *Cumulus amount*, 0% to 200%: fewer or more of them at the same intensity (0%: none, only the layer).

Bigger and taller clouds take more drawing: there's more cloud to light, and the slab the clouds are
worked through grows with the tallest cloud.

*Classic* and *Cumulus* look exactly as before, and *Classic* stays the default. In the settings
file and in profiles the new style is `<CloudStyle>2</CloudStyle>`; an older version of the mod
reading it ignores that one line and draws *Classic*.

### New: distant clouds

A tab of its own in the in-game panel, *Distant clouds*. *Dynamic distant clouds* (on by default, so
every player can see them after the update) brings them by itself, now and then: most of the time
there are none, and every so often a spell of them drifts in and out again. What they are follows the
weather: cirrus and sheep clouds under a clear sky, cumulus on the horizon when it is partly cloudy,
layered skies towards overcast, each more or less from one spell to the next. Turned off, four sliders
take over, each 0% to 100%, 0% by default; with it on they are greyed (hidden unless *Show advanced
options* is on). They draw real skies, photographed, behind the mod's own clouds: *Cirrus* (high, thin
streaks), *Sheep clouds* (small puffs in fields), *Cumulus on the horizon* and *Cloud layers*
(several kinds at once). They add up, so cirrus can stand over sheep clouds over far cumulus. Only
the clouds are taken from the photographs: the game's sun and sky light them, so they turn gold at
sunset, keep the light longest the higher they stand, glow round the sun, and go dark at night,
where they hide the stars. *Cloud brightness* lights them as it lights the mod's clouds, at night too,
and *Glow under the clouds at night* lights them from below, the low ones most. Everything else in the sky, the mod's clouds, the rain, the fog and
lightning, stands in front of them. They travel with the wind at half the speed of the mod's
clouds, and slowly change as they go: the sky never repeats. Each city sees them turned its own
way. The photographs are taken at their full sharpness, and the sun's glare and starburst in them
are left out.

Each slider walks through its photographs, thinnest first: *Cirrus* shows a faint sky at 33%, sharp
streaks at 67% and a sky full of swirls at 100%; the other three have two photographs (one at 50%,
the other at 100%) or one. The photographs are Poly Haven's, free for any use (CC0).

### New: smoother clouds

- *Smoother clouds (blends frames together: less grain)* in the game's options, under *How the clouds
  are drawn*, off by default. The clouds are worked out at half the screen's size each way, every
  frame, and each frame is blended with the ones before it, moved to where the camera and the wind
  have taken the clouds since. The fine grain the clouds are drawn with averages away; the clouds are a
  little softer. Their shapes don't change. Where a building or a hill reaches into the clouds, or a
  lightning bolt shows, the clouds there are drawn as before. In very fast camera moves the clouds can
  trail for a moment. It is used by the game's main camera only.

### New: wind direction

- *Wind direction* on the Now tab, under *Movement speed*: *Follow the game* (the default, as
  before), *Follow the game slowly* or *Fixed*. The game's wind never settles: every few minutes it
  picks a new direction and the whole sky swings round to it. *Follow the game slowly* follows the
  same wind but turns gradually; *Fixed* keeps one direction, set with *Fixed wind direction*. The
  clouds, the fog and the rain all move with it. On winter maps the game's own snowflakes still lean
  with the game's wind. *Follow the game's weather* sets a fixed wind back to *Follow the game*.
  Like the rest of the Now tab, it isn't saved in profiles.

### New: larger weather pattern

- *Larger weather pattern (same cloud size)* on the Weather tab (advanced panel), under *Weather
  pattern size*, off by default. The clouds are laid out from one pattern that repeats every 13.5 km
  (*Weather pattern size*); zoomed far out, with a camera mod such as ACME, the same layout shows up
  several times across the screen. With this on, the pattern repeats four times further apart (54 km
  at the default size) and the clouds stay the same size. *Weather pattern size* keeps doing what it
  did: it makes the clouds bigger or smaller. Switching it gives the city a new layout of clouds, made
  from the same seed in a few seconds; switching it off brings the city's own clouds back exactly. It
  is off for everyone after the update, so no city's clouds change. It isn't saved in profiles, so
  picking one leaves it as it is. With it on the mod uses a few more MB of memory, and a city takes a
  moment longer to load; the clouds cost no more to draw.

### New: the mod's defaults in the profile list

- *(no profile)* is gone from the profile list; it starts with *(mod defaults)*. Picking it puts every
  setting a profile holds back to the mod's default; like picking a profile, it leaves the Now tab
  and the quality settings alone, and turns the volumetric fog off (its default). Change anything
  with no profile picked and the list shows *(unsaved profile)*, with *Unsaved changes* beside it:
  **Save** then names it as a new profile, and picking *(mod defaults)* again throws the changes away.
  *(mod defaults)* can't be saved over or deleted. The list shows it whenever no profile is picked and the
  sky is at the defaults, so a new player starts on it. A profile is let go only by deleting it or by
  *Reset all*.
- A new profile's name can't be all in parentheses, like *(mod defaults)*: those are the list's own.
  Profiles you already have keep their names.
- **Revert**, beside **Save**: while the picked profile has unsaved changes, it puts the profile's
  saved sky back and throws the changes away.

### New: day, sunset and night

- A clock button beside the reset button on eleven rows: *Sunlit side* and *Shaded side* (Clouds),
  *Fog density*, *Fog brightness*, *Fog tint* and *Fog color* (Fog), *Shadow darkness*, *Cloud
  brightness*, *Cloud density*, *Glow and softer shade* and *Clouds hide the sky* (Light).
  Clicking it shows the row's Day, Sunset and Night values under it, each with its own slider (or
  color) and reset; the clouds blend the three by the sun's height: Day while the sun is at full
  strength, Sunset from 3 degrees (where the game's sunlight starts to fade) down to the horizon,
  Night once it has set (the twilight the night colors always
  used). Sunrise works the same way. While the three are the same the row is one slider moving all
  three; once they differ it says so and shows the value in use now. The panel remembers which
  clocks are open. Only the clouds you see take *Cloud density*'s sunset and night: their shadows
  keep the day's and darken by *Shadow darkness*.
- *Brightness differs at night* with its three *At night* rows, and *Different colors at night* with
  *Moonlit side* and *Shaded side at night*, are gone: their nights are the Night values of the
  brightness and color rows now, carried over exactly. *Clouds hide the stars at night* is the Night
  value of *Clouds hide the sky*. Eight rows fewer.
- For everyone who has the mod, every row starts the same all day, so nothing changes until a
  sunset or night value is moved.

### New: clear sky and overcast

- A cloud button beside the clock on nine rows: *Sunlit side* and *Shaded side*, *Cloud brightness*,
  *Cloud density*, *Glow and softer shade*, *Clouds hide the sky*, *Fog brightness*, *Fog tint* and
  *Fog color*. Clicking it shows the row's Clear sky and Overcast values; the clouds blend them
  straight with the cloud cover (0% all Clear sky, 100% all Overcast), at every time of day: the two
  buttons are separate, and with both open a table shows each time's Clear sky and Overcast side by
  side, a slider each. One button open shows only its own lines: a Clear sky slider shows the day's
  value and moves the sunset's and the night's with it while they are the same; a time you set apart
  with the clock keeps its own value, and the other way round for the clock's lines.
- *Cloud brightness* is one row now: *Brightness follows the cloud intensity*, *Brightness: clear
  sky*, *Brightness: full overcast* and *Cloud brightness (fixed)* are gone, and *Clouds dim at full
  overcast to* has left the panel (see above). Four rows fewer.
- The dynamic fog follows the cover too: an overcast afternoon keeps its fog where a sunny one thins
  and lifts it, and an overcast night forms less morning fog (half under a full overcast).
- Shadows don't change with the weather: their darkness is the same in every weather, and they are
  drawn with the clear sky's daytime density.
- New installs: *Cloud density* overcast 80% (clear sky 150%). Everything else the same in both
  weathers until it is set, and for everyone who has the mod every row starts the same in every
  weather, so nothing changes until an Overcast value is moved.

### New: waterspouts

- **Waterspouts**, for everyone: now and then, under a cloudy sky (rain or not), a small, wispy
  funnel hangs from a cloud over the sea or near the shore, never in the rain or behind it, where it
  would be hidden; it rises into the cloud and is lit like it where they meet.
  About half stay up there; three in ten stop part way, with only a faint thread down to a ring of
  spray; one in five reaches the water. They are small (a few metres to 30 m across), last one to
  five minutes, ride along with their cloud, and die when they come ashore.
  Now and then two or three form under one line of cloud. Only to look at: they damage nothing and
  the game does not know about them. *Waterspout chance* on the Now tab: 100% is about as often as
  on a real coast (about one an hour of cloudy weather near water), 0% none, up to 400%.
- They throw up what is under them: spray over the water (sand, leaves, dust or grit where one is
  by the shore), as a cloud round their foot and, near the camera, as flying bits. The water under
  them darkens a little, with faint foam turning into it.
- Nothing of them is drawn without one, and the cloud pass costs what it did on every other frame.
  Natural Disasters' tornadoes stay the game's.

### New: hide the weather while you build

- **Shift+F4** hides all of Volumetric Weather (clouds, their shadows, rain, fog, lightning and
  waterspouts) until it is pressed again, for when the clouds are in the way while you build. It
  works like unticking *Volumetric Weather* on the Clouds tab, but nothing is saved: loading a city
  always brings the weather back. The key can be changed on the options page,
  under *The in-game panel* (*Hide or show Volumetric Weather*; Backspace clears it). The game uses
  no Shift+F4 of its own.

### Changed

- The Clouds tab's *Color (white leaves the clouds as they are)* heading is just *Color*.

- Smoke, steam, fire and the game's other particle effects are drawn as they were before 1.4.0:
  inside the fog again, so a thick fog hides them. 1.4.0 drew them on top of the fog, which kept
  them from disappearing but showed them undimmed through any amount of fog, and looked worse.
- The *Advanced* tab of the in-game panel is gone: its three rows are back where they were before
  1.4.0, *Break-up detail* on the Clouds tab, *Lit radius around a light* on the Fog tab and *Shadow
  fullness* on the Light tab. Their settings are unchanged.
- *Volumetric fog* no longer warns that it is very heavy on performance: players have found it
  costs little.
- The panel is simpler: the *Now* tab's two status lines (the weather and the fog against the
  game's), its *Follow the game's weather* button and *Test lightning* are gone, and so is the
  cloud brightness line on the *Clouds* tab. *Set lightning activity myself* is now *Override
  lightning*; the *Distant clouds* tab's names are shorter (*Cloud layers* is *Mixed distant
  clouds*), and the near lamps' heading on the *Halos* tab is *Near lights*. No setting changes.
- The clouds are cheaper to draw where the sky is clear: the mod no longer works through stretches
  of sky that can't hold any cloud at the current cover. Nothing on screen changes. It helps most at
  fair weather and when looking up; at a full overcast there is nothing to skip. Off while *Cloud
  fragments* are on.

### Fixed

- A lightning bolt was cut into pieces wherever clouds far behind it showed through: every cloud on
  the line of sight was drawn over the bolt, including the ones behind it. Now only the clouds in
  front of a bolt, and those up to a quarter of its distance behind it, cover it. The bolt still
  disappears into the cloud it comes out of, as before. The same goes for rain and fog behind a bolt.
- Cloud shadows flickered at sunrise and sunset. With the sun that low, they move across the
  ground very fast, and the shadow map only kept up 20 times a second. Now it is redrawn every
  frame while the shadows move that fast. Shadows also used to vanish all at once just before
  sunset. Now they fade out over the last two degrees.

## 1.4.0 — 2026-10-06

Light inside the clouds, Spanish, French and Simplified Chinese translations, a tidier panel with
plainer wording, fixes for smoke in the fog and a ring around the sun, and a thinner fog.
`VolumetricClouds.xml` gains two lines, `LightInsideClouds` and `SunsetLight`, both at 100%: the
new cloud light reaches everyone with the update, profiles saved before it included. Setting both
to 0% gives the clouds exactly the light they had before. Every other setting keeps its name and
value; some sliders only moved (see Changed). New players get a brighter fog. Nothing in saved
cities changes.

### New: light inside the clouds

Two sliders on the Light tab, under *Light inside the clouds*, each 0% to 200%, 100% by default.
The ground's cloud shadows are unchanged.

- *Glow and softer shade*: thin and middling cloud glows with the sun behind it, the way real
  cloud does at sunrise and sunset, instead of turning into dark lumps; a thick overcast seen
  against the sun stays dark. The shaded sides and undersides are lighter, and the sunlit city
  lights the cloud bases (most at noon, hardly at all at a low sun). The Cumulus style and *Cloud
  detail* only: Classic with *Cloud detail* at 0% keeps its look.
- *Sunset light*: at sunset and sunrise the clouds keep the low sun's light until the sun has set
  for them -- a little after it has for the city below -- and turn orange, then red, instead of
  going gray with the game's light. The tops of tall clouds stay lit after their bases. Both
  styles; only the clouds: the city, the fog and the shadows keep the game's light. 200% makes it
  last longer.

### New: Spanish, French and Simplified Chinese

The mod's panel, options page and messages are now in Spanish, French and Simplified Chinese as
well as English. A game set to one of them shows it automatically; the *Language* option on the
options page picks one by hand. These translations were made with AI, so some wording may be off -- corrections
are welcome. Any text not yet translated shows in English.

### Changed

- The in-game panel is less crowded. On the Now, Clouds, Fog and Light tabs, a row that does
  nothing at the moment is hidden instead of grayed out -- every fog row while the fog is off, the
  fixed brightness while brightness is automatic, the cover slider until you override the
  weather's. With *Show advanced options in the in-game panel* checked they show grayed, as before.
- A new *Advanced* tab (with the advanced options on) takes three technical sliders off the basic
  tabs: *Break-up detail* (from Clouds), *Lit radius around a light* (from Fog) and *Shadow
  fullness* (from Light). Every setting keeps its value, in the settings file and in profiles.
- No more tooltips: hovering over a row, a profile button or a color field no longer pops up a
  hint. The labels say what each one does. (The mod's button still shows its name.)
- Labels are in American English (*color*, *gray*) with fewer technical words: for
  example *Quality (raymarch steps)* is now *Cloud and fog quality*, and on the Halos tab *Use the
  replacement halo shader* is now *Use the replacement light halos* and *Size (world radius)* is
  now *Size*. Every setting keeps its place.
- *Fog height* now goes down to 0 m (was 20 m), in 1 m steps, for a thin fog lying on the roads
  and the ground. Every saved height stays as it was.
- *Fog brightness* starts at 150% (was 95%), so the fog is lighter: for new players, and after
  *Reset all settings to defaults*. If you already use the mod, your settings file keeps your
  own number.

### Fixed

- Factory smoke, and the game's other particle effects (steam, fire, dust...), disappeared in
  the volumetric fog and the rain curtains: all the fog behind a plume, down to the ground, was
  drawn over it. They are now drawn over the fog and the rain, as the game draws them over its
  own fog, and still under the clouds when the camera is above them. Like with the game's fog,
  smoke deep inside a thick fog is not dimmed by the fog in front of it.
- A large ring showed around the sun: far-off clouds near it stayed solid and darker while the rest
  of the far clouds faded into the sky, most visible with a low sun or a low cloud brightness. The
  far clouds now fade into the distance the same way across the whole sky, and they still hide the
  sun: what shows through them is the sky without the sun's glow, worked out from the game's own
  sky (changing it with Render It! or Theme Mixer is followed). Far clouds toward the sun look a
  little different for everyone.

## 1.3.1 — 2026-09-30

A fog distance setting, and fixes for the fog, the rain and the lightning. `VolumetricClouds.xml`
gains one line, `FogDistance`, at 9 km: the fog reaches exactly as far as before, at the same
cost. Nothing in saved cities changes. What changes for everyone with the update: power lines,
water and lamp glows are inside the fog, the rain and the rainbow again instead of over them,
lightning bolts look as they did in 1.2, and a fog that follows the ground covers high hills to
their tops (see *Fixed* and *Changed*).

### New: fog distance

- *Fog distance* on the Fog tab: how far away the volumetric fog is drawn, from 9 km (the
  default: the fog as it has always been) to 20 km. Farther, the fog stays at full strength
  further out and thins over the last 9 km; it also costs more performance, since the longer
  view through the fog gets more steps so it stays as smooth.

### Fixed

- Power lines, water, the glow of street lamps and smoke showed over the volumetric fog, the
  rain curtains and the rainbow instead of inside them, whenever the camera was under the
  clouds; and the clouds could show over the fog in front of them. 1.3.0 moved the clouds before
  those see-through objects (so power lines no longer fade into the clouds behind them) and
  meant the fog, the rain and the rainbow to stay after them, but they were moved before them
  with the clouds. They are after them again, as in 1.2.
- With *Fog follows the ground*, the fog on high hills was cut off: at eye level on hills higher
  than the camera, when the camera was above the fog, and at one height above the ground round
  the camera, when the camera was in it. It now covers hills up to their tops.

### Changed

- Lightning bolts are drawn as in 1.2 again: before the clouds, which fade the top of the
  channel into the cloud it comes out of. 1.3.0 meant to draw them after the clouds, dimmed only
  by what is in front of them; as released, the cloud in front of a bolt dimmed it twice, and
  drawn as meant it looked as if in front of the cloud.

## 1.3.0 — 2026-09-29

Profiles, rainbows, cloud colours and a cloud brightness of their own at night, snow on winter
maps, and a way to move the clouds. Every value in `VolumetricClouds.xml` is kept, and the file
gains eleven lines: `Profile` (empty: no profile), the three night-colour settings and the four
night-brightness settings (both switched off, so the clouds keep the colours and the brightness
you gave them, day and night), Cumulus's `CumulusLayer` (100%: Cumulus as in 1.2), and
`Rainbows` and `RainbowChance` (both 100%: rainbows as in nature). Saved
cities keep their sky, and are saved with one more
value, where you moved their clouds (none until you do); an older version of the mod reads them
as before. What changes for everyone with the update: rainbows appear where the sun shines on
the rain (see *New: rainbows*); on winter maps the snow falls only under
the clouds and road snow follows it (see *New: snow*); the sun and its sunset glow no longer
shine through the clouds, the game's hazy band above the horizon is gone while the mod's clouds are shown, the
volumetric fog is less grainy (and costs more), lightning bolts are no longer cut off by
the clouds behind them, the Light tab is in the in-game panel without advanced options, the
Rendering tab's settings are on the mod's options page instead, and switching the volumetric
fog on no longer shows a warning popup.
Only a new install, or "Reset all settings", gets the new clear-sky cloud brightness of 150%
(300% before): an existing settings file keeps its value.

### New: profiles

- Save a whole sky under a name and switch between skies with one click. The list is at the
  top of the in-game panel, above the tabs, with **Save**, **+** and **-** beside it.
- **+** saves the sky as it is now as a new profile: type a name and press Enter (Escape
  cancels). The new profile is then the picked one.
- Picking a profile puts its whole sky in, the volumetric fog switch included. A setting the
  profile does not have goes back to its default.
- What you change after that is not saved into the profile until you press **Save**. Until then
  the bar says *Unsaved changes*, and picking another profile asks first, since those changes
  would be lost. Pick "(no profile)" to go on without one: the sky stays as it is.
- **-** deletes the picked profile's file, after asking. The sky stays as it is.
- A profile holds every setting of the sky: every tab of the panel but Now, the colours and the
  switches. The Now tab's overrides are the weather of the moment, so picking a profile leaves
  them as they are. A profile does not hold the settings that describe the computer either (the
  quality settings on the mod's options page, the language, the keys, the button), so a profile
  from a faster computer never slows yours down. Nor does it hold a city's cloud pattern, which
  stays in the city's save.
- Each profile is a file of its own, named after it, in the `VolumetricCloudsProfiles` folder
  beside `VolumetricClouds.xml`: `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\` on Windows,
  `~/Library/Application Support/Colossal Order/Cities_Skylines/` on a Mac,
  `~/.local/share/Colossal Order/Cities_Skylines/` on Linux. Copy one to share a sky, rename one
  to rename it, or drop one in with the game running: the list is read each time it opens.
- Profiles are written like `VolumetricClouds.xml` and can be edited by hand, even with the
  game running: an edit of the picked profile is put in within a second. A file that cannot be
  read never breaks anything: the sky keeps running, the file is left alone until it can be
  read (or you press Save), and the log says why.
- "Reset all settings" lets go of the picked profile first and never changes a profile. Your
  profiles are kept, and picking one brings its sky back.

### New: rainbows

- When the sun shines on a shower, a rainbow stands in it: an arch near where you are looking,
  its feet on the ground and its top just under the clouds, violet inside to red outside, the sky
  a little brighter within it, and a fainter second bow further out with its colours reversed.
  It leans back away from the sun, the more so the higher the sun is. It stays where it is while
  you look around, zoom and circle it. It shows only where it passes through rain in sunshine,
  breaks where the rain behind it is in the shade, and fades out if you go round behind it. When
  you move far away, or the shower drifts out of it, it fades and a new one forms where you are
  looking, if there is sunlit rain there. One at a time. None with the sun more than 60 degrees
  up. Rain or fog in front of it hides it.
- "Rainbows" on the Weather tab (with advanced options on) sets how strong they are: 100%, the
  default, is as in nature, 200% more vivid; 0% switches them off, and nothing of them is drawn.
- "Rainbow chance" on the Now tab is the share of rains that bring rainbows at all: each rain
  rolls its dice when it starts. 100%, the default, is nature, where every rain the sun shines on
  has one.
- Rainbows need the mod's rain and the cloud shadows (the shadows are how the mod knows where the
  sun reaches the rain), so there are none with "Shadow darkness" or "Rain curtains under clouds"
  at 0%. There are none in snow, at night, or by moonlight. The game keeps a rainbow in its
  weather but never draws one; the mod does not read it.

### New: different cloud colours at night

- "Different colours at night" on the Clouds tab, under the two cloud colours, gives the
  clouds two colours of their own at night: the moonlit side and the shaded side, whose colour
  also tints the glow under the clouds (city light at night is often orange). Through dusk and
  dawn the colours change gradually from one pair to the other.
- It starts switched off: the two colours above are then used day and night, exactly as
  before.

### New: a different cloud brightness at night

- "Brightness differs at night" on the Light tab, under the cloud brightness settings, gives
  the clouds a brightness of their own at night. Tick it and the night's sliders appear under it: *At night: clear sky* and *At night: full overcast* with
  automatic brightness, *At night: fixed brightness* without. Through dusk and dawn the
  brightness changes gradually from the day's to the night's, as the night colours do.
- Ticked for the first time, the night's sliders start at the day's values, so nothing changes
  until you move one; if you set them before, they are kept.
- It starts switched off: the brightness settings are then used day and night, exactly as
  before. The brightness line on the Clouds tab shows the brightness in use, the night's at
  night.

### New: the Classic layer in Cumulus

- "Classic layer" on the Clouds tab, under the cloud style, shown while Cumulus is picked: how
  much of the Classic cloud layer fills in among the Cumulus heaps. 100%, the default, is Cumulus
  exactly as in 1.2; lower leaves fewer and smaller pieces of the layer, and 0% the heaps alone.

### New: snow on winter maps

- On a winter map (the Snowfall DLC) the snow now falls only under the clouds, as the rain does
  on other maps: whiter curtains hang from the snowing clouds in the distance, and near the
  camera the game's own snowflakes fall wherever it is snowing and stop where it is not. Above
  the clouds' base there are none. Until now the mod stood down on winter maps and the game's
  snow fell everywhere.
- Road snow follows the clouds: it builds up only where it is snowing, as roads only get wet
  where it rains. This is the existing "Rain sound, wet roads and road snow follow the clouds"
  switch (the Weather tab, with advanced options on), which is on by default; switch it off for
  the game's own snow on every road at once.
- "Replace the game's rain and snow" switched off gives the game's snow everywhere, as before.
  The curtains follow "Rain curtains under clouds" and the fall speed; the streak settings are
  for rain only.

### New: cloud position

- "Cloud position X" and "Cloud position Y" move the city's clouds along the map's two axes, up
  to 10 km each way: to put a cloud over a spot for a screenshot, or a clearing. Everything moves
  together: the clouds, their shadows, the rain and the lightning. They are on the Weather tab,
  with advanced options on.
- Where you moved them is saved with the city, like its cloud pattern, so every city keeps its
  own; profiles and "Reset all settings" leave it alone.

### Changed

- The in-game panel's Rendering tab is gone: its settings are on the mod's options page (Esc,
  Options, then Volumetric Weather under the mods' settings), at the top, where they can be
  found without switching on advanced options. The Quality preset sets the clouds', the fog's
  and the shadows' quality, as before; pick *Custom* and the three settings it moves (the
  raymarch quality, the cloud shadows' resolution and their updates per second) appear under it,
  to set one by one. "Buildings and terrain hide clouds behind them" follows, under "How the
  clouds are drawn". Your values are kept.
- The volumetric fog is much less grainy: its steps now crowd where the view enters the fog,
  which is the part you see, and at the High quality preset it takes twice as many (58). With
  the fog on, High costs more than before, most of all with the camera down in it; Medium takes
  26 steps (19 before) and Low 8 (10 before), so a slower computer pays no more than it did.
  The quality preset sets it (or, under *Custom*, the Quality setting).
- The Light tab (cloud shadows, cloud brightness, the clouds at night) is now always in the
  in-game panel, beside Now, Clouds and Fog. "Show advanced options in the in-game panel" adds
  Weather and Halos.
- "Brightness: clear sky" on the Light tab starts at 150% (it was 300%), for new installs and
  after "Reset all settings". If you run the mod already, your value is kept: set it on the
  Light tab.

### Fixed

- A hand edit of `VolumetricClouds.xml` saved within a second of a change in the game could be
  written over before the mod had read it. The mod now reads the edit first and saves after it.
- Lightning bolts were drawn before the clouds, so the clouds BEHIND a bolt were laid over it
  too: seen from under the clouds, a channel could look cut off or as if it started behind the
  clouds. Bolts are now drawn after the clouds and dimmed only by the cloud, rain and fog in
  front of them. The glow of lightning inside the clouds is unchanged.
- Power lines seen against a cloudy sky no longer fade into the clouds. The game draws its
  power lines, the glow of street lamps, smoke and snowflakes see-through, and the clouds were
  drawn after them and laid over them, the clouds behind them too. From under the clouds they
  are now drawn over the clouds; the rain and fog in front of them still cover them as before.
  From above the clouds, nothing changes.
- The clouds block the sun: the sun and the bright glow round it no longer shine through the
  clouds in front of them. The clouds fade into the distance by becoming see-through, and towards
  the sun that let the sun itself through, even a thick cloud a few kilometres away. Now, wherever
  the sky's glow round the sun is bright (how far depends on the map's sky: about 30 to 50
  degrees round the sun on most maps), the clouds keep their full cover into the distance, as
  they already did at night for the stars. Everywhere else they fade into the distance as before.
- The game's fog draws a hazy band over the lowest part of the sky, which covered the distant
  clouds, most visibly at night. While the mod's clouds are shown ("Volumetric Weather" ticked)
  that band is taken off the sky; the game's fog on the ground and at the map's edge is
  unchanged, and the band comes back as it was when the clouds are hidden. At night the clouds
  now reach as far as they are drawn, instead of fading out about 10 km away.
- With "Shadow darkness" at 0%, the volumetric fog got no sunlight at all and stayed dark. It is
  now lit as it is with the cloud shadows switched off.
- The in-game panel no longer runs off the bottom of the screen on a tall tab. At the game's
  usual interface size, the Weather tab (with advanced options on) ended below the screen, its
  last settings out of reach; the panel now moves up to fit.
- If another mod switches the game's own rain clouds back on, they are now left to it for the
  city, instead of being switched off again every frame.
- Without the Unified UI mod, the mod no longer adds a Unified UI panel of its own to the
  game. Its button goes in the Unified UI bar when the Unified UI mod is enabled, or when
  another mod already shows that bar; otherwise it is the mod's own button on the screen,
  which can be dragged anywhere. If your button was in a Unified UI bar that only this mod
  put there, it is now that on-screen button. Settings are unchanged.

### Removed

- The warning popup when switching "Volumetric fog" on. The switch still says how heavy the
  fog is, and the warning under it stays.

## 1.2.0 — 2026-09-26

A new cloud style, Cumulus, and much more detailed clouds. Saved cities keep their sky: the
big clouds come from the same pattern as before. Every value in `VolumetricClouds.xml` is kept;
the file gains two lines. "Cloud style" starts at Classic for everyone, new installs and
"Reset all settings" included, so an existing sky only changes by the cloud detail below.
"Cloud detail" starts at 100%.

### New: the Cumulus cloud style

- Heaped cumulus clouds of every size and height, with flat bases and billowing tops that
  shade each other, modelled on the KSP clouds of EVE-Redux, drawn together with the Classic
  cloud layer among and under them. Every heap is carved out of one large noise, and the
  weather pattern decides where they gather. The layer is thicker where the weather pattern is
  heavy and thinner where it is light.
- "Cloud style" at the top of the in-game panel's Clouds tab switches between Classic, the
  cloud layer the mod has always drawn, and Cumulus. It starts at Classic.
- Cumulus gives somewhat more cloud than Classic at the same Intensity, because the heaps come
  on top of the layer. Above 85% no more heaps are added and the layer fills the sky, so a
  near-overcast sky stays natural instead of showing the heaps' repeating pattern. As with
  Classic, 100% keeps a few breaks.
- Every Classic setting still works under Cumulus: Layer thickness, Cloud detail, Break-up,
  Break-up detail and the cloud fragments shape the layer, and Cloud altitude, Cloud density,
  Weather pattern size, the brightness and the colours apply to both.
- The first time Cumulus is chosen in a city, its noise takes a few seconds to make; the
  clouds stay Classic until then.
- Its clouds are taller than Classic's, so they are drawn with twice the steps, and cost up to
  about twice as much where there are clouds. On a slower graphics card, use Classic or lower
  the Quality setting on the Rendering tab.
- Nothing new is stored in saved cities: the noise comes from the pattern the city already
  keeps, and "Reset cloud pattern" renews it with everything else.

### New: cloud detail

- The clouds get crisp edges, puffy billows and real light and shade: bright sunlit tops,
  grey shaded undersides, and small puffs that shade each other. Built from the documented
  techniques behind the best-known real-time clouds (Horizon Zero Dawn's, and the KSP clouds
  of EVE-Redux).
- "Cloud detail" on the in-game panel's Clouds tab, right under "Layer thickness", sets how
  sculpted they are. It starts at 100% for everyone, existing players included; 0% draws the
  soft clouds from before, and the values in between change them gradually from one to the
  other.
- "Break-up" and "Break-up detail" keep their jobs with it on: how torn the clouds are, and
  how big the billows are (500 m at the default 4x).
- It costs more to draw where there are clouds. On a slower graphics card, set it to 0% (the
  values in between cost a little more than 100%), or lower the Quality setting on the
  Rendering tab.
- Nothing new is stored in saved cities: the detail comes from the pattern the city already
  keeps, and "Reset cloud pattern" renews it with everything else.

### Changed

- The fine grain in the clouds, the rain and the volumetric fog is now even, instead of
  gathering into small dots (the steps start at blue-noise offsets). It showed most on the
  Cumulus clouds and in the fog.
- Seen from high above, the clouds now reach far towards the horizon instead of ending about
  20 km out. The higher the camera is over the clouds, the further they reach. From under the
  clouds nothing changes.
- The rain streaks near the camera are smaller and a little dimmer by default: half the length
  and width, 80% of the brightness. This reaches new installs and "Reset all settings"; everyone
  else keeps their streak settings, and 100% is still the old look.

## 1.1.1 — 2026-09-24

Mac and Linux, cloud fragments, and settings for the rain streaks. Saved cities do not change,
and every value in `VolumetricClouds.xml` is kept except those of the two removed vehicle-light
settings (see *Removed* below). Every new setting starts at a value that keeps the sky
exactly as it was (cloud fragments off, the rain streaks at 100% and white). The cloud shaders
were rebuilt for the fragments; with them off, the clouds look as before.

### New: cloud fragments

- Small, thin, see-through shreds of cloud around and between the big clouds, the ragged
  pieces real skies have beside their large clouds. They sit in the same layer, on the same
  flat base, move with the clouds and cast their own small shadows; the big clouds are drawn
  exactly as before.
- "Cloud fragments" on the in-game panel's Clouds tab sets how much of the sky they cover. It
  starts at 0 (none).
- "Fragment style", right under it, picks their look: Clustered (gathered around the edges of
  the big clouds), Scattered (spread over the sky in random patches) or Wispy (scattered, but
  thinner, fainter and more torn).
- They need some open sky: at a very high cloud intensity the big clouds leave no room for
  them. Rain still falls only from the big clouds.
- Nothing new is stored in saved cities: the fragments come from the same pattern and wind
  the city already keeps.

### New: Mac and Linux

- The mod now runs on the Mac version of the game and on the native Linux version. Until now
  it switched itself off there with a message. Anyone who kept it subscribed gets the clouds
  on their next launch, with the default settings (the volumetric fog and the advanced panel
  are off until you turn them on, as on Windows).
- Windows started with the `-force-glcore` launch option also gets the clouds now, instead of
  the message.
- If the clouds still cannot be drawn on a computer, the message now says what the mod needs
  on that system; on Linux it also says how to run the Windows version through Proton.
- Mac and Linux are new and experimental, and the mod's options page says so on those
  systems, with what to do if the game stutters.

### New: rain streak settings

- Five new settings for the raindrops that fall past the camera: streak length, streak width,
  streak brightness, streak colour and rain fall speed. They are in the Rain group of the
  in-game panel's Weather tab, which appears once "Show advanced options in the in-game
  panel" is ticked.
- At their defaults (100%, and white for the colour) the rain looks exactly as before.
- The fall speed also moves the rain curtains seen in the distance, so both stay in step.
- The colour works like the cloud colours: it changes the hue only, and the streaks still
  follow the sky's light.

### Fixes and changes

- On a Mac the mod's log file, `VolumetricClouds.log`, was never written: it looked for a
  folder that does not exist there. It is now written next to `VolumetricClouds.xml` on every
  system (on Windows that is the same folder as before).
- Every tooltip is now one short line. The long ones ran out of the game's tooltip box.
- The switch at the top of the in-game panel's Clouds tab, which turns the whole of this
  mod's sky off and on, is now labelled *Volumetric Weather* instead of *Show clouds*. The
  line under the mod's name in the mods list is shorter, so it no longer wraps.

### Removed

- *Adjust dynamic lights (vehicles)* on the Halos tab, with its two sliders, *Dynamic light
  size* and *Hide dynamic halos within*. It did not do what it said: besides vehicles it also
  shrank lamps placed with Intersection Marking Tool and other props, and it changed the light
  itself rather than only its glow, so switching it on put those lights out. Anyone who had it
  on gets the game's lights back.
- *Vehicle light halos* on the same tab. It made no visible difference anywhere between 0% and
  300%. Vehicle lights keep the glow they had at its default.

## 1.1.0 — 2026-09-23

Every value in `VolumetricClouds.xml` and everything in saved cities is kept as it is, and the
clouds look exactly as before until you pick a colour. The file gains five lines (the two
cloud colours, the fog colour, and where the mod's own button sits) and loses six, for
settings that no longer exist (see *Removed* below; the file's other values are untouched).
The settings that were on the options page's Weather, Light, Rendering and Halos tabs are now
in the in-game panel (see below).

### New: cloud and fog colours

- Two colours on the in-game panel's **Clouds** tab: the **sunlit side** (the tops and the
  sides facing the sun or the moon) and the **shaded side** (the undersides, lit by the sky,
  and the faint glow under the clouds at night -- over a city that is often orange). Warm tops
  over cool bases, a golden hour, a blue-grey storm, or pink clouds for fun.
- A colour changes only the hue: how bright the clouds are stays with the brightness settings.
  White, the default, leaves the clouds exactly as they were; greys do the same. The most
  saturated colours (pure red, pure blue) come out darker, to keep them from glowing.
- Each colour has the game's own colour picker, a field that takes `#FFC0CB`,
  `rgb(255, 192, 203)`, `255, 192, 203` or a name such as `pink` (Ctrl+C and Ctrl+V work in
  it), **Copy** and **Paste** buttons, and a **Default** button back to white.
  *Reset all settings to defaults* puts both back to white too.
- The volumetric fog has a colour of its own too, on the **Fog** tab under its cool/warm
  tint (which stays as it was): the same picker, the same rules, white leaves it as it is. The
  glow of the city's lights inside the fog keeps the lights' own colours.
- Rain, lightning and the cloud shadows on the ground keep their own colours.

### Fixes and changes

- Thunder is now quieter the further away the strike is: full volume within a kilometre,
  half at four, with the delay it already had. Until now every clap was as loud as one
  overhead. (The game's own strikes, in heavy rain, keep the game's flat volume.)
- Fixed street and building light halos flashing for a frame, every few seconds, while
  *Customise street and building light halos* is on and the city is growing. Whenever a
  building was built or changed, the game rebuilt the lights of that part of the map with its
  own halo material and drew them once before the mod could swap it back.
- On a Mac, on Linux, or on Windows forced onto OpenGL, where the clouds cannot be drawn, the
  mod now switches itself off when a city loads and says so in a message (once per launch),
  instead of carrying on with flat stand-in clouds. Nothing of it runs in that city. On
  Windows the message lists the usual causes and where the log is, for a report.
- The mod's version is now shown after its name in the mods list and on the options page, and
  at the top of its log, so a bug report can say which release it came from.
- The sky is now set in one place, the in-game panel. The mod's page in the game's options
  keeps only the mod itself: language, the panel's key and button, diagnostics and the reset
  buttons. The Weather, Light, Rendering and Halos settings are the in-game panel's advanced
  tabs; tick *Show advanced options in the in-game panel* on the options page to see them.
  Every value you set before is kept. The in-game panel no longer has a General tab.
- *Reset all settings to defaults* now also turns off *Volumetric fog* and *Show advanced
  options in the in-game panel* (it asks first, as before). Until now the reset left both as
  they were. After a reset the quality preset also reads *High* again, not *Custom*.
- Ticking or unticking *Show advanced options in the in-game panel* while the in-game panel
  is open now leaves it open, behind the options, instead of closing it.
- The mod's own button (the one shown when it is not in Unified UI) now shows its icon, matches
  Play It!'s button in size and style, and can be dragged anywhere on screen; it stays where
  you leave it.
- The log now also gives the computer's memory, and names any other mod that changes the same
  game code as this one, so a crash report can point at the cause.

### Removed

- The light halos have one switch, *Use the replacement halo shader*, instead of two: the
  second one (the game's own glow with only its fog changed) is gone. Anyone who had the halos
  on keeps them on. The *Fog amount* slider is gone too: the halos now grow in foggy weather
  the way the game's own do, following the game's fog or Play It!'s fog slider (or this mod's
  volumetric fog while it is on), instead of a fog value of their own.
- The flat billboard clouds are gone, with the *Raymarched volumetric clouds* switch and the
  two *Billboards* sliders. The 3D clouds are the mod; anyone who had switched to the flat
  pictures gets the real clouds.
- The *Debug: project a checkerboard instead of shadows* switch is gone from the options page.

## 1.0.0 — 2026-09-21

Published on the Steam Workshop as item 3805863507. First release line. Development history
before this point is in the git log; there were no earlier public versions, so nothing below
is a change from something a player has seen.

### Clouds and shadows

- Raymarched volumetric cloud layer with adjustable altitude, thickness, density, break-up and
  brightness, built from a tiling Perlin-Worley weather field and a 3D erosion noise.
- Real cloud shadows, cast by marching the same density function into the sun's directional
  light cookie. Gaps get full sun; nothing is dimmed globally.
- Coverage is solved against a threshold table, so an intensity setting means a share of the
  sky rather than an arbitrary number.
- Automatic cloud brightness driven by cover, with a manual override.

### Weather

- Cloud cover, rain, fog amount and wind direction follow the game's weather, which means
  random weather, disasters and weather mods such as Play It! all drive the sky.
- Per-channel overrides for photo work, and a *Follow the game's weather* button that clears
  all of them at once.
- The game's weather is read, never written, so solar plants and the weather stored in the
  savegame are exactly as they would be without the mod.

### Rain and lightning

- Rain curtains under the clouds that are raining, world-anchored near-camera streaks, and a
  rain mask that is a subset of the cloud cover by construction.
- Rain sound and wet roads follow the clouds, through the mod's single Harmony postfix on
  `WeatherManager.SampleRainIntensity`.
- The game's own rain renderers are silenced and restored; the mod stands down on winter maps.
- Lightning lights the clouds and the rain from inside, with a redrawn bolt, thunder delayed by
  the speed of sound, and visual-only storm lightning that never starts a fire. The game's own
  strikes — the ones that burn things — are untouched.

### Fog *(opt-in)*

- Volumetric fog as a cloud layer lying on the terrain: a real extinction, a top surface,
  self-shadowing, flow, and lighting through the cloud shadow map, which is what produces sun
  shafts under a broken sky.
- Fog amount is an exact share of the map, measured against what the GPU actually samples.
- Level by default, measured from the map's sea level like the game's own fog, so valleys fill
  and hills stand out of it; *Fog follows the ground* drapes it over the terrain instead.
- At night the fog is lit by the city's lights: it glows round street lamps, building lights and
  headlights, in their own colours, only where there is fog. The light halos are not changed. On
  by default with the fog; *Fog lit by the city's lights* switches it off.
- *Fog starts at* raises the underside of the layer, for fog that only exists higher up: around
  the hilltops when level, or hanging over everything like low cloud when it follows the ground.
- Off by default and confirmed before it turns on, because it is the most expensive feature.

### Night

- Clouds occlude the stars behind them instead of letting them leak through.
- A small, even, pale glow on the cloud undersides at night.

### Saved with the city

- Each city keeps its own sky in its savegame: the cloud and fog pattern, how far the wind has
  carried them, and the current fog amount. A loaded city looks as it did when it was saved; a
  city with no saved sky gets a new pattern.
- The record is 61 bytes under the mod's own key, and nothing of the game's data is written.
  Removing the mod should not corrupt a save: the game loads it the same way and writes the
  record back unread on the next save.
- *Reset cloud pattern* (Options → General) gives the loaded city a new arrangement of clouds
  and fog without changing any setting. *Reset all settings to defaults* leaves the pattern
  alone.
- Wind and fog drift are kept in double precision and handed to the shaders as wrapping
  phases, so a sky that has drifted for the whole life of a city stays as sharp as a new one,
  and the fog keeps its shape however long a session runs.

### Light halos *(opt-in)*

- Replacement halo shaders for both the batched lights (street lamps, building lights) and the
  dynamic lights (vehicles, and props from mods such as Intersection Marking Tool), with
  brightness, tightness and radius controls and a separate near-camera blend.
- Fixes the game's own bug where a halo becomes a solid box at fog values at or below -0.5.
- Removes the need for the Persistent Fog Adjuster hack, so world fog can be real again.

### Interface

- In-game panel on F4 (rebindable) or the Unified UI button: *Now*, *Clouds* and *Fog*.
- A five-tab page in the game's own mod options — *Weather*, *Light*, *Rendering*, *Halos*,
  *General* — each tab scrolling on its own.
- One settings catalog defines every setting once: its label, default, range, where it appears
  and what it greys out. Both interfaces and *Reset all settings to defaults* are drawn from it.
- Optionally mirror the five options tabs into the in-game panel.
- A quality preset that moves raymarch steps and shadow-map cost together, and *Detailed
  logging* for bug reports.
- Settings are kept in `VolumetricClouds.xml` next to the game's other mod settings, one
  commented line per setting with its range and default. It can be edited by hand, even with
  the game running: changes are picked up within a second. Out-of-range values are pulled
  back into range and bad lines are ignored, each noted in the log; a file that cannot be read
  at all is left untouched rather than overwritten.
- Tooltips in plain words: what each setting does and what raising or lowering it does.
- Ready for translation: every text is in a language file, and *Options → General* has a
  *Language* choice (following the game's language by default). English only for now.

### Known at release

- Windows / Direct3D 11 only; performance measured on one GPU, with the *Low* and *Medium*
  presets still provisional. No moon shadows. Secondary cameras also render the cloud volume.
  Scenarios get no clouds. See the README for the full list.
