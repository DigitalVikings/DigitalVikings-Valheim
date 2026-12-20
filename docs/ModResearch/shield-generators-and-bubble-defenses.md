# Valheim Research Dossier: Shield Generators & Kinetic Bubble Defenses

## 1. System Overview
With the Ashlands expansion, Valheim introduced high-tech defensive ward architecture in the form of the **Shield Generator** (`ShieldGenerator.cs`). Designed to protect homesteads against apocalyptic volcanic cinder storms and siege bombardments, the Shield Generator consumes bone fuel (Bones, Charred Bones) to generate an expanding spherical forcefield dome. Interfacing with `WearNTear.cs` and `ShieldDomeImageEffect`, the shield dome intercepts incoming hostile projectiles, shields interior building pieces from corrosive ashfall, and can discharge a radial shockwave attack (`RPC_Attack`).

While the signed-distance-field (SDF) shader rendering and ballistic interception provide spectacular visual protection, the system suffers from key structural limitations: the forcefield intercepts only physical projectiles (allowing hostile melee warriors, asksvins, and trolls to walk through the energy membrane unimpeded), the dome is strictly locked to late-game Ashlands progression, the spherical geometry cannot conform to modular castle battlements, and fuel drains rapidly under sustained siege fire without auto-supply pipelines.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Shield bubble mechanics are governed by `ShieldGenerator.cs`:

1. **Signed-Distance-Field (SDF) Spherical Dome**:
   - Multiple shield generators blend seamlessly using a smooth minimum SDF function:
     ```csharp
     private static float SDFSmoothMin(float a, float b, float k) {
         k *= 6f;
         float num = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k;
         return Mathf.Min(a, b) - num * num * num * k * (1f / 6f);
     }
     ```
   - When two shield generators overlap, their forcefield domes fuse into a unified organic energy volume without internal intersecting clipping artifacts.

2. **Ballistic Projectile Interception (`OnProjectileHit`)**:
   - The dome detects overlapping `Projectile` colliders:
     ```csharp
     public void OnProjectileHit(GameObject obj) {
         Vector3 pos = obj.transform.position;
         Projectile proj = obj.GetComponent<Projectile>();
         proj?.OnHit(null, pos, water: false, -obj.transform.forward);
         ZNetScene.instance.Destroy(obj.gameObject);
         if (m_fuelPerDamage > 0f) {
             float fuelCost = m_fuelPerDamage * (proj ? proj.m_damage.GetTotalDamage() : 10f);
             SetFuel(GetFuel() - fuelCost);
         }
     }
     ```
   - The projectile is instantly detonated and deleted, while the generator absorbs fuel damage proportional to the hit's raw damage value.

3. **Weather & Ashfall Shielding (`WearNTear.IsInsideShieldCached`)**:
   - Pieces located within `DistanceToShieldWall(pos) < 0` register as protected, granting complete immunity to unroofed ashfall damage (`Game.instance.m_ashDamage`) and rain rot.

4. **Radial Discharge Attack (`m_attackChargeTime = 900f`)**:
   - Charging over $15$ minutes, interacting with a fully primed generator releases a high-impulse shockwave (`RPC_Attack`) that blasts away surrounding enemies.

### Technical Limitations
- **The "Walk-Through" Melee Flaw**: The shield dome's physics layer filters solely for projectiles. Melee siege creatures—such as Charred Warriors, Asksvins, and Morgen brutes—pass directly through the energy membrane without suffering speed reduction, repulsive force, or electric barrier damage.
- **Strict Ashlands Late-Game Gating**: Shield generators require Ashlands-tier materials and Charred Bones. Early and mid-game bases in Black Forest or Swamps have zero forcefield defenses against Drake frost blasts, Shaman poison spits, or Ballista crossfire.
- **Fixed Spherical Footprint**: Shield domes are strictly spherical, leaving the corners of square stone castles exposed while projecting uselessly over exterior moats and cliffs.
- **Zero Automated Bone Channelling**: Sustained raids during multiplayer events deplete the $10$-unit fuel capacity in seconds, requiring players to stand beside the generator manually shoving bones into the hopper.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **WardIsLove** | [Azumatt](https://thunderstore.io/c/valheim/p/Azumatt/WardIsLove/) | Complete ward & defensive bubble overhaul | Adds massive dome shields to standard wooden wards with customizable damage reduction and monster repulsion. | Expansive server administration tool; replaces vanilla ward logic rather than expanding Shield Generators. |
| **ValheimDefenders** | [Vystyk](https://thunderstore.io/c/valheim/p/Vystyk/ValheimDefenders/) | Tiered elemental defense towers & shields | Introduces elemental shield bubbles and magical turrets across multiple game biomes. | Heavy asset expansion; focuses on automated offensive turrets rather than physical base shielding. |
| **ShieldGeneratorTweaks** | [Various](https://thunderstore.io/c/valheim/p/OdinPlus/ShieldGeneratorTweaks/) | Fuel capacity & radius configuration | Exposes fuel capacities, consumption rates, and dome radius multipliers to configuration files. | Scalar tuning; does not alter collision layers to repel melee mobs or add auto-reloading. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Universal protective domes for earlier game biomes (*WardIsLove*).
- Elemental defense turrets and ward scaling (*ValheimDefenders*).
- Customizable fuel efficiency and shield radius (*ShieldGeneratorTweaks*).

### Open Architectural White Space
- **Kinetic Repulsion Membrane for Melee Invaders (`VikingWards`)**:
  - Patching `Character.Update` when intersecting the shield boundary: applying a repulsive physics velocity vector along `DirectionToShieldWall(pos)`, physically preventing heavy melee monsters from walking through the dome unless the generator's fuel is exhausted.
- **Eitr-Powered Early-Game Ward Wards**:
  - Introducing lower-tier crystalline shield lanterns crafted from Surtling Cores and Eitr: emits smaller $10$m domes that protect coastal outposts from drake frost barrages.
- **Conformal Castle Wall Shielding**:
  - Allowing shield generators to link with adjacent Stone/Grausten wall pieces: projecting energy along the perimeter of the physical battlements rather than in an arbitrary sphere.
- **Pneumatic Hopper Pipe Feeding**:
  - Snapping bone storage containers directly to the generator's base: automatically feeds bone fragments into the generator when fuel drops below $20\%$, sustaining defenses during extended siege raids.
- **Energy Deflection Overload Procs**:
  - Upgrading the generator with a *Reflective Prism*: intercepted ballista bolts and catapult boulders have a $30\%$ chance to ricochet backward toward the attacker rather than merely absorbing into fuel.
