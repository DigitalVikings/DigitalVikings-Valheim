# Multiplayer Networking, ZDO Architecture & Data Sync in Valheim

## 1. System Overview

Multiplayer networking in *Valheim* uses a hybrid peer-to-peer / client-hosted authoritative model over Steamworks or direct socket connections (`ZNet.cs`). Instead of a traditional dedicated server executing full world simulation on a central physics loop, Valheim delegates authority over individual game entities (monsters, boats, carts, terrain, building pieces) dynamically to whichever player client is closest to that entity.

At the core of this system lies the **ZDO (Zero Data Object)** architecture (`ZDOMan.cs`, `ZDO.cs`). Every networked prefab in the world possesses a corresponding ZDO storing lightweight primitive state dictionaries (Floats, Ints, Longs, Strings, Vec3s, Quats, Byte Arrays). These ZDOs are synchronized asynchronously between clients and servers at a baseline 20Hz tick frequency.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Valheim's networking stack is implemented through the following components:
- **`ZDOMan.cs`**: The master ZDO manager:
  - Manages the global hashmap of live ZDOs (`Dictionary<ZDOID, ZDO> m_objectsByID`).
  - Evaluates network transmission in `SendZDOs(ZDOPeer peer, bool flush)`:
    - Reads current socket queue size: `int sendQueueSize = peer.m_peer.m_socket.GetSendQueueSize()`.
    - **Hardcoded 10 KB Buffer Cap**: Enforces `if (!flush && sendQueueSize > 10240) return false;`. If the outbound socket queue exceeds 10,240 bytes, all ZDO synchronization to that client immediately halts until the buffer drains below 2,048 bytes.
    - Serializes modified ZDOs (`DataRevision` / `OwnerRevision`) into a compressed binary package (`ZPackage`) and transmits via `peer.m_rpc.Invoke("ZDOData", pkg)`.
- **`ZDO.cs`**: The networked state container:
  - Backed by dictionary lookups keyed by 32-bit stable string hashes (`m_floats`, `m_ints`, `m_longs`, `m_strings`, `m_vec3`, `m_quats`, `m_byteArrays`).
  - Serializes state into `ZPackage` streams.
- **`ZNetView.cs`**: The Unity MonoBehaviour linking physical GameObject instances to their virtual ZDO:
  - Manages entity ownership (`m_nview.IsOwner()`).
  - Invokes remote procedure calls across clients and servers via `m_nview.InvokeRPC(...)` and `ZRoutedRpc.cs`.
- **`ZNet.cs`**: Coordinates peer handshakes, Steam/socket transport layers, server passwords, and client disconnects.

### Technical Limitations & Observed Behaviors
1. **The 10 KB Socket Queue Throttle ("Desync Choke")**:
   - The engine's hardcoded 10,240-byte socket send queue (`ZDOMan.SendZDOs`) was designed for dial-up / low-bandwidth mobile connections.
   - When multiple players enter a large player settlement with 5,000+ building pieces, or engage in naval voyages with 10+ crew members, total ZDO delta updates immediately overwhelm the 10 KB limit. Transmission stops, creating seconds of desync, invisible enemies, rubberbanding boats, and delayed damage registration.
2. **Moving Entity Full-ZDO Telemetry Spam**:
   - Moving entities (boats, carts, characters) update position continually.
   - On each position step, `ZDOMan` resends the entity's *entire* ZDO state dictionary rather than a lightweight delta vector, wasting bandwidth on static variables (names, colors, container IDs).
3. **Session-Ephemeral ZDOIDs**:
   - `ZDOID.Reset()` is invoked whenever a world unloads or the client returns to the main menu. On every world load, `ZDO.Load` renumbers entity `ZDOID` identifiers sequentially from 0.
   - Storing a `ZDOID` as a persistent reference inside a config file or external ZDO field corrupts state across sessions.
4. **Client-Authoritative Ownership Handoff Stutter**:
   - Because simulation authority over creatures shifts to whichever player is physically nearest (`BaseAI` ownership transfer), if a monster is engaged by two players at different pings, ownership rapidly alternates back and forth. This causes the creature to stutter, reset attack animations, or teleport across small distances.
5. **Lossy Key Removal (`ZDO.Remove*`)**:
   - Calling `ZDO.RemoveInt` or `Remove*` only deletes the key locally on that machine; remote peers receive updates via `ZDO.Deserialize`, which only overwrites present keys without deleting absent ones. Removing keys across network peers requires writing explicit zero/null sentinel values.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[BetterNetworking Valheim](https://thunderstore.io/c/valheim/p/CW_Jesse/BetterNetworking_Valheim/)** | *CW_Jesse* | Dynamic socket queue expansion (uncapping 10 KB to 64 KB+), adaptive bandwidth tuning, and network stream compression. | Harmony patch intercepting `ZDOMan.SendZDOs` and socket buffer settings. |
| **[NetworkPerformanceSystem](https://thunderstore.io/c/valheim/p/MidnightMods/NetworkPerformanceSystem/)** | *MidnightMods* | High-ping compensation engine with dynamic peer RTT health checks, smart ownership handoffs, and garbage collection throttling. | Client/server network management framework. |
| **[NetworkTweaks](https://thunderstore.io/c/valheim/p/Searica/NetworkTweaks/)** | *Searica* | Configurable data transfer rate multipliers and per-tick peer transmission distribution controls. | Code-only patch on `ZDOMan` iteration loops. |
| **[BeanheimNet](https://thunderstore.io/c/valheim/p/HelixDev/BeanheimNet/)** | *HelixDev* | Expanded Steam networking send windows, higher transmission rates, and priority packet ordering. | Steamworks transport configuration patch. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **10 KB Send Queue Uncapping**: Solved by *BetterNetworking* and *BeanheimNet*, eliminating base-loading desync.
- **Dynamic Ping Adaptation**: Addressed by *NetworkPerformanceSystem*, preventing high-ping clients from hijacking monster simulation authority.

### Open Technical White Space (Unaddressed)

1. **Delta-Only ZDO Serialization for High-Frequency Moving Objects**:
   - *Current State*: Moving boats, carts, and tamed mounts re-serialize their full ZDO dictionaries every position frame.
   - *White Space*: Lightweight vector stream protocol:
     - Differentiate static ZDO fields from high-frequency telemetry (Position, Rotation, LinearVelocity).
     - Moving entities transmit only a 28-byte kinematic packet ($\vec{p}, \vec{q}, \vec{v}$) rather than serializing all string/customData dictionaries, reducing naval bandwidth consumption by up to $80\%$.

2. **Persistent Deterministic Global UUIDs**:
   - *Current State*: `ZDOID` renumbers from 0 every world load, preventing persistent cross-session entity references.
   - *White Space*: 128-bit persistent entity GUIDs:
     - Generate a persistent UUID in `ZDO.m_customData` or byte array on entity instantiation.
     - Downstream mods (e.g. `VikingAI` companions, `VikingWards` bound pieces, `VikingHusbandry` bloodlines) query persistent entity UUIDs without risking invalid pointer corruption after world restarts.

3. **Multi-Region Zone Authority for Dedicated Servers**:
   - *Current State*: Fully peer-to-peer simulation handoffs.
   - *White Space*: Hybrid authoritative server mode:
     - Dedicated headless servers claim permanent authoritative ownership of critical boss entities, raid events, and merchant carts.
     - Prevents client-side manipulation of boss health, desync during multiplayer boss fights, and client disconnect teleports.
