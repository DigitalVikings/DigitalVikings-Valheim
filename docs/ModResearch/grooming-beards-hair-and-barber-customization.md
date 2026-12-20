# Valheim Research Dossier: Grooming, Beards, Hair & Barber Customization

## 1. System Overview
Character visual identity in Valheim expresses the legendary Viking aesthetic through braided hairstyles, battle beards, and war-hardened facial features. Originally frozen permanently upon character creation, character appearance can be dynamically modified in-game using the **Barber Station** (`BarberStation.cs`) introduced in the *Hildir's Request* update. Interfacing with `VisEquipment.cs`, `PlayerCustomizaton.cs`, and `PlayerProfile`, the station enables players to spend gold coins to cycle hairstyles, trim facial beards, and adjust hair pigmentation in real-time.

Despite offering appreciated aesthetic agency, the grooming loop remains mechanically superficial: hair and beards never grow dynamically over time (a warrior surviving 200 days in the frozen mountains retains the exact same razor-trimmed stubble they spawned with), metal helmets forcefully hide hair meshes (inducing immersion-breaking "helmet baldness"), and the system lacks historical Norse grooming items—such as carved bone combs, bronze razors, woad war paint, or ritual tattooing.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Grooming mechanics are governed across three systems:

1. **`BarberStation.cs` (Interaction & Palette Modification)**:
   - Built after returning Hildir's brass quest chests.
   - Interacting with the stool opens the character customizer UI, querying `m_hairItem` and `m_beardItem` lists from `ObjectDB`.
   - Allows selecting discrete string prefab identifiers (e.g. `Hair1`, `Beard8`) and picking hair/beard RGB color vectors.
   - Deducts gold coins from player inventory upon confirming changes.

2. **Networked Synchronization (`VisEquipment.cs`)**:
   - `Player.m_visEquipment` serializes the active hair and beard hash into ZDO variables (`s_hair` and `s_beard`).
   - Clients render the corresponding skinned mesh renderers parented to the head bone hierarchy (`m_head`).

3. **Helmet Mesh Hiding Architecture**:
   - To prevent long braided hair and voluminous beards from clipping through solid metal helmets (Iron Helmet, Padded Helmet, Flametal Helmet), `VisEquipment` implements boolean flags:
     ```csharp
     if (helmetItem != null && helmetItem.m_shared.m_hideHair) {
         m_hair.SetActive(false);
     }
     ```
   - This causes full-face and open-faced helmets alike to completely vanish the player's hair, giving characters an awkward bald look whenever head protection is equipped.

### Technical Limitations
- **Static Biological Freeze (Zero Dynamic Growth)**: Valheim has zero concept of time-based hair or beard maturation. Surviving grueling maritime voyages or weeks marooned in the Swamps produces zero physical signs of wilderness exposure.
- **The "Helmet Baldness" Syndrome**: Wearing historical Viking spectacled helmets (such as the Drake Helmet) completely hides the character's long braids, even though open back-of-the-neck helmets should naturally display flowing hair.
- **Total Absence of War Paint or Tattoos**: Historical Norse warriors and Skjaldmær (shield-maidens) made frequent use of blue woad pigment, eye kohl, and runic skin markings. Valheim provides zero skin decal or tattoo layers.
- **Lack of Physical Grooming Items**: Norse archaeological excavations routinely discover elaborate carved bone lice combs, ear spoons, and grooming tweezers. In Valheim, hair styling exists solely as a magical chair menu.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **ValheimBarber** | [Morgnar](https://thunderstore.io/c/valheim/p/Morgnar/ValheimBarber/) | Full RGB & brightness customization | Expands barber panels with granular color pickers, brightness sliders, and glowing eye toggles. | UI enhancement; retains static hair models without dynamic growth or helmet clipping fixes. |
| **DyeHard** | [ComfyMods](https://thunderstore.io/c/valheim/p/ComfyMods/DyeHard/) | In-game hair and beard color editor | Lightweight tool allowing real-time palette changes for player hair and beards. | Pure recoloring utility; does not add new hair models, tattoos, or grooming items. |
| **Windstrides Cinematic Hair** | [LargatosMagos](https://thunderstore.io/c/valheim/p/LargatosMagos/Windstrides_Cinematic_Female_Hair/) | Physics-enabled cinematic hairstyles | Adds high-fidelity ponytail and braid meshes matching official cinematic trailers. | Asset addition; operates within standard vanilla helmet-hiding constraints. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Granular RGB color sliders and brightness controls (*ValheimBarber*, *DyeHard*).
- New cinematic hair assets with cloth physics (*Windstrides Cinematic Hair*).

### Open Architectural White Space
- **Dynamic Wilderness Beard & Hair Growth**:
  - Tracking in-game days since last grooming in `Player.m_customData`: hair and beards slowly advance through 4 visual length stages (Stubble $\to$ Trimmed $\to$ Braided $\to$ Grizzled Wildman) over 30 in-game days, visually displaying a Viking's survival tenure.
- **Contextual Helmet Hair Meshes (Eliminating Baldness)**:
  - Replacing binary `m_hideHair` with tucked-hair variants: open-face helmets (Drake Helmet, Bronze Helmet) maintaining low braids and beard knots protruding from beneath iron aventails and cheek guards.
- **Woad War Paint & Runic Tattoo Stencils**:
  - Using thistle extract, coal dust, and dragon tears in the Barber Station to paint authentic blue and black runic war paint patterns onto faces and shoulders, providing a minor $+5\%$ intimidation or stagger resistance buff.
- **Craftable Bone Combs & Grooming Kits**:
  - Carving antler/bone combs and bronze razors: allowing players to groom their hair and trim beards beside campfires in the field without traveling back to Hildir's settlement.
- **Thermal Beard Frosting in Freezing Weather**:
  - Long beards accumulating procedural frost particles and white hoarfrost when exposed to freezing blizzard weather in the Mountains (`VikingClimate`).
