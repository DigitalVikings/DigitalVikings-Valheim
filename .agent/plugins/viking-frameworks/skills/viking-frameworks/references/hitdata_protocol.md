# VikingLib HitData Binary Protocol Reference

VikingLib establishes a binary serialization protocol extending native `HitData`, ensuring attack metadata (combo steps, sweep target indexes, pickaxe chunks, custom flags) traverses local loops and network RPCs (`Character.RPC_Damage`, `WearNTear.RPC_Damage`, `Destructible.RPC_Damage`) with 100% fidelity.

---

## Binary Layout (Version 1)

When `HitData.Serialize(ref ZPackage pkg)` executes, VikingLib appends:
- **Magic Header**: `0x564B4C42` (`"VKLB"`) (4 bytes, `int32`)
- **Protocol Version**: `0x01` (1 byte, `byte`)
- **TargetIndex**: Target index in multi-target sweep (2 bytes, `int16`)
- **TargetCount**: Total targets hit in sweep (2 bytes, `int16`)
- **IsPickaxeSpecial**: Ore chunk split active (1 byte, `bool`)
- **PickaxeChunkCount**: Chunks hit simultaneously (2 bytes, `int16`)
- **CustomFlags**: Downstream feature bitmask (4 bytes, `uint32`)
- **StepKey**: Combo step identifier (`ZPackage.WriteString`)
- **DisplayName**: Weapon or attack name (`ZPackage.WriteString`)

If no `WeaponAttackInfo` is attached to `HitData`, a single 4-byte `0` marker is written.

---

## Stream Bounds & Safe Rewind Invariant

In `HitData.Deserialize(ref ZPackage pkg)`:
```csharp
int curPos = pkg.GetPos();
if (curPos + 4 <= pkg.Size())
{
    int magic = pkg.ReadInt();
    if (magic == VikingLibHitMagic) // 0x564B4C42 ("VKLB")
    {
        byte version = pkg.ReadByte();
        var info = WeaponAttackInfo.Deserialize(pkg, version, __instance);
        if (info != null) WeaponAttackRegistry.RegisterHitAttack(__instance, info);
    }
    else if (magic != 0)
    {
        // Unrecognized payload: rewind to protect downstream RPC parameters
        pkg.SetPos(curPos);
    }
}
```

---

## Attack Cloning & Weak Table Lifecycle

- **Sweep Cloning**: In `HitData.Clone()`, `PostfixClone` copies `WeaponAttackInfo` so targets in multi-hit sweeps have isolated instances.
- **Weak References**: Stored in `ConditionalWeakTable<HitData, WeaponAttackInfo>`. Automatically garbage-collected with `HitData`; zero memory leaks and thread-safe.

---

## Usage in Downstream Mods

```csharp
// Attaching custom flags
if (WeaponAttackRegistry.TryGetHitAttack(hit, out var attackInfo))
{
    attackInfo.CustomFlags |= MyModFlags.ArmorSunder;
}

// Reading in Damage Pipeline
if (WeaponAttackRegistry.TryGetHitAttack(ctx.Hit, out var attackInfo))
{
    if ((attackInfo.CustomFlags & MyModFlags.ArmorSunder) != 0)
    {
        ctx.ArmorPenetrationPercent += 0.25f;
    }
}
```
