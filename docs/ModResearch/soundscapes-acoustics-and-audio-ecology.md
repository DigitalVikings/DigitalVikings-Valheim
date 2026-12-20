# Soundscapes, Acoustics & Diegetic Audio Ecology in Valheim

## 1. System Overview

Audio in *Valheim* serves a dual role: establishing low-poly Norse atmospheric immersion and providing crucial situational awareness in survival gameplay. Sound cues inform the player of impending creature ambushes (e.g., the high-pitched hiss of a Deathsquito, the ground-trembling stomps of a Troll, or the rustle of Greydwarves in dense underbrush), notify them of status changes (rested state gain/loss, smelter fuel depletion, crop growth), and transition the soundtrack seamlessly between peaceful exploration, maritime sailing, and high-intensity boss encounters.

However, Valheim’s audio architecture is built on simple 3D point-source spatial attenuation and global mixer snapshots. It lacks physical environmental occlusion, material reverb profiling, directional acoustic refraction through open doorways, and dynamic combat music layering, resulting in a flat soundstage where heavy stone fortresses offer no acoustic isolation from external storms or howling wolves.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Vanilla audio playback is governed by two global singletons and helper spatial components:
- **`AudioMan.cs`**: The master audio manager managing ambient loops, environmental audio sources, sound effect concurrency, and Unity `AudioMixer` snapshots:
  - Manages wind sound intensity (`m_windLoopSource`), scaling volume and pitch based on `EnvMan.instance.GetWindIntensity()` ($\text{Vol} \in [0, 1]$, $\text{Pitch} \in [0.5, 1.5]$).
  - Calculates dynamic ocean wave ambience (`m_oceanAmbientSource`) by scanning nearby 9-zone heightmaps (`FindAverageOceanPoint()`) to locate the center of deep water zones ($> 10\,\text{m}$ depth).
  - Handles random biome ambient sound events (`BiomeAmbients`) on a randomized interval ($5\,\text{s}$ check, 50% chance).
  - Controls snapshot transitions between `Default`, `Menu`, and `Indoor` (`m_snapshotTransitionTime = 2f`), triggering low-pass filter ducking when the player stands inside sheltered structures.
  - Implements concurrency limiting via `RequestPlaySound(ZSFX sfx)` and `m_soundList` (CircularBuffer of 512 entries), throttling identical sounds played within 0.2 seconds (`m_concurrencyThreshold`).
- **`MusicMan.cs`**: Governs contextual background soundtrack playback:
  - Tracks music states: ambient exploration, combat timeout (`m_combatTimer = 4f`), sailing speed thresholds (`m_sailMusicShipSpeedThreshold = 3f`, duration $\ge 20\,\text{s}$), and location-specific tracks (caves, crypts, boss altars).
  - Blends music tracks linearly using `Mathf.MoveTowards(m_currentMusicVol, ..., dt / m_musicFadeTime)` over 3-second fade durations.
- **`ZSFX.cs`**: Networked spatial sound effect wrapper attached to prefabs. Controls min/max roll-off distance, spatial blend (2D vs 3D), and concurrency suppression.

### Technical Limitations & Observed Behaviors
1. **Total Absence of Physical Sound Occlusion**:
   - Unity `AudioSource` components attenuate strictly as a function of Euclidean distance ($\frac{1}{r}$ or logarithmic roll-off).
   - Solid obstacles (1-meter-thick stone walls, dirt embankments, closed wooden doors) do not dampen or filter sound. A Troll roar or storm thunder sounds completely unattenuated inside a sealed subterranean vault.
2. **Binary Indoor Snapshot Filter**:
   - The only acoustic variation for interior spaces is the `Indoor` AudioMixer snapshot, toggled when `Player.InShelter()` is true.
   - It applies a uniform global low-pass filter across all audio, without differentiating between sitting inside a straw hut vs a massive cavernous stone cathedral.
3. **Looping SFX Cacophony & Farm Clutter**:
   - In large player bases with clustered workpieces (e.g., 20 smelters, 10 spinning wheels, 30 tamed boars, 15 bee hives), overlapping `ZSFX` instances create ear fatigue and audio clipping.
   - Even with `forcedMaxConcurrentLoops = 5`, spatial positioning of clustered identical loops creates severe phasing and volume blooming.
4. **Binary "Hair-Trigger" Combat Music**:
   - `MusicMan.UpdateCombatMusic` activates combat tracks the instant any hostile creature detects the player (`m_combatTimer = 4f`), even if the creature is a trivial single Neek or a stuck Greydwarf 40 meters away.
   - There is no musical intensity graduation (e.g., percussion layer for minor scouts vs brass/choir for multi-troll raids or bosses).

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[TNS Music Overhaul](https://thunderstore.io/c/valheim/p/TrueNativeStudio/Music_Overhaul/)** | *TrueNativeStudio* | Adds 317 custom original musical compositions dynamically triggered by biomes, weather conditions, time of day, and combat states. | Replaces vanilla `MusicMan` playback routines with expansive custom sound banks. |
| **[Valheim Music Plus](https://thunderstore.io/c/valheim/p/Emberskald/Valheim_Music_Plus/)** | *Emberskald* | Ambient soundtrack overhaul tailored to each biome, player homestead, and boss fight, supporting custom `.ogg`/`.wav` drops. | Replaces vanilla clip references in `MusicMan.m_music`. |
| **[BetterSounds](https://thunderstore.io/c/valheim/p/BetterSounds/BetterSounds/)** | *BetterSounds* | Comprehensive SFX upgrade replacing creature vocalizations, environmental ambients, and weapon swing audio with high-fidelity assets. | Replaces native `AudioClip` references on vanilla prefabs. |
| **[Valheim Audio Control](https://thunderstore.io/c/valheim/p/XineladaLendaria/ValheimAudioControl/)** | *XineladaLendaria* | Granular volume sliders added to the native Settings menu separating mobs, environment, weapons, and player footsteps. | Harmony UI patch routing `AudioMixerGroup` volumes to custom config sliders. |
| **[SimpleAudioOptions](https://thunderstore.io/c/valheim/p/Azumatt/SimpleAudioOptions/)** | *Azumatt* | Low-level Unity audio engine configuration allowing adjustment of sample rates, speaker modes, and DSP buffer sizes to eliminate audio crackling. | Low-level `AudioSettings` configuration patch. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Custom Soundtrack Expansion & File Swapping**: Solved by *TNS Music Overhaul*, *Valheim Music Plus*, and *SimpleMusicReplacer*.
- **Granular Category Volume Sliders**: Solved by *Valheim Audio Control*, giving players fine control over tool, creature, and environmental levels.
- **Engine-Level Buffer & Latency Tuning**: Solved by *Azumatt/SimpleAudioOptions*, resolving crackling and buffer underruns in heavily populated servers.

### Open Technical White Space (Unaddressed)

1. **Raycast-Based Acoustic Occlusion & Structural Damping**:
   - *Current State*: Sounds pass through thick stone walls and dungeon gates as if standing in an open field.
   - *White Space*: A lightweight physics raycast dampener:
     - On sound trigger (`ZSFX.Play`), fire a single raycast from the audio source to `m_activeAudioListener` against the structural layer (`Piece` / `Default`).
     - If the ray hits solid building pieces, apply an `AudioLowPassFilter` component or reduce volume dynamically:
       $$\text{Volume}_{\text{eff}} = \text{BaseVol} \times (1.0 - 0.4 \times N_{\text{wood}} - 0.75 \times N_{\text{stone}})$$
     - Sitting inside a closed stone fortress completely muffles howling winds and monster roars outside, creating visceral auditory contrast when opening or closing heavy wooden doors.

2. **Adaptive Reverb Profiling & Environmental Cavity Sizing**:
   - *Current State*: Dungeons and large halls use static reverb zones or none at all.
   - *White Space*: Dynamic `AudioReverbZone` injection:
     - Sample roof height and enclosed room volume using 6-axis raycasts from the player's position.
     - Automatically scale reverb presets: small wooden bedrooms produce dry acoustic reflections; vaulted longhouses and stone halls generate rich cathedral reverbs; burial crypts produce damp, reflective slapback echoes.

3. **Graduated Threat-Tier Combat Music**:
   - *Current State*: Any agro triggers the loud combat music track, which abruptly cuts off 4 seconds after creature disengagement.
   - *White Space*: Threat-evaluated music orchestration:
     - Compute an aggregate threat score based on nearby actively aggressive entities:
       $$\text{Threat} = \sum_{\text{enemies}} \frac{\text{Tier} \times \text{MaxHP}}{\text{Distance}^2}$$
     - Threat $< 10$ (solitary Neek/Greyling): Suppress combat music; play only brief subtle tension stabs.
     - Threat $10 - 50$ (Troll, pack of wolves): Trigger standard energetic combat theme.
     - Threat $> 50$ (Base raid, multiple brutes/berserkers): Engage full-intensity layered battle percussion.

4. **Diegetic Weather Acoustics (Roof Rain Splatter & Structural Creaking)**:
   - *Current State*: Rain plays a single global 2D stereo loop regardless of whether the player is standing under a thatch roof or out in the mud.
   - *White Space*: Localized roof impact audio:
     - If sheltered under thatch/wood roofs during storms, fade the global wet rain loop and crossfade to a rich, warm "rain on timber/thatch" audio loop located at ceiling coordinates, transforming storms into cozy hearthside experiences.
