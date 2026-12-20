# Astronomy, Celestial Mechanics, Night Cycles & Time in Valheim

## 1. System Overview

Temporal progression and celestial mechanics in *Valheim* define the rhythm of survival gameplay through the Environment Manager (`EnvMan.cs`). The game operates on a continuous day-night cycle lasting 1,200 real-time seconds (20 minutes per world day), split into daylight exploration ($70\%$, approximately 14 minutes) and high-danger nighttime survival ($30\%$, approximately 6 minutes).

The heavens above the Tenth World feature mythological celestial architecture: the colossal branches and glowing nebulae of the World Tree *Yggdrasil* span the dome of the sky, flanked by a dynamic sun, a waxing/waning moon, shooting stars, and atmospheric aurora displays. Nightfall drastically alters environmental safety: temperatures plunge to inflict the Cold status effect, creature spawn rates double, high-tier nocturnal predators (e.g., starred wolves, Wraiths, Fuling night patrols) emerge, and players can sleep in claimed beds to fast-forward the world clock to dawn.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
The astronomical and diurnal systems are orchestrated by the following components:
- **`EnvMan.cs`**: The master environmental controller:
  - Manages world time via `m_totalSeconds` (accumulated world ticks):
    $$\text{DayFraction} = \frac{t_{\text{seconds}} \pmod{L_{\text{day}}}}{L_{\text{day}}}$$
    where default day length $L_{\text{day}} = 1200\,\text{s}$ (20 minutes).
  - Diurnal State Transitions (`m_smoothDayFraction`):
    - *Dawn / Morning*: $0.20 \le \text{Fraction} < 0.25$ (invokes `OnMorning`).
    - *Day / Midday*: $0.25 \le \text{Fraction} < 0.70$ (`EnvMan.IsDay() == true`).
    - *Evening / Dusk*: $0.70 \le \text{Fraction} < 0.75$ (invokes `OnEvening`).
    - *Night*: $0.75 \le \text{Fraction} < 0.20$ (`EnvMan.IsNight() == true`).
  - Controls celestial transforms (`m_sunLight`, `m_dirLight`):
    - Rotates the directional sunlight around the world horizon based on DayFraction.
    - Lerps skybox ambient lighting, fog colors, and star dome visibility based on `EnvSetup` presets.
- **`SpawnSystem.cs`**: Controls creature ecology relative to diurnal time:
  - Spawners check `SpawnData.m_spawnAtNight` and `m_spawnAtDay`.
  - Star tier rolls: At night, probability of 1-star and 2-star creature variants increases dramatically (e.g., $10\%$ 1-star, $2\%$ 2-star in vanilla biomes).
- **`Game.cs` & `Bed.cs`**:
  - Bed sleep interaction requires `EnvMan.instance.IsAfternoon()` or `IsNight()`.
  - In multiplayer, sleeping fast-forwards time only when 100% of connected players in the server interact with a bed simultaneously.

### Technical Limitations & Observed Behaviors
1. **The 6-Minute Night Compression**:
   - At 1,200 seconds total day length, night lasts only approximately 360 seconds (6 minutes).
   - Because nighttime is so compressed, players rarely engage with night combat mechanics or nocturnal creatures; instead, they sit beside a bed and sleep immediately, effectively bypassing half of the game's atmospheric design.
2. **All-or-Nothing Multiplayer Bed Skip**:
   - Fast-forwarding night requires every single player connected to the server to sleep at the exact same instant. If one player is sailing, fighting in a dungeon, or AFK, the sleep sequence deadlocks, forcing all other players to wait out the dark in their beds.
3. **Static World Coordinates & Zero Seasonal Variation**:
   - The sun rises at exact east ($90^\circ$) and sets at exact west ($270^\circ$) year-round.
   - There are no seasons, axial tilt shifts, solstices, or variation in day length. Days 1, 50, and 500 have identical solar azimuths and identical 14/6 minute splits.
4. **Lack of Diegetic Chronometers**:
   - Vanilla provides no clock UI, sundial piece, or hour display. Players must gauge time by manually looking at the sun's position relative to terrain or waiting for the "Morning" / "Night is falling" center screen text banners.
5. **Interior Stratospheric Sun Bleed**:
   - Because interior dungeons are placed high in the sky ($Y \approx 5000\,\text{m}$), directional sun illumination can clip through room meshes, causing sunlight rays to pierce underground burial chambers and crypts.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[ValheimClock](https://thunderstore.io/c/valheim/p/orfox/ValheimClock/)** | *orfox* | Server-synchronized minimap clock widget supporting 12/24hr formats, weather forecast indicators, and day/night progress dials. | Client-side HUD addition reading `EnvMan.GetDayFraction`. |
| **[ArcanumClock](https://thunderstore.io/c/valheim/p/TheatreArcanum/ArcanumClock/)** | *TheatreArcanum* | Visual sun/moon orbital dial and day counter showing solar progression across the sky. | Custom UI widget anchored to the game HUD. |
| **[TimeControl](https://thunderstore.io/c/valheim/p/DrummerCraig/TimeControl/)** | *DrummerCraig* | Multiplier engine allowing servers to scale the day/night cycle length (e.g., extending days to 60 or 90 minutes). | Harmony patch modifying `EnvMan.m_dayLengthSec`. |
| **[ClockDaddy](https://thunderstore.io/c/valheim/p/Glasir/ClockDaddy/)** | *Glasir* | Clock display with customizable audio/visual alarms warning players before night falls. | Client HUD utility with audio cue triggers. |
| **[ClockMod](https://thunderstore.io/c/valheim/p/MahLanna/ClockMod/)** | *MahLanna* | Highly configurable text clock showing exact time, fuzzy descriptors ("Late Afternoon"), and world days. | Standalone UI text renderer. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **HUD Clock Displays & Timers**: Thoroughly solved by *ValheimClock*, *ArcanumClock*, and *ClockMod*.
- **Day Length Extension**: Solved by *TimeControl*, allowing 30–60 minute extended cycles.

### Open Technical White Space (Unaddressed)

1. **Percentage-Based Multiplayer Sleep Thresholds (The "Fair Sleep" Protocol)**:
   - *Current State*: 100% of server players must sleep simultaneously or night skip fails completely.
   - *White Space*: Dynamic vote sleep engine:
     - If $\ge 50\%$ of connected players are in bed, initiate an accelerated time-lapse transition ($4\text{x}$ to $8\text{x}$ world speed) rather than an instant skip.
     - Awake players outdoors experience an accelerated night with shifting stars and rising dawn, avoiding sudden time-jump desync.

2. **Diegetic Sundials & Solar Shadows (`VikingHorology`)**:
   - *Current State*: Players rely on floating digital HUD clock mods.
   - *White Space*: Physical hammer-buildable homestead pieces:
     - **Carved Rune Sundial**: A central gnomon peg mounted on a stone slab that casts realistic shadow lines across carved Norse hour marks ($I$ to $XII$).
     - **Water Hourglass (Clepsydra)**: Indoor water-drip piece indicating remaining hours of rested buff or daylight.

3. **Astronomical Seasons & Axial Tilt Dynamics**:
   - *Current State*: Solar arc is identical every day forever.
   - *White Space*: 4-season astronomical cycle based on world day count:
     - **Summer (Midsummer)**: Solar path shifts north; daylight expands to $85\%$ of the cycle (17 minutes), nights are brief twilights without full dark, and crops grow $20\%$ faster.
     - **Winter (Yule)**: Solar path dips low along the southern horizon; daylight shrinks to $40\%$ of the cycle (8 minutes), temperatures plunge to make nights freezing even in Meadows, and blizzards roll down from Mountains into Plains.

4. **Lunar Phases & Nocturnal Magic/Werewolf Surges**:
   - *Current State*: Moon is a static visual texture that provides minor ambient light.
   - *White Space*: 8-phase lunar cycle:
     - Track lunar age ($\text{Day} \pmod{8}$).
     - **Full Moon Nights**: Werewolves and Fenrings spawn with $+50\%$ health and higher star rates; Eitr regeneration is boosted by $+25\%$; fishing yields rare bioluminescent deep-sea species.
     - **New Moon Nights**: Total optical pitch-black darkness outside torch light; stealth sneak damage multiplier increases by $+1.0\text{x}$.
