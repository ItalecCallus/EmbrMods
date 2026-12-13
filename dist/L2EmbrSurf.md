# L2EmbrSurf
**L2EmbrSurf**: Counter-Strike style surf for Embr (BepInEx 5).

- Surf movement: air strafing, frictionless steep ramps, air accelerate and gravity settings, no speed cap (optional limit), CS:S-style
- Surf districts behind an **L2EmbrSurf** button on the tablet: Skyline, Canyon Run, Summit
- Stages, timer, splits and personal bests; no fire and no map boundaries on surf maps
- Custom music per map, through Embr's Music slider

**Requires:** Embr Custom Rescue Maps (`EmbrCustomMaps.dll`; its maps are optional). Embr Mod Menu is optional (adds a Surf tab).

**Install:** unzip into the Embr folder. Surf map bundles and music are not included (bundles are built from your own copy of the game; see `L2EmbrSurf/music/README.md` for music).

**1.0.2:** fixes the over-bright surf maps (extra suns switched off, calmer ambient) and removes the speed cap.

**1.1.0:** surf movement is now a port of Source's (CS:S) movement code: 66-tick sub-stepping, sv_airaccelerate 150, sv_gravity 800, Source ramp clipping with a rampbug guard, CS ground friction and jump, auto bunnyhop, no speed cap. Settings in the Surf tab.

**1.1.1:** ramps use Source-style collision (our own sweep and slide, no PhysX contact), fixing speed loss while holding into a ramp.
