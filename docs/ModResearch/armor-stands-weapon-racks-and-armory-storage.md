# Valheim Research Dossier: Armor Stands, Weapon Racks & Armory Storage

## 1. System Overview
Equipment storage and visual presentation form the cornerstone of homestead armories and clan longhouses. Beyond generic wooden storage chests, Valheim enables players to diegetically display and equip war gear in physical space using **Armor Stands** (`ArmorStand.cs`) and **Item Stands** (`ItemStand.cs`). Managed in tandem with `VisEquipment.cs`, these pieces render equippable 3D item models, weapon sheaths, shield emblazonments, and armor cloth simulations (`Cloth.cs`) directly in world space.

Despite their aesthetic appeal, the underlying armory architecture suffers from severe logistical and mechanical friction: Armor Stands lack 1-click full-loadout swapping (requiring players to pick off individual helmets, greaves, and cuirasses piece-by-piece), Item Stands only hold a single weapon/tool (forcing builders to place 50 individual small pieces that inflate ZDO network overhead), and swapping equipment frequently triggers encumbrance drops where gear spills onto the dirt.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Display furniture is governed across two primary systems:

1. **`ArmorStand.cs` (Full-Set Mannequins)**:
   - **Slot Mapping**: Encapsulates a list of `ArmorStandSlot` structs, each linked to a `VisSlot` (`Head`, `Chest`, `Legs`, `Shoulder`, `Hand`, `HandBack`).
   - **Hotbar Attachment & Pose Cycling**: Players attach items by hovering over a specific slot switch collider and pressing the corresponding hotbar key ($1$–$8$). Poses are toggled via `m_changePoseSwitch` cycling an animator integer (`s_pose`).
   - **Network Synchronization**: Item attachments are serialized in ZDO variables using stable key hashes (`s_itemKeyHashes[i]` and `s_variantKeyHashes[i]`).
   - **Piece-by-Piece Interaction**: Interacting via $E$ only removes or swaps the single piece targeted by the player's crosshair.

2. **`ItemStand.cs` (Single-Item Displays)**:
   - Implements horizontal (tables) and vertical (walls) variants.
   - Holds exactly $1$ item prefab, attaching the child `attach_skin` or `attach` transform to the stand node.
   - Requires individual ZDO allocations and colliders for every displayed weapon or trophy.

3. **`VisEquipment.cs` & Cloth LOD Simulation**:
   - Armor Stands inherit `VisEquipment`, instantiating identical skinned mesh renderers to the player avatar.
   - Mannequins manage procedural cape physics: `Cloth` components disable physics simulation if `Vector3.Distance` exceeds `m_clothSimLodDistance * QualitySettings.lodBias`.

### Technical Limitations
- **Absence of 1-Click Loadout Swapping**: In vanilla, an Armor Stand cannot function as an automated wardrobe. Transitioning from a light "Farming/Mining" gear set (Root Armor, Pickaxe, Cultivator) to heavy "Combat/Boss" plate (Flametal, Shield, Atgeir) requires dozens of tedious clicks and inventory juggling.
- **Inventory Overflow & Floor Drops**: If a player's inventory lacks sufficient free slots or carry capacity when stripping an Armor Stand, surplus items immediately drop onto the floor (`ItemDrop.OnCreateNew`), forcing manual cleanup.
- **Single-Item Stand ZDO Bloat**: Because vanilla `ItemStand` pieces only hold 1 item each, building an authentic Viking armory with rows of spears, axes, and round shields requires placing dozens of individual stands, inflating sector ZDO counts and exacerbating multiplayer sync lag.
- **Absence of Dedicated Armory Furniture**: Valheim lacks historical Norse armory pieces: vertical spear racks (*geir-rekkjur*), wall-mounted shield arrays, sword barrels, and arrow fletching cabinets.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **Storehouse** | [Storehouse team](https://thunderstore.io/c/valheim/p/Storehouse/Storehouse/) | Dedicated armory & weapon rack furniture | Adds multi-weapon racks, bow cabinets, armory rails, and equipment islands with custom models. | Primarily a static furniture asset expansion; does not provide programmatic 1-click loadout management. |
| **CDEV AdvancedArmorStand** | [CDEVx](https://thunderstore.io/c/valheim/p/CDEVx/CDEV_AdvancedArmorStand/) | Container UI & 1-click loadout swap | Opens Armor Stands with a dedicated character-sheet UI; lets players swap entire kits in one click. | Solves loadout swapping cleanly via UI; retains standard vanilla mannequin models. |
| **RunicDisplayStands** | [Chazman](https://thunderstore.io/c/valheim/p/Chazman/RunicDisplayStands/) | Functional storage container stands | Turns display stands into functional containers that pull and store loadout sets. | Complex UI overlay; can conflict with custom inventory sorting mods. |
| **BalrondWeaponCrate** | [Balrond](https://thunderstore.io/c/valheim/p/Balrond/BalrondWeaponCrate/) | Multi-weapon display crates | Allows placing multiple weapons directly into crates like the vanilla serving tray. | Decorative focus; does not integrate with player combat loadout profiles. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- 1-click full gear swapping via Armor Stand interaction (*CDEV AdvancedArmorStand*).
- Multi-weapon storage and display racks (*Storehouse*, *BalrondWeaponCrate*).
- Interactive container UI for mannequins (*RunicDisplayStands*).

### Open Architectural White Space
- **Quick-Shift Loadout Wardrobes (`Shift + E`)**:
  - Patching `ArmorStand.Interact`: pressing `Shift + E` instantly swaps all currently equipped player armor, cape, utility belt, and hotbar slots with the items on the stand in a single atomic transaction, swapping a Mining kit for a Combat kit in $0.1$ seconds.
- **Multi-Slot Norse Spear & Shield Racks**:
  - A single buildable piece that stores and renders up to $6$ spears or $6$ round shields in a neat horizontal array: uses a single compound mesh and a single ZDO byte array, reducing sector entity overhead by $80\%$.
- **Clan Armory Arsenal Permissions & Wards (`VikingWards`)**:
  - Restricting Armor Stand access via Clan Wards, allowing officers to stock standardized equipment sets for newly joined Vikings or raid parties.
- **Settlement Guard Arming Stations (`VikingAI`)**:
  - Settlement NPC companions automatically walking to an Armor Stand to equip bows or shields when a base raid horn sounds, and returning their weapons to the rack when peace is restored.
