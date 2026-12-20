# Player Emotes, Gestures, Animation Blending & Immersion in Valheim

## 1. System Overview

Social expression, roleplay communication, and character body language in *Valheim* operate through the player emote and gesture framework (`Player.StartEmote`, `ZSyncAnimation.cs`). In multiplayer survival settlements, non-verbal gestures allow Vikings to communicate intent, celebrate victories, express grief, and immerse themselves in domestic longhouse life.

Vanilla gestures include waves, cheers, bows, challenging flexes, crying in despair, headbanging, pointing, and sitting. Sitting functions as both a social pose and a core survival mechanic: pressing `X` causes the character to sit cross-legged on the ground, or interacting with a constructed chair or bench (`Chair.cs`) attaches the character to the piece, activating shelter and campfire rest state accumulation (`SE_Resting`).

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Emote execution and networked animation synchronization are managed by the following components:
- **`Player.StartEmote(string emote, bool oneshot = true)`**:
  - Validates player state: cancels if moving, attacking, drawing bows, or attached to ships (`IsAttached()`).
  - Network Synchronization:
    ```csharp
    int emoteID = m_nview.GetZDO().GetInt(ZDOVars.s_emoteID);
    m_nview.GetZDO().Set(ZDOVars.s_emoteID, emoteID + 1);
    m_nview.GetZDO().Set(ZDOVars.s_emote, emote);
    m_nview.GetZDO().Set(ZDOVars.s_emoteOneshot, oneshot);
    ```
    Increments the network revision ID to trigger state transitions across remote clients.
- **`ZSyncAnimation.cs`**:
  - The networked animation synchronization layer attached to characters. Bridges Unity `Animator` triggers across the network by packaging float, int, and bool parameters into ZDO variables.
- **`Chair.cs`**:
  - The interactive furniture piece:
    - Interacting anchors the player transform to `m_attachPoint`.
    - Invokes `Player.AttachStart` with `m_attachAnimation = "attach_chair"`.
    - Automatically grants the sitting state (`Player.IsSitting() == true`), enabling resting comfort calculation.

### Technical Limitations & Observed Behaviors
1. **Total Locomotion Lockout (Zero Upper-Body Layering)**:
   - In vanilla, triggering an emote requires standing completely still (`CanMove() == true`).
   - Movement inputs immediately abort the emote. Players cannot perform upper-body gestures while running (e.g., waving a hand while sprinting toward an incoming longship, or pointing toward a troll while walking backward).
2. **Clunky Chat Command Interface**:
   - In baseline Valheim, executing an emote requires opening the text chat console and manually typing command strings (`/wave`, `/point`, `/cheer`, `/blowkiss`, `/sit`).
   - Typing commands during fast-paced multiplayer combat or exploration introduces severe friction.
3. **Rigid Sitting Posture & Lack of Sleep Animations**:
   - Characters sitting on benches sit in a single, rigid upright military posture. There are no relaxed lounging postures, leaning on elbows, or reclining by the hearth.
   - Interacting with a bed immediately fades the screen to black; characters do not physically lie down, pull blankets, or close their eyes.
4. **No Gesture Reaction from NPCs / Wild Fauna**:
   - Tamed animals and friendly NPC companions (`Dvergr`, `Trader`) are completely blind to player emotes. Waving, cheering, or bowing triggers zero reaction from surrounding entities.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[Valheim Too Many Emotes](https://thunderstore.io/c/valheim/p/Tchernobill/Valheim_TooManyEmotes/)** | *Tchernobill* | Massive expansion adding 300+ custom animations (poses, dances, cheers), animated preview wheels, and synchronized group dances. | Asset-heavy animation framework with custom UI radial wheels. |
| **[EmoteWheel](https://thunderstore.io/c/valheim/p/virtuaCode/EmoteWheel/)** | *virtuaCode* | Streamlined client-side radial menu triggered by holding a hotkey ('T'), eliminating the need to type chat commands. | Client-side GUI overlay mapping vanilla emote triggers. |
| **[BetterEmote](https://thunderstore.io/c/valheim/p/ishid4/BetterEmote/)** | *ishid4* | Progression-tied emote unlocking: defeating bosses drops rare emotes, with synchronized player clapping and cheering. | Progression patch hooking `Player.StartEmote`. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Radial Emote Selection Wheel**: Solved by *EmoteWheel* and *TooManyEmotes*, eliminating manual chat typing.
- **Vast Custom Dance / Pose Libraries**: Covered by *TooManyEmotes*.

### Open Technical White Space (Unaddressed)

1. **Upper-Body Masked Animation Layering (`VikingAnimation`)**:
   - *Current State*: Emotes lock full-body movement completely.
   - *White Space*: Unity Avatar Mask upper-body blending:
     - Isolate spine, arms, and head bones into an upper-body animation layer.
     - Gestures (waving, pointing, raising drinking horns, cheering) execute exclusively on the upper-body layer, allowing players to sprint, walk, and steer boats while simultaneously gesturing to clan mates.

2. **Diegetic NPC Emote Acknowledgement (`VikingAI` Social Integration)**:
   - *Current State*: NPCs completely ignore player gestures.
   - *White Space*: Social sensory perception:
     - Tamed wolves and boars wag tails, bark, or nuzzle when the player kneels or sits beside them.
     - Friendly settlement villagers and guard mercenaries (`VikingAI`) bow or salute back when the player waves at them, creating alive, responsive settlement communities.

3. **Contextual Sitting & Lounging Relaxations**:
   - *Current State*: Stiff military posture on chairs.
   - *White Space*: Variable domestic postures:
     - Sitting continuously for $> 60\,\text{s}$ transitions the character into relaxed lounging poses (resting head on hand, leaning back, stretching legs toward the hearth).
     - Sleeping in beds renders an in-world sleeping animation with rhythmic chest breathing, visible to other players before the night skip executes.

4. **Tactical Combat Hand Signals**:
   - *Current State*: Pointing is a generic social arm raise.
   - *White Space*: Functional military gestures:
     - Pointing at a creature paints a temporary tactical crosshair beacon visible to all clan members.
     - Gesturing "Halt" or "Follow" directs nearby `VikingAI` companion followers without opening text menus.
