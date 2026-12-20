# Valheim Vanilla Balance Benchmarks (Offline Extracted)

Auto-extracted directly from Valheim's serialized prefabs via scripts/benchmark-balance.ps1.
Use these curves to anchor new weapons (VikingWeapons), creatures (VikingFoes), wards, and skills (VikingSkills).

## 1. Player Weapons & Magic Staves (436 items)
| Prefab | Skill | Base Dmg | Max Lvl Dmg | Stamina | Dmg/Stam | Parry | Breakdown |
| :--- | :--- | ---: | ---: | ---: | ---: | ---: | :--- |
| `BattleaxeWood` | Axes | 1 | 4 | 8 | 0.12 | 2x | Sl:1 |
| `SwordWood` | Swords | 1 | 4 | 4 | 0.25 | 2x | Sl:1 |
| `AtgeirWood` | Polearms | 1 | 4 | 8 | 0.12 | 2x | Pi:1 |
| `MaceWood` | Clubs | 1 | 4 | 8 | 0.12 | 2x | Bl:1 |
| `SledgeWood` | Clubs | 1 | 4 | 8 | 0.12 | 2x | Bl:1 |
| `AxeWood` | Axes | 1 | 4 | 4 | 0.25 | 2x | Sl:1 |
| `THSwordWood` | Swords | 1 | 4 | 8 | 0.12 | 2x | Sl:1 |
| `SpearWood` | Spears | 1 | 4 | 4 | 0.25 | 2x | Pi:1 |
| `KnifeWood` | Knives | 2 | 8 | 4 | 0.5 | 4x | Sl:1 Pi:1 |
| `Greyling_attack` | Swords | 5 | 5 | 20 | 0.25 | 1.5x | Sl:5 |
| `PlayerUnarmed` | Unarmed | 5 | 5 | 4 | 1.25 | 1.5x | Bl:5 |
| `Neck_BiteAttack` | Swords | 6 | 6 | 20 | 0.3 | 1.5x | Sl:6 |
| `KnifeFlint` | Knives | 10 | 16 | 4 | 2.5 | 4x | Sl:5 Pi:5 |
| `SpearChitin` | Spears | 10 | 10 | 15 | 0.67 | 2x | Pi:10 |
| `Greydwarf_throw` | Swords | 10 | 10 | 20 | 0.5 | 1.5x | Bl:10 |
| `boar_base_attack` | Swords | 10 | 10 | 20 | 0.5 | 1.5x | Bl:10 |
| `Club` | Clubs | 12 | 30 | 6 | 2 | 2x | Bl:12 |
| `Greydwarf_attack` | Swords | 14 | 14 | 20 | 0.7 | 1.5x | Sl:14 |
| `PickaxeStone` | Pickaxes | 15 | 15 | 4 | 3.75 | 2x | Pi:15 |
| `AxeStone` | Axes | 15 | 30 | 6 | 2.5 | 2x | Sl:15 |
| `Eikthyr_charge` | Swords | 15 | 15 | 20 | 0.75 | 1.5x | Li:15 |
| `Eikthyr_stomp` | Swords | 15 | 15 | 20 | 0.75 | 1.5x | Li:15 |
| `PickaxeAntler` | Pickaxes | 18 | 18 | 6 | 3 | 2x | Pi:18 |
| `TorchMist` | Clubs | 19 | 19 | 4 | 4.75 | 2x | Bl:4 Fi:15 |
| `Torch` | Clubs | 19 | 19 | 4 | 4.75 | 2x | Bl:4 Fi:15 |
| `Fader_Jump_Right` | Swords | 20 | 20 | 20 | 1 | 1.5x | Fi:20 |
| `gjall_attack_shake` | Swords | 20 | 20 | 20 | 1 | 1.5x | Bl:20 |
| `SpearFlint` | Spears | 20 | 38 | 6 | 3.33 | 2x | Pi:20 |
| `AxeFlint` | Axes | 20 | 35 | 6 | 3.33 | 2x | Sl:20 |
| `SP_StaffLightning` | ElementalMagic | 20 | 29 | 0 | 0 | 2x | Li:20 |
| `Eikthyr_flegs_OLD` | Swords | 20 | 20 | 20 | 1 | 1.5x | Bl:20 |
| `Eikthyr_antler` | Swords | 20 | 20 | 20 | 1 | 1.5x | Pi:20 |
| `bat_melee` | Swords | 20 | 20 | 20 | 1 | 1.5x | Sl:20 |
| `Fader_Jump_Left` | Swords | 20 | 20 | 20 | 1 | 1.5x | Fi:20 |
| `StaffLightning` | ElementalMagic | 20 | 29 | 0 | 0 | 2x | Li:20 |
| `Fenring_attack_IceNova` | Swords | 20 | 20 | 15 | 1.33 | 1.5x | Fr:20 |
| `Bow` | Bows | 22 | 31 | 0 | 0 | 1.5x | Pi:22 |
| `KnifeCopper` | Knives | 24 | 30 | 6 | 4 | 4x | Sl:12 Pi:12 |
| `StaffClusterbomb` | ElementalMagic | 24 | 42 | 0 | 0 | 2x | Bl:12 Fi:12 |
| `KnifeVoid` | Knives | 24 | 30 | 6 | 4 | 4x | Sl:12 Pi:12 |
| `PickaxeBronze` | Pickaxes | 25 | 40 | 8 | 3.12 | 2x | Pi:25 |
| `SledgeStagbreaker` | Clubs | 25 | 43 | 12 | 2.08 | 2x | Bl:20 Pi:5 |
| `bjorn_swipe_l` | Swords | 25 | 25 | 20 | 1.25 | 1.5x | Sl:25 |
| `FistBjornClaw` | Unarmed | 25 | 37 | 6 | 4.17 | 6x | Sl:25 |
| `bjorn_swipe_combo` | Swords | 25 | 25 | 20 | 1.25 | 1.5x | Sl:25 |
| `bjorn_swipe_r` | Swords | 25 | 25 | 20 | 1.25 | 1.5x | Sl:25 |
| `Ghost_attack` | Swords | 25 | 25 | 20 | 1.25 | 1.5x | Sl:25 |
| `Greydwarf_elite_attack` | Swords | 30 | 30 | 20 | 1.5 | 1.5x | Sl:30 |
| `StaffIceShards` | ElementalMagic | 30 | 36 | 0 | 0 | 2x | Fr:30 |
| `Greydwarf_shaman_attack` | Swords | 30 | 30 | 20 | 1.5 | 1.5x | Po:30 |
| `AxeEarly` | Axes | 30 | 45 | 6 | 5 | 2x | Sl:30 |
| `BowFineWood` | Bows | 32 | 41 | 0 | 0 | 1.5x | Pi:32 |
| `PickaxeIron` | Pickaxes | 33 | 48 | 10 | 3.3 | 2x | Pi:33 |
| `gd_king_shoot` | Swords | 35 | 35 | 20 | 1.75 | 1.5x | Pi:35 |
| `SpearBronze` | Spears | 35 | 53 | 8 | 4.38 | 2x | Pi:35 |
| `MaceBronze` | Clubs | 35 | 53 | 8 | 4.38 | 2x | Bl:35 |
| `SwordBronze` | Swords | 35 | 53 | 8 | 4.38 | 2x | Sl:35 |
| `AxeBronze` | Axes | 40 | 55 | 8 | 5 | 2x | Sl:40 |
| `fallenvalkyrie_screech` | Swords | 40 | 40 | 20 | 2 | 1.5x | Sl:20 Pi:20 |
| `KnifeChitin` | Knives | 40 | 46 | 8 | 5 | 4x | Sl:20 Pi:20 |
| `Fader_Jump` | Swords | 40 | 40 | 20 | 2 | 1.5x | Fi:20 Sp:20 |
| `FW_StaffLightning` | ElementalMagic | 40 | 49 | 0 | 0 | 2x | Bl:20 Li:20 |
| `SP_AxeBronze` | Axes | 40 | 55 | 8 | 5 | 2x | Sl:40 |
| `StaffGreenRoots` | ElementalMagic | 40 | 160 | 0 | 0 | 2x | Bl:20 Po:20 |
| `fallenvalkyrie_taunt` | Swords | 40 | 40 | 20 | 2 | 1.5x | Sl:20 Pi:20 |
| `BowHuntsman` | Bows | 42 | 51 | 0 | 0 | 1.5x | Pi:42 |
| `BonemawSerpent_taunt` | Swords | 45 | 45 | 20 | 2.25 | 1.5x | Sl:40 Po:5 |
| `Serpent_taunt` | Swords | 45 | 45 | 20 | 2.25 | 1.5x | Sl:40 Po:5 |
| `AtgeirBronze` | Polearms | 45 | 63 | 12 | 3.75 | 2x | Pi:45 |
| `PickaxeBlackMetal` | Pickaxes | 49 | 64 | 14 | 3.5 | 2x | Pi:49 |
| `stonegolem_attack_sonicboom_NOTUSED` | Swords | 50 | 50 | 20 | 2.5 | 1.5x | Bl:50 |
| `spiritbjorn_swipe_r` | Swords | 50 | 50 | 20 | 2.5 | 1.5x | Sl:50 |
| `tick_attack` | Swords | 50 | 50 | 20 | 2.5 | 1.5x | Bl:50 |
| `Morgen_roll_left` | Swords | 50 | 50 | 20 | 2.5 | 1.5x | Bl:50 |
| `bjorn_claws` | Swords | 50 | 50 | 20 | 2.5 | 1.5x | Sl:50 |
| `gd_king_punch` | Swords | 50 | 50 | 20 | 2.5 | 1.5x | Bl:50 |
| `imp_fireball_attack` | Swords | 50 | 50 | 20 | 2.5 | 1.5x | Bl:10 Fi:40 |
| `spiritbjorn_swipe_combo` | Swords | 50 | 50 | 20 | 2.5 | 1.5x | Sl:50 |
| `Morgen_roll_right` | Swords | 50 | 50 | 20 | 2.5 | 1.5x | Bl:50 |
| `tick_attack_attach` | Swords | 50 | 50 | 20 | 2.5 | 1.5x | Pi:50 |
| `spiritbjorn_swipe_l` | Swords | 50 | 50 | 20 | 2.5 | 1.5x | Sl:50 |
| `Fenring_attack_flames` | Swords | 50 | 50 | 20 | 2.5 | 1.5x | Fi:50 |
| `troll_throw` | Swords | 50 | 50 | 20 | 2.5 | 1.5x | Bl:50 |
| `bjorn_slam` | Swords | 50 | 50 | 20 | 2.5 | 1.5x | Bl:50 |
| `BowDraugrFang` | Bows | 52 | 76 | 0 | 0 | 1.5x | Pi:47 Po:5 |
| `SP_BowDraugrFang` | Bows | 52 | 76 | 0 | 0 | 1.5x | Pi:47 Po:5 |
| `tentaroot_attack` | Swords | 55 | 55 | 20 | 2.75 | 1.5x | Bl:55 |
| `SpearElderbark` | Spears | 55 | 73 | 10 | 5.5 | 2x | Pi:55 |
| `SwordIron` | Swords | 55 | 73 | 10 | 5.5 | 2x | Sl:55 |
| `bjorn_bite` | Swords | 55 | 55 | 20 | 2.75 | 1.5x | Pi:55 |
| `SledgeIron` | Clubs | 55 | 73 | 20 | 2.75 | 2x | Bl:55 |
| `tendril_attack` | Swords | 55 | 55 | 20 | 2.75 | 1.5x | Bl:55 |
| `MaceIron` | Clubs | 55 | 73 | 10 | 5.5 | 2x | Bl:55 |
| `troll_summoned_log_swing_h` | Swords | 60 | 60 | 30 | 2 | 1.5x | Bl:60 |
| `gd_king_stomp` | Swords | 60 | 60 | 20 | 3 | 1.5x | Bl:60 |
| `troll_log_swing_h` | Swords | 60 | 60 | 30 | 2 | 1.5x | Bl:60 |
| `babyseeker_attack` | Swords | 60 | 60 | 20 | 3 | 1.5x | Pi:60 |
| `wraith_melee` | Swords | 60 | 60 | 20 | 3 | 1.5x | Sl:60 |
| `unbjorn_swipe_combo` | Swords | 60 | 60 | 20 | 3 | 1.5x | Sl:60 |
| `AxeIron` | Axes | 60 | 75 | 10 | 6 | 2x | Sl:60 |
| `Abomination_attack1` | Unarmed | 60 | 60 | 20 | 3 | 1.5x | Bl:60 |
| `FistFenrirClaw` | Unarmed | 60 | 72 | 10 | 6 | 6x | Sl:60 |
| `ElakingMole_AttackSandcloud` | Swords | 60 | 60 | 20 | 3 | 1.5x | Bl:60 |
| `troll_summoned_punch` | Swords | 60 | 60 | 20 | 3 | 1.5x | Bl:60 |
| `troll_punch` | Swords | 60 | 60 | 20 | 3 | 1.5x | Bl:60 |
| `GoblinKing_Beam` | Swords | 60 | 60 | 20 | 3 | 1.5x | Fi:40 Li:20 |
| `SP_KnifeSilver` | Knives | 62 | 68 | 10 | 6.2 | 4x | Sl:25 Pi:25 Sp:12 |
| `KnifeSilver` | Knives | 62 | 68 | 10 | 6.2 | 4x | Sl:25 Pi:25 Sp:12 |
| `AtgeirIron` | Polearms | 65 | 83 | 14 | 4.64 | 2x | Pi:65 |
| `KnifeBlackMetal` | Knives | 68 | 74 | 12 | 5.67 | 4x | Sl:34 Pi:34 |
| `Ulv_attack2_slash` | Swords | 70 | 70 | 20 | 3.5 | 1.5x | Sl:70 |
| `Wolf_Attack1` | Swords | 70 | 70 | 20 | 3.5 | 1.5x | Sl:70 |
| `troll_summoned_groundslam` | Swords | 70 | 70 | 20 | 3.5 | 1.5x | Bl:70 |
| `Battleaxe` | Axes | 70 | 88 | 16 | 4.38 | 2x | Sl:70 |
| `Wolf_Attack2` | Swords | 70 | 70 | 20 | 3.5 | 1.5x | Sl:70 |
| `Wolf_Attack3` | Swords | 70 | 70 | 20 | 3.5 | 1.5x | Sl:70 |
| `Dverger_meleeAshlands` | Swords | 70 | 70 | 15 | 4.67 | 1.5x | Bl:70 |
| `troll_summoned_log_swing_v` | Swords | 70 | 70 | 30 | 2.33 | 1.5x | Bl:70 |
| `troll_groundslam` | Swords | 70 | 70 | 20 | 3.5 | 1.5x | Bl:70 |
| `Serpent_attack` | Swords | 70 | 70 | 20 | 3.5 | 1.5x | Sl:70 |
| `writhan_bite` | Swords | 70 | 70 | 20 | 3.5 | 1.5x | Pi:40 Po:30 |
| `Dverger_melee` | Swords | 70 | 70 | 15 | 4.67 | 1.5x | Bl:70 |
| `troll_log_swing_v` | Swords | 70 | 70 | 30 | 2.33 | 1.5x | Bl:70 |
| `FW_BowDraugrFang` | Bows | 75 | 99 | 0 | 0 | 1.5x | Pi:70 Po:5 |
| `Fenring_attack_fireclaw` | Swords | 75 | 75 | 20 | 3.75 | 1.5x | Sl:35 Fi:40 |
| `Fenring_attack_fireclaw_double` | Swords | 75 | 75 | 20 | 3.75 | 1.5x | Sl:35 Fi:40 |
| `SpearWolfFang` | Spears | 75 | 93 | 12 | 6.25 | 2x | Pi:75 |
| `BowSpineSnap` | Bows | 77 | 104 | 0 | 0 | 1.5x | Pi:72 Sp:5 |
| `Abomination_attack3` | Unarmed | 80 | 80 | 20 | 4 | 1.5x | Bl:80 |
| `aspect_SeekerQueen_Spit` | Swords | 80 | 80 | 20 | 4 | 1.5x | Bl:40 Po:40 |
| `Abomination_attack2` | Unarmed | 80 | 80 | 20 | 4 | 1.5x | Bl:80 |
| `SeekerBrute_Taunt` | Swords | 80 | 92 | 30 | 2.67 | 1.5x | Sl:80 |
| `GoblinBrute_Taunt` | Swords | 80 | 92 | 30 | 2.67 | 1.5x | Sl:80 |
| `Greydwarf_throw_frozen` | Swords | 80 | 80 | 20 | 4 | 1.5x | Bl:60 Fr:20 |
| `SeekerQueen_Spit` | Swords | 80 | 80 | 20 | 4 | 1.5x | Bl:40 Po:40 |
| `aspect_GoblinKing_Beam` | Swords | 80 | 80 | 20 | 4 | 1.5x | Fi:40 Li:40 |
| `BogWitchKvastur_attack` | Swords | 80 | 80 | 20 | 4 | 1.5x | Bl:80 |
| `SeekerQueen_Teleport` | Swords | 80 | 92 | 30 | 2.67 | 1.5x | Sl:80 |
| `aspect_gd_king_shoot` | Swords | 80 | 80 | 20 | 4 | 1.5x | Pi:80 |
| `Ulv_attack1_bite` | Swords | 80 | 80 | 20 | 4 | 1.5x | Sl:80 |
| `FistBjornUndeadClaw` | Unarmed | 80 | 92 | 12 | 6.67 | 6x | Sl:20 Pi:60 |
| `BonemawSerpent_spit` | Swords | 80 | 80 | 20 | 4 | 1.5x | Bl:40 Fi:20 Po:20 |
| `SeekerQueen_Call` | Swords | 80 | 92 | 30 | 2.67 | 1.5x | Sl:80 |
| `fallenvalkyrie_wingspin` | Swords | 80 | 80 | 20 | 4 | 1.5x | Pi:80 |
| `BowAshlandsBlood` | Bows | 82 | 109 | 0 | 0 | 1.5x | Pi:82 |
| `BowAshlands` | Bows | 82 | 109 | 0 | 0 | 1.5x | Pi:82 |
| `GoblinClub` | Swords | 85 | 85 | 15 | 5.67 | 1.5x | Bl:85 |
| `GoblinSword` | Swords | 85 | 97 | 30 | 2.83 | 1.5x | Sl:85 |
| `SwordIronFire` | Swords | 85 | 118 | 14 | 6.07 | 2x | Sl:55 Fi:30 |
| `GoblinSpear` | Swords | 85 | 85 | 20 | 4.25 | 1.5x | Pi:85 |
| `Fenring_attack_claw` | Swords | 85 | 85 | 20 | 4.25 | 1.5x | Sl:85 |
| `Deathsquito_sting` | Swords | 90 | 90 | 20 | 4.5 | 1.5x | Pi:90 |
| `Leech_BiteAttack` | Swords | 90 | 90 | 20 | 4.5 | 1.5x | Pi:20 Po:70 |
| `GoblinTorch` | Swords | 90 | 90 | 15 | 6 | 1.5x | Bl:45 Fi:45 |
| `seeker_pincers` | Swords | 90 | 90 | 20 | 4.5 | 1.5x | Pi:90 |
| `SP_KnifeSkollAndHati` | Knives | 90 | 96 | 14 | 6.43 | 4x | Sl:45 Pi:45 |
| `FW_KnifeSkollAndHati` | Knives | 90 | 96 | 14 | 6.43 | 4x | Sl:45 Pi:45 |
| `hatchling_spit_cold` | Swords | 90 | 90 | 20 | 4.5 | 1.5x | Fr:90 |
| `KnifeSkollAndHati` | Knives | 90 | 96 | 14 | 6.43 | 4x | Sl:45 Pi:45 |
| `spiritbjorn_claws` | Swords | 90 | 90 | 20 | 4.5 | 1.5x | Sl:90 |
| `blob_attack_aoe` | Swords | 90 | 90 | 20 | 4.5 | 1.5x | Po:90 |
| `BowAshlandsRoot` | Bows | 92 | 119 | 0 | 0 | 1.5x | Pi:82 Po:10 |
| `BowAshlandsStorm` | Bows | 92 | 119 | 0 | 0 | 1.5x | Pi:82 Li:10 |
| `SP_SwordBlackmetal` | Swords | 95 | 113 | 14 | 6.79 | 2x | Sl:95 |
| `blobtar_attack` | Swords | 95 | 95 | 20 | 4.75 | 1.5x | Bl:45 Po:50 |
| `SwordBlackmetal` | Swords | 95 | 113 | 14 | 6.79 | 2x | Sl:95 |
| `MaceNeedle` | Clubs | 95 | 113 | 14 | 6.79 | 2x | Bl:50 Pi:45 |
| `MaceSilver` | Clubs | 95 | 113 | 12 | 7.92 | 2x | Bl:35 Fr:40 Sp:20 |
| `FW_SwordBlackmetal` | Swords | 95 | 113 | 14 | 6.79 | 2x | Sl:95 |
| `Fenring_attack_jump` | Swords | 95 | 95 | 20 | 4.75 | 1.5x | Sl:95 |
| `Greydwarf_attack_frozen` | Swords | 96 | 96 | 20 | 4.8 | 1.5x | Sl:60 Bl:20 Fr:16 |
| `aspect_SeekerQueen_Rush` | Swords | 100 | 100 | 20 | 5 | 1.5x | Sl:100 |
| `aspect_Fader_Flamebreath` | Swords | 100 | 100 | 20 | 5 | 1.5x | Fi:50 Sp:50 |
| `BonemawSerpent_ram` | Swords | 100 | 100 | 20 | 5 | 1.5x | Bl:100 |
| `seeker_groundslam` | Swords | 100 | 100 | 20 | 5 | 1.5x | Bl:100 |
| `SeekerQueen_Rush` | Swords | 100 | 100 | 20 | 5 | 1.5x | Sl:100 |
| `spiritbjorn_slam` | Swords | 100 | 100 | 20 | 5 | 1.5x | Bl:100 |
| `spiritbjorn_bite` | Swords | 100 | 100 | 20 | 5 | 1.5x | Pi:100 |
| `Fenring_attack_frost` | Swords | 100 | 100 | 20 | 5 | 1.5x | Fr:100 |
| `DvergerStaffFire_clusterbomb` | Swords | 100 | 100 | 15 | 6.67 | 1.5x | Fi:100 |
| `seeker_groundslam_flying` | Swords | 100 | 100 | 20 | 5 | 1.5x | Bl:100 |
| `AxeBlackMetal` | Axes | 100 | 115 | 14 | 7.14 | 2x | Sl:100 |
| `aspect_Fader_Fissure` | Swords | 100 | 100 | 20 | 5 | 1.5x | Pi:100 |
| `spiritboar_base_attack` | Swords | 100 | 100 | 20 | 5 | 1.5x | Bl:100 |
| `DvergerStaffNova` | Swords | 100 | 100 | 15 | 6.67 | 1.5x | Fr:100 |
| `GoblinShaman_attack_poke` | Swords | 100 | 100 | 15 | 6.67 | 1.5x | Bl:100 |
| `BonemawSerpent_breath` | Swords | 100 | 100 | 20 | 5 | 1.5x | Po:100 |
| `SeekerBrute_bite` | Swords | 100 | 100 | 20 | 5 | 1.5x | Sl:100 |
| `Fenring_attack_iceclaw` | Swords | 100 | 100 | 20 | 5 | 1.5x | Sl:40 Fr:60 |
| `blob_frost_attack_aoe` | Swords | 100 | 100 | 20 | 5 | 1.5x | Fr:100 |
| `troll_summoned_throw` | Swords | 100 | 100 | 20 | 5 | 1.5x | Bl:80 Fi:20 |
| `fallenvalkyrie_poisonbreath` | Swords | 100 | 100 | 20 | 5 | 1.5x | Po:100 |
| `SeekerBrute_ram` | Swords | 100 | 100 | 20 | 5 | 1.5x | Bl:100 |
| `SwordSilver` | Swords | 105 | 138 | 12 | 8.75 | 2x | Sl:75 Sp:30 |
| `AtgeirBlackmetal` | Polearms | 105 | 123 | 18 | 5.83 | 2x | Pi:105 |
| `Elaking_AttackJump` | Swords | 105 | 105 | 20 | 5.25 | 1.5x | Sl:30 Bl:75 |
| `stonegolem_attack2_left_groundslam` | Swords | 110 | 110 | 20 | 5.5 | 1.5x | Bl:110 |
| `BattleaxeBlackmetal` | Axes | 110 | 128 | 20 | 5.5 | 2x | Sl:110 |
| `stonegolem_attack1_spike` | Swords | 110 | 110 | 20 | 5.5 | 1.5x | Pi:110 |
| `staff_greenroots_tentaroot_attack` | Swords | 110 | 110 | 20 | 5.5 | 1.5x | Bl:70 Po:40 |
| `stonegolem_attack3_spikesweep` | Swords | 110 | 110 | 20 | 5.5 | 1.5x | Bl:110 |
| `dragon_claw_left` | Swords | 110 | 110 | 20 | 5.5 | 1.5x | Sl:110 |
| `volture_talons` | Swords | 110 | 110 | 20 | 5.5 | 1.5x | Sl:110 |
| `stonegolem_attack_doublesmash` | Swords | 110 | 110 | 20 | 5.5 | 1.5x | Bl:110 |
| `dragon_claw_right` | Swords | 110 | 110 | 20 | 5.5 | 1.5x | Sl:110 |
| `DvergerArbalest_shoot` | Crossbows | 110 | 119 | 0 | 0 | 1.5x | Pi:110 |
| `BowGold` | Bows | 110 | 170 | 0 | 0 | 1.5x | Pi:100 Sp:10 |
| `FistGold` | Unarmed | 114 | 138 | 14 | 8.14 | 6x | Bl:114 |
| `blobelite_attack_aoe` | Swords | 115 | 115 | 20 | 5.75 | 1.5x | Po:115 |
| `SpearCarapace` | Spears | 115 | 133 | 16 | 7.19 | 2x | Pi:115 |
| `SwordMistwalker` | Swords | 115 | 148 | 16 | 7.19 | 2x | Sl:75 Fr:40 |
| `Fader_Flamebreath` | Swords | 120 | 120 | 20 | 6 | 1.5x | Fi:60 Sp:60 |
| `seeker_claw_right` | Swords | 120 | 120 | 20 | 6 | 1.5x | Pi:120 |
| `Fader_Fissure` | Swords | 120 | 120 | 20 | 6 | 1.5x | Pi:120 |
| `SeekerBrute_groundslam` | Swords | 120 | 120 | 20 | 6 | 1.5x | Bl:120 |
| `seeker_claw_left` | Swords | 120 | 120 | 20 | 6 | 1.5x | Pi:120 |
| `BattleaxeCrystal` | Axes | 120 | 138 | 18 | 6.67 | 2x | Sl:90 Sp:30 |
| `AxeJotunBane` | Axes | 120 | 135 | 16 | 7.5 | 2x | Sl:80 Po:40 |
| `Asksvin_Headbutt` | Swords | 120 | 120 | 20 | 6 | 1.5x | Bl:120 |
| `Fader_WallOfFire` | Swords | 120 | 120 | 20 | 6 | 1.5x | Pi:120 |
| `aspect_Fader_WallOfFire` | Swords | 120 | 120 | 20 | 6 | 1.5x | Pi:120 |
| `GoblinShaman_attack_fireball` | Swords | 120 | 120 | 20 | 6 | 1.5x | Bl:20 Fi:100 |
| `SP_BattleaxeCrystal` | Axes | 120 | 138 | 18 | 6.67 | 2x | Sl:90 Sp:30 |
| `GoblinShaman_attack_fireball_hildir` | Swords | 120 | 120 | 20 | 6 | 1.5x | Bl:20 Fi:100 |
| `Fader_Fissure_Intense` | Swords | 120 | 120 | 20 | 6 | 1.5x | Pi:120 |
| `Fader_Taunt` | Swords | 120 | 120 | 20 | 6 | 1.5x | Pi:120 |
| `dragon_bite` | Swords | 120 | 120 | 20 | 6 | 1.5x | Pi:120 |
| `FW_AxeBronze` | Axes | 120 | 135 | 8 | 15 | 2x | Sl:75 Pi:45 |
| `unbjorn_swipe_r` | Swords | 120 | 120 | 20 | 6 | 1.5x | Sl:120 |
| `unbjorn_swipe_l` | Swords | 120 | 120 | 20 | 6 | 1.5x | Sl:120 |
| `lox_stomp` | Swords | 120 | 120 | 20 | 6 | 1.5x | Bl:120 |
| `AtgeirHimminAfl` | Polearms | 125 | 143 | 20 | 6.25 | 2x | Pi:85 Li:40 |
| `JotunWitch_attack_lightningbolt` | Swords | 125 | 125 | 20 | 6.25 | 1.5x | Li:110 Sp:15 |
| `lox_bite` | Swords | 130 | 130 | 20 | 6.5 | 1.5x | Sl:130 |
| `Fenring_attack_iceclaw_double` | Swords | 130 | 130 | 20 | 6.5 | 1.5x | Sl:60 Fr:70 |
| `BattleaxeSkullSplittur` | Axes | 130 | 148 | 22 | 5.91 | 2x | Sl:130 |
| `SeekerQueen_Slap` | Swords | 130 | 130 | 20 | 6.5 | 1.5x | Sl:130 |
| `unbjorn_claws` | Swords | 130 | 130 | 20 | 6.5 | 1.5x | Sl:130 |
| `GoblinKing_Nova` | Swords | 130 | 130 | 20 | 6.5 | 1.5x | Fi:65 Li:65 |
| `GoblinBruteBros_RageAttack` | Swords | 130 | 142 | 30 | 4.33 | 1.5x | Bl:130 |
| `DvergerStaffFire_fireball` | Swords | 130 | 130 | 15 | 8.67 | 1.5x | Fi:130 |
| `aspect_SeekerQueen_Slap` | Swords | 130 | 130 | 20 | 6.5 | 1.5x | Sl:130 |
| `bonemass_attack_aoe` | Swords | 130 | 130 | 20 | 6.5 | 1.5x | Po:130 |
| `GoblinBrute_RageAttack` | Swords | 130 | 142 | 30 | 4.33 | 1.5x | Bl:130 |
| `GoblinBrute_Attack` | Swords | 130 | 130 | 30 | 4.33 | 1.5x | Bl:130 |
| `blobmork_attack_aoe` | Swords | 130 | 130 | 20 | 6.5 | 1.5x | Bl:20 Po:110 |
| `FW_KnifeSilver` | Knives | 130 | 136 | 10 | 13 | 4x | Sl:65 Pi:65 |
| `gjall_attack_spit` | Swords | 130 | 130 | 20 | 6.5 | 1.5x | Bl:50 Fi:80 |
| `bonemass_attack_punch` | Swords | 130 | 130 | 20 | 6.5 | 1.5x | Bl:80 Po:50 |
| `SwordNiedhogg` | Swords | 135 | 153 | 16 | 8.44 | 2x | Sl:135 |
| `SwordNiedhoggBlood` | Swords | 135 | 153 | 16 | 8.44 | 2x | Sl:135 |
| `MaceEldner` | Clubs | 135 | 153 | 16 | 8.44 | 2x | Bl:135 |
| `MaceEldnerBlood` | Clubs | 135 | 153 | 16 | 8.44 | 2x | Bl:135 |
| `SpearSplitner` | Spears | 135 | 153 | 16 | 8.44 | 2x | Pi:135 |
| `SpearSplitner_Blood` | Spears | 135 | 153 | 16 | 8.44 | 2x | Pi:135 |
| `AxeBerzerkrBlood` | Axes | 140 | 155 | 16 | 8.75 | 2x | Sl:140 |
| `Fader_Spin` | Swords | 140 | 140 | 20 | 7 | 1.5x | Pi:140 |
| `SpiritWolf_Attack2` | Swords | 140 | 140 | 20 | 7 | 1.5x | Sl:140 |
| `BonemawSerpent_bite` | Swords | 140 | 140 | 20 | 7 | 1.5x | Sl:140 |
| `Dverger_meleeDeepNorth` | Swords | 140 | 140 | 15 | 9.33 | 1.5x | Bl:140 |
| `AxeBerzerkr` | Axes | 140 | 155 | 16 | 8.75 | 2x | Sl:140 |
| `Elaking_AttackClaw` | Swords | 140 | 140 | 20 | 7 | 1.5x | Sl:100 Bl:40 |
| `aspect_Fader_Spin` | Swords | 140 | 140 | 20 | 7 | 1.5x | Pi:140 |
| `SpiritWolf_Attack1` | Swords | 140 | 140 | 20 | 7 | 1.5x | Sl:140 |
| `SpiritWolf_Attack3` | Swords | 140 | 140 | 20 | 7 | 1.5x | Sl:140 |
| `JotunWarrior1HAxe_attack_dodge` | Swords | 140 | 140 | 20 | 7 | 1.5x | Sl:140 |
| `MaceEldnerLightning` | Clubs | 145 | 163 | 16 | 9.06 | 2x | Bl:135 Li:10 |
| `SpearSplitner_Lightning` | Spears | 145 | 163 | 16 | 9.06 | 2x | Pi:135 Li:10 |
| `moose_horns_sweep` | Swords | 145 | 145 | 20 | 7.25 | 1.5x | Sl:145 |
| `SledgeDemolisher` | Clubs | 145 | 163 | 28 | 5.18 | 2x | Bl:145 |
| `SwordNiedhoggNature` | Swords | 145 | 163 | 16 | 9.06 | 2x | Sl:135 Po:10 |
| `SwordNiedhoggLightning` | Swords | 145 | 163 | 16 | 9.06 | 2x | Sl:135 Li:10 |
| `SpearSplitner_Nature` | Spears | 145 | 163 | 16 | 9.06 | 2x | Pi:135 Po:10 |
| `spiritmoose_horns_sweep` | Swords | 145 | 145 | 20 | 7.25 | 1.5x | Sl:145 |
| `MaceEldnerNature` | Clubs | 145 | 163 | 16 | 9.06 | 2x | Bl:135 Po:10 |
| `Asksvin_Bite` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Sl:75 Bl:75 |
| `aspect_SeekerQueen_PierceAOE` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Pi:150 |
| `SeekerQueen_PierceAOE` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Pi:150 |
| `THSwordKrom` | Swords | 150 | 168 | 20 | 7.5 | 2x | Sl:150 |
| `JotunWarrior1HAxe_attack_cleave` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Sl:150 |
| `JotunWarrior1HAxe_attack_dodger` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Sl:150 |
| `JotunWarrior2HAxe_attack_dodge` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Sl:150 |
| `aspect_dragon_bite` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Pi:150 |
| `JotunWitch_attack_dodge` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Sl:150 |
| `JotunWitch_attack_dodge2` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Sl:150 |
| `Asksvin_Pounce` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Bl:150 |
| `JotunWarrior1HAxe_attack_slashdw` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Sl:150 |
| `JotunWitch_attack_dodge_down` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Sl:150 |
| `GoblinBruteBros_Attack` | Swords | 150 | 150 | 30 | 5 | 1.5x | Bl:150 |
| `FrozenKing_DoubleSweep` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Bl:150 |
| `FrozenKing_Punch_AOE` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Bl:150 |
| `spiritmoose_hooves` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Bl:150 |
| `aspect_dragon_spit_shotgun` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Pi:50 Fr:100 |
| `AxeBerzerkrLightning` | Axes | 150 | 165 | 16 | 9.38 | 2x | Sl:140 Li:10 |
| `KnifeGold` | Knives | 150 | 180 | 14 | 10.71 | 4x | Sl:75 Pi:75 |
| `aspect_Eikthyr_stomp` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Li:150 |
| `aspect_gd_king_stomp` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Bl:150 |
| `trollsnow_throw` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Bl:150 |
| `JotunWitch_attack_dodge_up` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Sl:150 |
| `GoblinSpearDeepNorth` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Pi:150 |
| `moose_hooves` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Bl:150 |
| `frysling_snowball_attack` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Bl:50 Fr:100 |
| `JotunWitch_attack_magicblast` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Bl:30 Li:120 |
| `unbjorn_slam` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Bl:150 |
| `AxeBerzerkrNature` | Axes | 150 | 165 | 16 | 9.38 | 2x | Sl:140 Po:10 |
| `unbjorn_bite` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Sl:20 Pi:130 |
| `dragon_coldbreath_OLD` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Fr:150 |
| `JotunWarrior2HSword_attack_dodge` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Sl:150 |
| `Mistile_kamikaze` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Bl:150 |
| `aspect_Eikthyr_charge` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Li:150 |
| `aspect_Eikthyr_antler` | Swords | 150 | 150 | 20 | 7.5 | 1.5x | Pi:150 |
| `SwordDyrnwyn` | Swords | 155 | 173 | 16 | 9.69 | 2x | Sl:145 Fi:10 |
| `Morgen_bite` | Swords | 160 | 160 | 20 | 8 | 1.5x | Pi:160 |
| `fallenvalkyrie_claws` | Swords | 160 | 160 | 20 | 8 | 1.5x | Sl:105 Pi:55 |
| `aspect_dragon_claw_right` | Swords | 160 | 160 | 20 | 8 | 1.5x | Sl:160 |
| `JotunWarrior2HAxe_attack_charge` | Swords | 160 | 160 | 20 | 8 | 1.5x | Bl:160 |
| `Morgen_bodyslam` | Swords | 160 | 160 | 20 | 8 | 1.5x | Bl:160 |
| `FrozenKing_ChainSlam_L` | Swords | 160 | 160 | 20 | 8 | 1.5x | Bl:160 |
| `JotunWarrior2HAxe_attack_slash` | Swords | 160 | 160 | 20 | 8 | 1.5x | Sl:160 |
| `FW_BattleaxeCrystal` | Axes | 160 | 178 | 18 | 8.89 | 2x | Sl:130 Sp:30 |
| `Morgen_swipe_2` | Swords | 160 | 160 | 20 | 8 | 1.5x | Pi:160 |
| `Morgen_swipe_5` | Swords | 160 | 160 | 20 | 8 | 1.5x | Pi:160 |
| `JotunWarrior_attack_charge` | Swords | 160 | 160 | 20 | 8 | 1.5x | Sl:160 |
| `aspect_dragon_claw_left` | Swords | 160 | 160 | 20 | 8 | 1.5x | Sl:160 |
| `JotunWarrior2HSword_attack_slash` | Swords | 160 | 160 | 20 | 8 | 1.5x | Sl:160 |
| `GoblinSwordDeepNorth` | Swords | 160 | 172 | 30 | 5.33 | 1.5x | Sl:160 |
| `Morgen_swipe_6` | Swords | 160 | 160 | 20 | 8 | 1.5x | Pi:160 |
| `FrozenKing_ChainSlam_L_double` | Swords | 160 | 160 | 20 | 8 | 1.5x | Bl:160 |
| `Morgen_swipe_1` | Swords | 160 | 160 | 20 | 8 | 1.5x | Pi:160 |
| `Morgen_swipe_4` | Swords | 160 | 160 | 20 | 8 | 1.5x | Pi:160 |
| `moose_horns` | Swords | 160 | 160 | 20 | 8 | 1.5x | Sl:160 |
| `JotunWarrior2HSword_attack_charge` | Swords | 160 | 160 | 20 | 8 | 1.5x | Bl:160 |
| `spiritmoose_horns` | Swords | 160 | 160 | 20 | 8 | 1.5x | Sl:160 |
| `Morgen_swipe_3` | Swords | 160 | 160 | 20 | 8 | 1.5x | Pi:160 |
| `FrozenKing_ChainSlam_R_double` | Swords | 160 | 160 | 20 | 8 | 1.5x | Bl:160 |
| `FrozenKing_ChainSlam_R` | Swords | 160 | 160 | 20 | 8 | 1.5x | Bl:160 |
| `JotunWarrior_attack_dodge` | Swords | 160 | 160 | 20 | 8 | 1.5x | Sl:160 |
| `GoblinClubDeepNorth` | Swords | 160 | 160 | 15 | 10.67 | 1.5x | Bl:160 |
| `Elaking_AttackLantern` | Swords | 165 | 165 | 15 | 11 | 1.5x | Sl:65 Bl:65 Fi:35 |
| `aspect_GoblinKing_Nova` | Swords | 165 | 165 | 20 | 8.25 | 1.5x | Fi:75 Li:90 |
| `BowGold_BloodLightning` | Bows | 165 | 219 | 0 | 0 | 1.5x | Pi:110 Li:45 Sp:10 |
| `FistGold_BloodLightning` | Unarmed | 167 | 206 | 14 | 11.93 | 6x | Bl:122 Li:45 |
| `THSwordSlayer` | Swords | 170 | 188 | 20 | 8.5 | 2x | Sl:170 |
| `FrozenKing_ChainWhirl` | Swords | 170 | 170 | 20 | 8.5 | 1.5x | Bl:150 Fr:20 |
| `aspect_Fader_Claw_Right` | Swords | 170 | 170 | 20 | 8.5 | 1.5x | Pi:170 |
| `GoblinTorchDeepNorth` | Swords | 170 | 170 | 15 | 11.33 | 1.5x | Bl:85 Fi:85 |
| `SwordGold` | Swords | 170 | 200 | 16 | 10.62 | 2x | Sl:170 |
| `MaceGold` | Clubs | 170 | 200 | 16 | 10.62 | 2x | Bl:170 |
| `JotunWarrior1HAxe_attack_slash` | Swords | 170 | 170 | 20 | 8.5 | 1.5x | Sl:170 |
| `THSwordSlayerBlood` | Swords | 170 | 188 | 20 | 8.5 | 2x | Sl:170 |
| `JotunWarrior_attack_slash` | Swords | 170 | 170 | 20 | 8.5 | 1.5x | Sl:170 |
| `JotunWarrior2HSword_attack_cleave` | Swords | 170 | 170 | 20 | 8.5 | 1.5x | Sl:170 |
| `JotunWarrior2HAxe_attack_cleave` | Swords | 170 | 170 | 20 | 8.5 | 1.5x | Sl:170 |
| `JotunWarrior_attack_cleave` | Swords | 170 | 170 | 20 | 8.5 | 1.5x | Sl:170 |
| `aspect_bonemass_attack_punch` | Swords | 170 | 170 | 20 | 8.5 | 1.5x | Bl:100 Po:70 |
| `aspect_Fader_Claw_Left` | Swords | 170 | 170 | 20 | 8.5 | 1.5x | Pi:170 |
| `SpearGold` | Spears | 170 | 200 | 16 | 10.62 | 2x | Pi:170 |
| `AxeGold` | Axes | 176 | 206 | 16 | 11 | 2x | Sl:176 |
| `BowGold_FrostFire` | Bows | 178 | 235 | 0 | 0 | 1.5x | Pi:68 Fi:12 Fr:88 Sp:10 |
| `JotunWarrior_attack_sword` | Swords | 180 | 180 | 20 | 9 | 1.5x | Sl:180 |
| `FrozenKing_ChainSweep_L` | Swords | 180 | 180 | 20 | 9 | 1.5x | Pi:180 |
| `aspect_dragon_coldbreath` | Swords | 180 | 180 | 20 | 9 | 1.5x | Fr:180 |
| `Greydwarf_shaman_attack_frozen` | Swords | 180 | 180 | 20 | 9 | 1.5x | Po:180 |
| `aspect_Fader_Bite` | Swords | 180 | 180 | 20 | 9 | 1.5x | Pi:180 |
| `THSwordSlayerLightning` | Swords | 180 | 198 | 20 | 9 | 2x | Sl:170 Li:10 |
| `THSwordSlayerNature` | Swords | 180 | 198 | 20 | 9 | 2x | Sl:170 Po:10 |
| `FrozenKing_ChainSweep_R` | Swords | 180 | 180 | 20 | 9 | 1.5x | Pi:180 |
| `fallenvalkyrie_swoopattack` | Swords | 180 | 180 | 20 | 9 | 1.5x | Sl:130 Pi:50 |
| `FistGold_FrostFire` | Unarmed | 180 | 222 | 14 | 12.86 | 6x | Bl:80 Fi:12 Fr:88 |
| `AtgeirGold` | Polearms | 182 | 212 | 20 | 9.1 | 2x | Pi:182 |
| `BattleaxeGold` | Axes | 188 | 218 | 22 | 8.55 | 2x | Sl:188 |
| `hive_attack_punch` | Swords | 190 | 190 | 20 | 9.5 | 1.5x | Bl:100 Sp:90 |
| `trollsnow_groundslam` | Swords | 200 | 200 | 20 | 10 | 1.5x | Bl:200 |
| `Barka_WhipFlurry` | Swords | 200 | 200 | 20 | 10 | 1.5x | Bl:100 Fr:100 |
| `trollsnow_groundslam_r` | Swords | 200 | 200 | 20 | 10 | 1.5x | Bl:200 |
| `aspect_bonemass_attack_aoe` | Swords | 200 | 200 | 20 | 10 | 1.5x | Po:200 |
| `aspect_SeekerQueen_Bite` | Swords | 200 | 200 | 20 | 10 | 1.5x | Pi:100 Po:100 |
| `DvergerStaffIce_icebolt` | Swords | 200 | 200 | 15 | 13.33 | 1.5x | Fr:200 |
| `hive_attack_ranged` | Swords | 200 | 200 | 20 | 10 | 1.5x | Sp:200 |
| `dragon_coldbreath` | Swords | 200 | 200 | 20 | 10 | 1.5x | Fr:200 |
| `Fader_Claw_Left` | Swords | 200 | 200 | 20 | 10 | 1.5x | Pi:200 |
| `Fader_Claw_Right` | Swords | 200 | 200 | 20 | 10 | 1.5x | Pi:200 |
| `CrossbowArbalest` | Crossbows | 200 | 209 | 0 | 0 | 1.5x | Pi:200 |
| `hive_attack_aoe` | Swords | 200 | 200 | 20 | 10 | 1.5x | Sp:200 |
| `KnifeGold_BloodLightning` | Knives | 205 | 250 | 14 | 14.64 | 4x | Sl:80 Pi:80 Li:45 |
| `DvergerArbalest_shootAshlands` | Crossbows | 210 | 219 | 0 | 0 | 1.5x | Pi:210 |
| `Fader_Bite` | Swords | 210 | 210 | 20 | 10.5 | 1.5x | Pi:210 |
| `THSwordGold` | Swords | 210 | 240 | 20 | 10.5 | 2x | Sl:210 |
| `fallenvalkyrie_spin` | Swords | 220 | 220 | 20 | 11 | 1.5x | Bl:80 Pi:140 |
| `ElakingMole_AttackClaw2` | Swords | 220 | 220 | 20 | 11 | 1.5x | Sl:40 Bl:80 Po:100 |
| `CrossbowRipperBlood` | Crossbows | 220 | 229 | 0 | 0 | 1.5x | Pi:220 |
| `CrossbowRipper` | Crossbows | 220 | 229 | 0 | 0 | 1.5x | Pi:220 |
| `FrozenKing_P3_ChainSlam_L_double` | Swords | 220 | 220 | 20 | 11 | 1.5x | Bl:120 Fi:50 Fr:50 |
| `ElakingMole_AttackClaw` | Swords | 220 | 220 | 20 | 11 | 1.5x | Sl:40 Bl:80 Po:100 |
| `FrozenKing_P3_ChainWhirl` | Swords | 220 | 220 | 20 | 11 | 1.5x | Bl:120 Fi:50 Fr:50 |
| `FrozenKing_P3_ChainSlam_R_double` | Swords | 220 | 220 | 20 | 11 | 1.5x | Bl:120 Fi:50 Fr:50 |
| `trollsnow_punch` | Swords | 220 | 220 | 20 | 11 | 1.5x | Bl:220 |
| `trollsnow_punch_r` | Swords | 220 | 220 | 20 | 11 | 1.5x | Bl:220 |
| `KnifeGold_FrostFire` | Knives | 222 | 270 | 14 | 15.86 | 4x | Sl:62 Pi:62 Fi:10 Fr:88 |
| `SledgeGold` | Clubs | 225 | 255 | 28 | 8.04 | 2x | Bl:225 |
| `SpearGold_BloodLightning` | Spears | 225 | 270 | 16 | 14.06 | 2x | Pi:180 Li:45 |
| `SwordGold_BloodLightning` | Swords | 225 | 270 | 16 | 14.06 | 2x | Sl:180 Li:45 |
| `MaceGold_BloodLightning` | Clubs | 225 | 270 | 16 | 14.06 | 2x | Bl:180 Li:45 |
| `dragon_spit_shotgun` | Swords | 230 | 230 | 20 | 11.5 | 1.5x | Pi:30 Fr:200 |
| `CrossbowRipperNature` | Crossbows | 230 | 239 | 0 | 0 | 1.5x | Pi:220 Po:10 |
| `CrossbowRipperLightning` | Crossbows | 230 | 239 | 0 | 0 | 1.5x | Pi:220 Li:10 |
| `AxeGold_BloodLightning` | Axes | 231 | 276 | 16 | 14.44 | 2x | Sl:186 Li:45 |
| `AtgeirGold_BloodLightning` | Polearms | 237 | 282 | 20 | 11.85 | 2x | Pi:192 Li:45 |
| `SwordGold_FrostFire` | Swords | 238 | 286 | 16 | 14.88 | 2x | Sl:138 Fi:12 Fr:88 |
| `SP_StaffFireball` | ElementalMagic | 240 | 258 | 0 | 0 | 2x | Bl:120 Fi:120 |
| `FW_StaffFireball` | ElementalMagic | 240 | 258 | 0 | 0 | 2x | Bl:120 Fi:120 |
| `SeekerQueen_Bite` | Swords | 240 | 240 | 20 | 12 | 1.5x | Pi:140 Po:100 |
| `Barka_WhipSlam` | Swords | 240 | 240 | 20 | 12 | 1.5x | Bl:100 Pi:100 Fr:40 |
| `StaffFireball` | ElementalMagic | 240 | 258 | 0 | 0 | 2x | Bl:120 Fi:120 |
| `MaceGold_FrostFire` | Clubs | 242 | 290 | 16 | 15.12 | 2x | Bl:142 Fi:12 Fr:88 |
| `BattleaxeGold_BloodLightning` | Axes | 243 | 288 | 22 | 11.05 | 2x | Sl:198 Li:45 |
| `AxeGold_FrostFire` | Axes | 244 | 292 | 16 | 15.25 | 2x | Sl:144 Fi:12 Fr:88 |
| `AtgeirGold_FrostFire` | Polearms | 248 | 296 | 20 | 12.4 | 2x | Pi:148 Fi:12 Fr:88 |
| `SpearGold_FrostFire` | Spears | 248 | 296 | 16 | 15.5 | 2x | Pi:148 Fi:12 Fr:88 |
| `FrozenKing_ChainFlurry` | Swords | 250 | 250 | 20 | 12.5 | 1.5x | Bl:250 |
| `FrozenKing_ChainRush` | Swords | 250 | 250 | 20 | 12.5 | 1.5x | Bl:125 Pi:125 |
| `DvergerArbalest_shootDeepNorth` | Crossbows | 250 | 259 | 0 | 0 | 1.5x | Pi:250 |
| `BattleaxeGold_FrostFire` | Axes | 254 | 302 | 22 | 11.55 | 2x | Sl:154 Fi:12 Fr:88 |
| `Asksvin_Turnaround` | Swords | 260 | 260 | 20 | 13 | 1.5x | Sl:130 Pi:130 |
| `Barka_HeavySwing` | Swords | 260 | 260 | 20 | 13 | 1.5x | Bl:160 Fr:100 |
| `CrossbowGold` | Crossbows | 264 | 288 | 0 | 0 | 1.5x | Pi:264 |
| `THSwordGold_BloodLightning` | Swords | 265 | 310 | 20 | 13.25 | 2x | Sl:220 Li:45 |
| `Barka_Backslam` | Swords | 270 | 270 | 20 | 13.5 | 1.5x | Bl:190 Fr:80 |
| `SledgeGold_BloodLightning` | Clubs | 280 | 325 | 28 | 10 | 2x | Bl:235 Li:45 |
| `Barka_SlamDrive` | Swords | 280 | 280 | 20 | 14 | 1.5x | Bl:180 Fr:100 |
| `THSwordGold_FrostFire` | Swords | 286 | 334 | 20 | 14.3 | 2x | Sl:186 Fi:12 Fr:88 |
| `SledgeGold_FrostFire` | Clubs | 300 | 348 | 28 | 10.71 | 2x | Bl:200 Fi:12 Fr:88 |
| `StaffThunderBlood` | ElementalMagic | 300 | 360 | 0 | 0 | 2x | Li:300 |
| `CrossbowGold_BloodLightning` | Crossbows | 319 | 358 | 0 | 0 | 1.5x | Pi:274 Li:45 |
| `CrossbowGold_FrostFire` | Crossbows | 332 | 374 | 0 | 0 | 1.5x | Pi:232 Fi:12 Fr:88 |
| `SwordCheat` | Swords | 10000 | 10000 | 10 | 1000 | 2x | Sl:10000 |

## 2. Shields (23 items)
| Prefab | Block Power | Max Block | Deflect | Parry Bonus | Move Mod |
| :--- | ---: | ---: | ---: | ---: | ---: |
| `ShieldWood` | 6 | 18 | 20 | 1.5x | -0.05 |
| `ShieldWoodTower` | 10 | 22 | 100 | 0x | -0.1 |
| `ShieldBronzeBuckler` | 16 | 28 | 30 | 2.5x | -0.05 |
| `ShieldIronBuckler` | 28 | 40 | 30 | 2.5x | -0.05 |
| `ShieldBoneTower` | 32 | 44 | 100 | 0x | -0.1 |
| `ShieldIronSquare` | 35 | 47 | 30 | 1x | -0.2 |
| `ShieldBanded` | 42 | 54 | 40 | 1.5x | -0.05 |
| `ShieldRoots` | 48 | 60 | 40 | 1.5x | 0 |
| `ShieldIronTower` | 52 | 64 | 100 | 0x | -0.1 |
| `ShieldSilver` | 60 | 72 | 40 | 1.5x | -0.05 |
| `ShieldSerpentscale` | 60 | 72 | 100 | 0x | -0.1 |
| `ShieldBlackmetal` | 78 | 90 | 50 | 1.5x | -0.05 |
| `ShieldCarapaceBuckler` | 78 | 90 | 50 | 2.5x | -0.05 |
| `ShieldGoldBuckler` | 88 | 100 | 30 | 2.5x | -0.05 |
| `ShieldCarapace` | 96 | 108 | 60 | 1.5x | -0.05 |
| `SP_ShieldBlackmetalTower` | 104 | 116 | 150 | 0x | -0.1 |
| `FW_ShieldBlackmetalTower` | 104 | 116 | 150 | 0x | -0.1 |
| `ShieldBlackmetalTower` | 104 | 116 | 150 | 0x | -0.1 |
| `ShieldFlametal` | 114 | 126 | 50 | 1.5x | -0.05 |
| `ShieldKnight` | 120 | 120 | 40 | 1.5x | -0.05 |
| `ShieldGold` | 132 | 144 | 50 | 1.5x | -0.05 |
| `ShieldFlametalTower` | 140 | 152 | 150 | 0x | -0.1 |
| `ShieldGoldTower` | 158 | 170 | 150 | 0x | -0.1 |

## 3. Armor Pieces (182 items)
| Prefab | Slot | Base Armor | Max Armor | Move Mod |
| :--- | :--- | ---: | ---: | ---: |
| `ArmorTunic9` | Chest | 1 | 4 | 0 |
| `HelmetHat4` | Helmet | 1 | 7 | 0 |
| `ArmorTunic6` | Chest | 1 | 4 | 0 |
| `FW_CapeWolf` | Shoulder | 1 | 4 | 0 |
| `HelmetHat7` | Helmet | 1 | 7 | 0 |
| `CapeWolf` | Shoulder | 1 | 4 | 0 |
| `CapeLox` | Shoulder | 1 | 4 | 0 |
| `ArmorDress10` | Chest | 1 | 4 | 0 |
| `SP_ArmorDress1` | Chest | 1 | 4 | 0 |
| `ArmorDress1` | Chest | 1 | 4 | 0 |
| `ArmorRagsChest` | Chest | 1 | 2 | 0 |
| `ArmorDress4` | Chest | 1 | 4 | 0 |
| `ArmorDress9` | Chest | 1 | 4 | 0 |
| `HelmetCelebration` | Helmet | 1 | 7 | 0 |
| `ArmorTunic4` | Chest | 1 | 4 | 0 |
| `ArmorTunic3` | Chest | 1 | 4 | 0 |
| `HelmetHat2` | Helmet | 1 | 7 | 0 |
| `ArmorDress7` | Chest | 1 | 4 | 0 |
| `CapeLinen` | Shoulder | 1 | 4 | 0 |
| `CapeDeerHide` | Shoulder | 1 | 4 | 0 |
| `HelmetStrawHat` | Helmet | 1 | 7 | 0 |
| `ArmorHarvester1` | Chest | 1 | 4 | 0 |
| `HelmetHat9` | Helmet | 1 | 7 | 0 |
| `HelmetYule` | Helmet | 1 | 1 | 0 |
| `HelmetHat6` | Helmet | 1 | 7 | 0 |
| `HelmetPointyHat` | Helmet | 1 | 7 | 0 |
| `HelmetRootCrown` | Helmet | 1 | 7 | 0 |
| `ArmorRagsLegs` | Legs | 1 | 2 | 0 |
| `ArmorDress6` | Chest | 1 | 4 | 0 |
| `ArmorTunic7` | Chest | 1 | 4 | 0 |
| `SP_CapeTrollHide` | Shoulder | 1 | 4 | 0 |
| `ArmorHarvester2` | Chest | 1 | 4 | 0 |
| `HelmetMidsummerCrown` | Helmet | 1 | 1 | 0 |
| `ArmorTunic10` | Chest | 1 | 4 | 0 |
| `CapeAsksvin` | Shoulder | 1 | 4 | 0 |
| `CapeOdin` | Shoulder | 1 | 4 | 0 |
| `HelmetOdin` | Helmet | 1 | 4 | 0 |
| `SP_CapeWolf` | Shoulder | 1 | 4 | 0 |
| `CapeFeather` | Shoulder | 1 | 4 | 0 |
| `ArmorTunic1` | Chest | 1 | 4 | 0 |
| `ArmorDress3` | Chest | 1 | 4 | 0 |
| `SP_CapeLinen` | Shoulder | 1 | 4 | 0 |
| `CapeTrollHide` | Shoulder | 1 | 4 | 0 |
| `HelmetHat1` | Helmet | 1 | 7 | 0 |
| `ArmorDress5` | Chest | 1 | 4 | 0 |
| `FW_CapeLinen` | Shoulder | 1 | 4 | 0 |
| `HelmetHat8` | Helmet | 1 | 7 | 0 |
| `CapeTest` | Shoulder | 1 | 4 | 0 |
| `FW_CapeTrollHide` | Shoulder | 1 | 4 | 0 |
| `ArmorDress8` | Chest | 1 | 4 | 0 |
| `HelmetHat3` | Helmet | 1 | 7 | 0 |
| `HelmetHat5` | Helmet | 1 | 7 | 0 |
| `SP_ArmorTunic5` | Chest | 1 | 4 | 0 |
| `ArmorTunic2` | Chest | 1 | 4 | 0 |
| `ArmorTunic5` | Chest | 1 | 4 | 0 |
| `ArmorTunic8` | Chest | 1 | 4 | 0 |
| `HelmetHat10` | Helmet | 1 | 7 | 0 |
| `HelmetSweatBand` | Helmet | 1 | 4 | 0 |
| `ArmorDress2` | Chest | 1 | 4 | 0 |
| `ArmorLeatherLegs` | Legs | 2 | 8 | 0 |
| `HelmetDverger` | Helmet | 2 | 2 | 0 |
| `HelmetLeather` | Helmet | 2 | 8 | 0 |
| `SP_ArmorLeatherLegs` | Legs | 2 | 8 | 0 |
| `ArmorLeatherChest` | Chest | 2 | 8 | 0 |
| `ArmorTrollLeatherLegs` | Legs | 6 | 12 | 0 |
| `ArmorTrollLeatherChest` | Chest | 6 | 12 | 0 |
| `FW_ArmorTrollLeatherChest` | Chest | 6 | 12 | 0 |
| `FW_ArmorTrollLeatherLegs` | Legs | 6 | 12 | 0 |
| `SP_ArmorTrollLeatherChest` | Chest | 6 | 12 | 0 |
| `SP_ArmorTrollLeatherLegs` | Legs | 6 | 12 | 0 |
| `HelmetTrollLeather` | Helmet | 6 | 12 | 0 |
| `ArmorBerserkerChest` | Chest | 7 | 13 | 0 |
| `HelmetBerserkerHood` | Helmet | 7 | 13 | 0 |
| `ArmorBerserkerLegs` | Legs | 7 | 13 | 0 |
| `SP_HelmetBronze` | Helmet | 8 | 14 | 0 |
| `HelmetBronze` | Helmet | 8 | 14 | 0 |
| `FW_HelmetBronze` | Helmet | 8 | 14 | 0 |
| `ArmorRootChest` | Chest | 8 | 14 | -0.02 |
| `ArmorBronzeLegs` | Legs | 8 | 14 | -0.05 |
| `FW_ArmorBronzeLegs` | Legs | 8 | 14 | -0.05 |
| `SP_ArmorBronzeLegs` | Legs | 8 | 14 | -0.05 |
| `HelmetFishingHat` | Helmet | 8 | 20 | 0 |
| `HelmetRoot` | Helmet | 8 | 14 | 0 |
| `ArmorBronzeChest` | Chest | 8 | 14 | -0.05 |
| `FW_ArmorBronzeChest` | Chest | 8 | 14 | -0.05 |
| `SP_ArmorBronzeChest` | Chest | 8 | 14 | -0.05 |
| `ArmorRootLegs` | Legs | 8 | 14 | -0.02 |
| `ArmorFenringChest` | Chest | 10 | 16 | 0.03 |
| `FW_ArmorFenringLegs` | Legs | 10 | 16 | 0.03 |
| `StoneGolem_spikes` | Chest | 10 | 10 | 0 |
| `ArmorFenringLegs` | Legs | 10 | 16 | 0.03 |
| `HelmetFenring` | Helmet | 10 | 16 | 0.03 |
| `FW_ArmorFenringChest` | Chest | 10 | 16 | 0.03 |
| `StoneGolem_clubs` | Chest | 10 | 10 | 0 |
| `SP_ArmorFenringChest` | Chest | 10 | 16 | 0.03 |
| `StoneGolem_hat` | Helmet | 10 | 10 | 0 |
| `SP_ArmorFenringLegs` | Legs | 10 | 16 | 0.03 |
| `CapeDeepNorthMage` | Shoulder | 12 | 18 | 0 |
| `CapeDeepNorth` | Shoulder | 12 | 18 | 0 |
| `HelmetBerserkerUndead` | Helmet | 12 | 18 | 0 |
| `CapeAsh` | Shoulder | 12 | 18 | 0 |
| `ArmorIronLegs` | Legs | 14 | 20 | -0.05 |
| `HelmetIron` | Helmet | 14 | 20 | 0 |
| `ArmorIronChest` | Chest | 14 | 20 | -0.05 |
| `SP_ArmorMageLegs` | Legs | 16 | 22 | -0.02 |
| `ArmorMageLegs` | Legs | 16 | 22 | -0.02 |
| `HelmetMage` | Helmet | 16 | 22 | 0 |
| `HelmetLox` | Helmet | 16 | 22 | 0 |
| `ArmorMageChest` | Chest | 16 | 22 | -0.02 |
| `ArmorLoxChest` | Chest | 16 | 22 | 0 |
| `FW_ArmorMageLegs` | Legs | 16 | 22 | -0.02 |
| `FW_ArmorMageChest` | Chest | 16 | 22 | -0.02 |
| `SP_ArmorMageChest` | Chest | 16 | 22 | -0.02 |
| `ArmorLoxLegs` | Legs | 16 | 22 | 0 |
| `ArmorBerserkerUndeadChest` | Chest | 18 | 24 | 0 |
| `ArmorBerserkerUndeadLegs` | Legs | 18 | 24 | 0 |
| `SP_ArmorMageLegs_Ashlands` | Legs | 19 | 25 | -0.02 |
| `SP_ArmorMageChest_Ashlands` | Chest | 19 | 25 | -0.02 |
| `FW_ArmorMageLegs_Ashlands` | Legs | 19 | 25 | -0.02 |
| `ArmorMageLegs_Ashlands` | Legs | 19 | 25 | -0.02 |
| `ArmorMageChest_Ashlands` | Chest | 19 | 25 | -0.02 |
| `FW_ArmorMageChest_Ashlands` | Chest | 19 | 25 | -0.02 |
| `HelmetMage_Ashlands` | Helmet | 19 | 25 | 0 |
| `ArmorWolfChest` | Chest | 20 | 26 | -0.05 |
| `GoblinShaman_Headdress_feathers` | Helmet | 20 | 20 | 0 |
| `HelmetDrake` | Helmet | 20 | 26 | 0 |
| `ArmorWolfLegs` | Legs | 20 | 26 | -0.05 |
| `GoblinShaman_Headdress_antlers` | Helmet | 20 | 20 | 0 |
| `ArmorDeepNorthMagelegs` | Legs | 22 | 28 | -0.02 |
| `HelmetDNMage` | Helmet | 22 | 28 | 0 |
| `ArmorDeepNorthMageChest` | Chest | 22 | 28 | -0.02 |
| `ArmorPaddedGreaves` | Legs | 26 | 32 | -0.05 |
| `SP_ArmorPaddedGreaves` | Legs | 26 | 32 | -0.05 |
| `SP_ArmorPaddedCuirass` | Chest | 26 | 32 | -0.05 |
| `FW_ArmorPaddedCuirass` | Chest | 26 | 32 | -0.05 |
| `FW_ArmorPaddedGreaves` | Legs | 26 | 32 | -0.05 |
| `HelmetPadded` | Helmet | 26 | 32 | 0 |
| `ArmorPaddedCuirass` | Chest | 26 | 32 | -0.05 |
| `ArmorAshlandsMediumlegs` | Legs | 28 | 34 | 0 |
| `ArmorAshlandsMediumChest` | Chest | 28 | 34 | 0 |
| `HelmetAshlandsMediumHood` | Helmet | 28 | 34 | 0 |
| `ArmorCarapaceLegs` | Legs | 32 | 38 | -0.05 |
| `HelmetCarapace` | Helmet | 32 | 38 | 0 |
| `ArmorCarapaceChest` | Chest | 32 | 38 | -0.05 |
| `HelmetDNMediumHood` | Helmet | 34 | 40 | 0 |
| `ArmorDeepNorthMediumChest` | Chest | 34 | 40 | 0 |
| `ArmorDeepNorthMediumlegs` | Legs | 34 | 40 | 0 |
| `ArmorFlametalLegs` | Legs | 38 | 44 | -0.05 |
| `HelmetFlametal` | Helmet | 38 | 44 | 0 |
| `ArmorFlametalChest` | Chest | 38 | 44 | -0.05 |
| `ArmorDeepNorthHeavylegs` | Legs | 44 | 50 | 0 |
| `ArmorDeepNorthHeavyChest` | Chest | 44 | 50 | 0 |
| `HelmetDNHeavy` | Helmet | 44 | 50 | 0 |
| `HelmetCrownofValheim` | Helmet | 50 | 50 | 0.05 |
| `GoblinArmband` | Chest | 60 | 75 | 0 |
| `JotunHairMale7` | Helmet | 60 | 75 | 0 |
| `JotunHairMale5` | Helmet | 60 | 75 | 0 |
| `JotunHairFemale` | Helmet | 60 | 75 | 0 |
| `GoblinLoin` | Legs | 60 | 75 | 0 |
| `JotunHairMale3` | Helmet | 60 | 75 | 0 |
| `DvergerHairMale` | Helmet | 60 | 75 | 0 |
| `JotunHairMale` | Helmet | 60 | 75 | 0 |
| `GoblinBrute_ShoulderGuard` | Shoulder | 60 | 75 | 0 |
| `DvergerSuitArbalest` | Chest | 60 | 75 | 0 |
| `DvergerSuitFire` | Chest | 60 | 75 | 0 |
| `GoblinShoulders` | Chest | 60 | 75 | 0 |
| `JotunHairMale2` | Helmet | 60 | 75 | 0 |
| `GoblinBrute_ArmGuard` | Chest | 60 | 75 | 0 |
| `JotunHairMale4` | Helmet | 60 | 75 | 0 |
| `DvergerSuitSupport` | Chest | 60 | 75 | 0 |
| `GoblinBrute_HipCloth` | Legs | 60 | 75 | 0 |
| `GoblinHelmet` | Chest | 60 | 75 | 0 |
| `DvergerSuitArbalest_Ashlands` | Chest | 60 | 75 | 0 |
| `GoblinBrute_Backbones` | Helmet | 60 | 75 | 0 |
| `GoblinLegband` | Chest | 60 | 75 | 0 |
| `DvergerHairMale_Redbeard` | Helmet | 60 | 75 | 0 |
| `DvergerSuitIce` | Chest | 60 | 75 | 0 |
| `GoblinBrute_ExecutionerCap` | Helmet | 60 | 75 | 0 |
| `JotunHairMale6` | Helmet | 60 | 75 | 0 |
| `JotunHairMale8` | Helmet | 60 | 75 | 0 |
| `DvergerHairFemale_Redhair` | Legs | 60 | 75 | 0 |
| `DvergerHairFemale` | Legs | 60 | 75 | 0 |

## 4. Food & Consumables (88 items)
| Prefab | HP | Stamina | Eitr | Total Pool | Duration (s) | Regen |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: |
| `Raspberry` | 7 | 20 | 0 | 27 | 600 | 1 |
| `Mushroom` | 15 | 15 | 0 | 30 | 900 | 1 |
| `MushroomSmokePuff` | 15 | 15 | 0 | 30 | 900 | 1 |
| `RoyalJelly` | 15 | 15 | 0 | 30 | 900 | 1 |
| `Blueberries` | 8 | 25 | 0 | 33 | 600 | 1 |
| `NeckTailGrilled` | 25 | 8 | 0 | 33 | 1200 | 2 |
| `MushroomBlue` | 20 | 20 | 0 | 40 | 600 | 1 |
| `CookedMeat` | 30 | 10 | 0 | 40 | 1200 | 2 |
| `MushroomYellow` | 10 | 30 | 0 | 40 | 600 | 1 |
| `Carrot` | 10 | 32 | 0 | 42 | 900 | 1 |
| `Honey` | 8 | 35 | 0 | 43 | 900 | 1 |
| `BoarJerky` | 23 | 23 | 0 | 46 | 1800 | 2 |
| `CookedEgg` | 35 | 12 | 0 | 47 | 1200 | 2 |
| `CookedDeerMeat` | 35 | 12 | 0 | 47 | 1200 | 2 |
| `MushroomJotunPuffs` | 25 | 25 | 0 | 50 | 900 | 1 |
| `PulledBear` | 37 | 16 | 0 | 53 | 1800 | 3 |
| `CookedBjornMeat` | 40 | 13 | 0 | 53 | 1200 | 2 |
| `MinceMeatSauce` | 40 | 13 | 0 | 53 | 1500 | 3 |
| `Onion` | 13 | 40 | 0 | 53 | 900 | 1 |
| `Cloudberry` | 13 | 40 | 0 | 53 | 900 | 1 |
| `QueensJam` | 14 | 40 | 0 | 54 | 1200 | 2 |
| `CarrotSoup` | 15 | 45 | 0 | 60 | 1500 | 2 |
| `Fiddleheadfern` | 30 | 30 | 0 | 60 | 900 | 1 |
| `CookedWolfMeat` | 45 | 15 | 0 | 60 | 1200 | 3 |
| `FishCooked` | 45 | 15 | 0 | 60 | 1200 | 2 |
| `DeerStew` | 45 | 15 | 0 | 60 | 1500 | 3 |
| `GlowWorm` | 30 | 30 | 0 | 60 | 600 | 1 |
| `WolfJerky` | 33 | 33 | 0 | 66 | 1800 | 3 |
| `Oat` | 33 | 33 | 0 | 66 | 1800 | 3 |
| `ShocklateSmoothie` | 16 | 50 | 0 | 66 | 1200 | 1 |
| `CookedLoxMeat` | 50 | 16 | 0 | 66 | 1200 | 4 |
| `BlackSoup` | 50 | 17 | 0 | 67 | 1200 | 3 |
| `Lingonberry` | 35 | 35 | 0 | 70 | 900 | 1 |
| `Kale` | 35 | 35 | 0 | 70 | 900 | 1 |
| `TurnipStew` | 18 | 55 | 0 | 73 | 1500 | 2 |
| `Sausages` | 55 | 18 | 0 | 73 | 1500 | 3 |
| `MushroomMagecap` | 25 | 25 | 25 | 75 | 900 | 1 |
| `CookedChickenMeat` | 60 | 20 | 0 | 80 | 1200 | 5 |
| `CookedBugMeat` | 60 | 20 | 0 | 80 | 1200 | 5 |
| `OnionSoup` | 20 | 60 | 0 | 80 | 1200 | 1 |
| `CookedHareMeat` | 60 | 20 | 0 | 80 | 1200 | 5 |
| `CookedSealBlubber` | 60 | 20 | 0 | 80 | 1200 | 5 |
| `WolfMeatSkewer` | 65 | 21 | 0 | 86 | 1500 | 3 |
| `VikingCupcake` | 43 | 43 | 0 | 86 | 1800 | 4 |
| `Eyescream` | 21 | 65 | 0 | 86 | 1500 | 1 |
| `Vineberry` | 30 | 30 | 30 | 90 | 900 | 1 |
| `Bread` | 23 | 70 | 0 | 93 | 1500 | 2 |
| `FishWraps` | 70 | 23 | 0 | 93 | 1500 | 4 |
| `SerpentMeatCooked` | 70 | 23 | 0 | 93 | 1500 | 3 |
| `CookedVoltureMeat` | 70 | 24 | 0 | 94 | 1200 | 6 |
| `CookedAsksvinMeat` | 70 | 24 | 0 | 94 | 1200 | 6 |
| `LoxPie` | 75 | 24 | 0 | 99 | 1800 | 4 |
| `BloodPudding` | 25 | 75 | 0 | 100 | 1800 | 2 |
| `Poteitr` | 35 | 35 | 35 | 105 | 900 | 1 |
| `MeatPlatter` | 80 | 26 | 0 | 106 | 1800 | 5 |
| `HoneyGlazedChicken` | 80 | 26 | 0 | 106 | 1800 | 5 |
| `SerpentStew` | 80 | 26 | 0 | 106 | 1800 | 4 |
| `Salad` | 26 | 80 | 0 | 106 | 1500 | 3 |
| `CookedMooseMeat` | 80 | 27 | 0 | 107 | 1200 | 7 |
| `MagicallyStuffedShroom` | 25 | 12 | 75 | 112 | 1500 | 3 |
| `MisthareSupreme` | 85 | 28 | 0 | 113 | 1500 | 5 |
| `MushroomOmelette` | 28 | 85 | 0 | 113 | 1500 | 3 |
| `SpicyMarmalade` | 30 | 90 | 0 | 120 | 1500 | 4 |
| `FishAndBread` | 30 | 90 | 0 | 120 | 1800 | 3 |
| `YggdrasilPorridge` | 27 | 13 | 80 | 120 | 1500 | 3 |
| `CookedBoneMawSerpentMeat` | 90 | 30 | 0 | 120 | 1500 | 6 |
| `SeekerAspic` | 28 | 14 | 85 | 127 | 1800 | 3 |
| `ScorchingMedley` | 32 | 95 | 0 | 127 | 1500 | 4 |
| `SizzlingBerryBroth` | 28 | 14 | 85 | 127 | 1500 | 4 |
| `FierySvinstew` | 95 | 32 | 0 | 127 | 1500 | 6 |
| `RoastedCrustPie` | 34 | 100 | 0 | 134 | 1800 | 4 |
| `MashedMeat` | 100 | 34 | 0 | 134 | 1500 | 6 |
| `SparklingShroomshake` | 30 | 15 | 90 | 135 | 1500 | 4 |
| `PiquantPie` | 105 | 35 | 0 | 140 | 1800 | 6 |
| `KaleChips` | 35 | 105 | 0 | 140 | 1500 | 5 |
| `SmokedMooseMeat` | 105 | 35 | 0 | 140 | 1500 | 7 |
| `Lingondricka` | 35 | 105 | 0 | 140 | 1500 | 5 |
| `SmokedFish` | 30 | 16 | 95 | 141 | 1500 | 5 |
| `MarinatedGreens` | 32 | 16 | 95 | 143 | 1800 | 4 |
| `MooseKebab` | 110 | 37 | 0 | 147 | 1800 | 7 |
| `OatMilk` | 37 | 110 | 0 | 147 | 1500 | 5 |
| `SealSoup` | 110 | 37 | 0 | 147 | 1800 | 7 |
| `BakedPoteitr` | 34 | 17 | 100 | 151 | 1500 | 5 |
| `Pancakes` | 39 | 115 | 0 | 154 | 1800 | 5 |
| `MeatballsMashedPoteitr` | 35 | 18 | 105 | 158 | 1500 | 5 |
| `FishSoup` | 37 | 18 | 105 | 160 | 1800 | 5 |
| `OvenPancake` | 37 | 18 | 105 | 160 | 1800 | 5 |
| `OatmealLingonberryJam` | 39 | 115 | 85 | 239 | 1800 | 5 |

## 5. Creatures (161 entities)
| Prefab | Group | HP | Walk / Run | Damage Modifiers |
| :--- | :--- | ---: | :--- | :--- |
| `Mistile` |  | 1 | 4 / 4 | Sp:Imm |
| `Neck` |  | 5 | 5 / 5 | Fi:Weak Po:Res Sp:Imm |
| `Chicken` | chicken | 10 | 5 / 6 | Sp:Imm |
| `Hare` |  | 10 | 1 / 7 | Sp:Imm |
| `Boar` | boar | 10 | 5 / 8 | Sp:Imm |
| `Deathsquito` |  | 10 | 5 / 5 | Sp:Imm |
| `Deer` |  | 10 | 5 / 7 | Sp:Imm |
| `Wolf_cub` | wolf | 10 | 5 / 4 | Sp:Imm |
| `Hen` | chicken | 10 | 3 / 6 | Sp:Imm |
| `Boar_piggy` | boar | 10 | 5 / 6 | Sp:Imm |
| `Bat_Swamp` |  | 10 | 5 / 5 | Bl:Res Sl:Res Pi:Res Fi:Weak Fr:Imm Po:Imm Sp:Weak |
| `Bat` |  | 10 | 5 / 5 | Bl:Res Sl:Res Pi:Res Fi:Weak Fr:Imm Po:Imm Sp:Weak |
| `Greyling` |  | 20 | 5 / 4 | Fi:VWeak Po:Res Sp:Imm |
| `Surtling` |  | 20 | 5 / 6 | Fi:Imm Fr:Weak Po:Imm Sp:Imm |
| `TentaRoot` |  | 20 | 0 / 0 | Fi:Weak Fr:Res Po:Imm |
| `SeekerBrood` |  | 20 | 1 / 3 | Bl:Res Sl:Res Pi:Res Sp:Imm |
| `Aspect_TentaRoot` |  | 20 | 0 / 0 | Fi:Weak Fr:Res Po:Imm |
| `Skeleton_Meadows` |  | 30 | 0.5 / 4 | Bl:Weak Pi:Res Fi:Weak Fr:Res Po:Imm |
| `Deer_White` |  | 30 | 5 / 10 | Sp:Imm |
| `Skeleton_Meadows_noarcher` |  | 30 | 0.5 / 4 | Bl:Weak Pi:Res Fi:Weak Fr:Res Po:Imm |
| `TentaRoot_wild` |  | 30 | 0 / 0 | Fi:Weak Fr:Res Po:Imm |
| `Skeleton_NoArcher` |  | 40 | 0.5 / 4 | Bl:Weak Pi:Res Fi:Weak Fr:Res Po:Imm |
| `Skeleton_aspect` |  | 40 | 0.5 / 4 | Bl:Weak Pi:Res Fi:Weak Fr:Res Po:Imm |
| `Greydwarf` |  | 40 | 5 / 6 | Fi:VWeak Po:Res Sp:Imm |
| `Skeleton` |  | 40 | 0.5 / 4 | Bl:Weak Pi:Res Fi:Weak Fr:Res Po:Imm |
| `BlobFrost` |  | 50 | 5 / 2 | Bl:Weak Sl:Res Pi:Res Fi:Weak Fr:VRes Li:Weak Po:Imm |
| `Blob` |  | 50 | 5 / 2 | Bl:Weak Sl:Res Pi:Res Fi:Res Fr:Weak Li:Weak Po:Imm |
| `BlobMorkMini` |  | 50 | 10 / 4 | Bl:Weak Sl:Res Pi:Res Fi:Res Fr:Weak Li:Weak Po:Imm |
| `BlobAspect` |  | 50 | 5 / 2 | Bl:Weak Sl:Res Pi:Res Fi:Res Fr:Weak Li:Weak Po:Imm |
| `Tick` |  | 50 | 5 / 8 | Pi:Weak Sp:Imm |
| `Ulv` |  | 50 | 5 / 8 | Fi:VRes Po:Weak |
| `Charred_Twitcher_Summoned` |  | 50 | 1 / 6 | Pi:Res Fi:VRes Po:Imm Sp:Weak |
| `Charred_Melee_Fader` |  | 50 | 1.5 / 4 | Pi:Res Fi:Imm Po:Imm Sp:Weak |
| `Charred_Archer_Fader` |  | 50 | 1.5 / 4 | Pi:Res Fi:Imm Po:Imm Sp:Weak |
| `Leech` |  | 60 | 5 / 2 | Fi:Imm Po:Res Sp:Imm |
| `Leech_cave` |  | 60 | 5 / 2 | Fi:Imm Po:Res Sp:Imm |
| `Ghost` |  | 60 | 5 / 4 | Bl:Res Sl:Res Pi:Res Po:Imm Sp:Weak |
| `Skeleton_Swamps_noarcher` |  | 60 | 0.5 / 4 | Bl:Weak Pi:Res Fi:Weak Fr:Res Po:Imm |
| `Ghost_sleeping` |  | 60 | 5 / 4 | Bl:Res Sl:Res Pi:Res Po:Imm Sp:Weak |
| `Greydwarf_Shaman` |  | 60 | 5 / 4 | Fi:VWeak Po:Res Sp:Imm |
| `Skeleton_Swamps` |  | 60 | 0.5 / 4 | Bl:Weak Pi:Res Fi:Weak Fr:Res Po:Imm |
| `Ghost_old` |  | 60 | 5 / 4 | Bl:Res Sl:Res Pi:Res Po:Imm Sp:Weak |
| `Skeleton_Mountains` |  | 75 | 0.5 / 4 | Bl:Weak Pi:Res Fi:Weak Fr:Res Po:Imm |
| `Skeleton_Mountains_noarcher` |  | 75 | 0.5 / 4 | Bl:Weak Pi:Res Fi:Weak Fr:Res Po:Imm |
| `Wolf` | wolf | 80 | 5 / 8 | Sp:Imm |
| `Tendril` |  | 80 | 0 / 0 | Fi:Weak Fr:Res Po:Imm |
| `Skeleton_Poison` |  | 100 | 0.5 / 4 | Bl:Weak Pi:Res Fi:Weak Fr:Res Po:Imm |
| `FrostWisp` |  | 100 | 5 / 5 | Bl:Res Sl:Res Pi:Res Fi:Weak Fr:Imm Po:Imm Sp:Weak |
| `Draugr` |  | 100 | 5 / 5 | Fi:Res Po:Imm |
| `BlobTar` |  | 100 | 5 / 3 | Bl:Weak Sl:Res Pi:Res Fi:Weak Fr:Res Po:Imm |
| `Hatchling` |  | 100 | 5 / 3 | Fi:Weak Fr:Imm Sp:Imm |
| `Frysling` |  | 100 | 5 / 6 | Fi:Imm Fr:Weak Po:Imm Sp:Imm |
| `Player` |  | 100 | 1.6 / 7 | Sp:Imm |
| `Draugr_Ranged_sleeping` |  | 100 | 5 / 5 | Fi:Res Po:Imm |
| `Skeleton_DeepNorth` |  | 100 | 0.5 / 4 | Bl:Weak Pi:Res Fi:Weak Fr:Res Po:Imm |
| `Lox_Calf` | lox | 100 | 2 / 6 | Bl:Res Sl:Res Fi:Weak Fr:Res Sp:Imm |
| `Draugr_sleeping` |  | 100 | 5 / 5 | Fi:Res Po:Imm |
| `Draugr_Ranged` |  | 100 | 5 / 5 | Fi:Res Po:Imm |
| `GoblinShaman` |  | 100 | 1 / 2 | Sp:Imm |
| `DvergerTest` |  | 100 | 1 / 2 | Sp:Imm |
| `Greydwarf_Frozen` |  | 100 | 5 / 6 | Fi:VWeak Po:Res Sp:Imm |
| `Wraith` |  | 100 | 5 / 5 | Bl:Res Sl:Res Pi:Res Fi:Weak Fr:Imm Po:Imm Sp:Weak |
| `Greydwarf_Shaman_Frozen` |  | 120 | 5 / 4 | Fi:VWeak Po:Res Sp:Imm |
| `BlobMork` |  | 150 | 5 / 2 | Bl:Weak Sl:Res Pi:Res Fi:Res Fr:Weak Li:Weak Po:Imm |
| `Greydwarf_Elite` |  | 150 | 5 / 5 | Fi:VWeak Po:Res Sp:Imm |
| `BlobElite` |  | 150 | 5 / 2 | Bl:Weak Sl:Res Pi:Res Fi:Res Fr:Weak Li:Weak Po:Imm |
| `GoblinArcher` |  | 175 | 5 / 6 | Sp:Imm |
| `Goblin` |  | 175 | 5 / 6 | Sp:Imm |
| `Seeker` |  | 200 | 5 / 6 | Bl:Res Sl:Res Pi:Res Sp:Imm |
| `Draugr_Elite_sleeping` |  | 200 | 5 / 6 | Fi:Res Po:Imm |
| `Draugr_Elite` |  | 200 | 5 / 6 | Fi:Res Po:Imm |
| `Volture` |  | 200 | 1 / 3 | Fr:Weak Po:Imm |
| `Fenring_Cultist` |  | 200 | 5 / 5 | Fi:Imm Po:Weak |
| `Seal_Pup` |  | 200 | 0.5 / 1 | Sp:Imm |
| `Charred_Archer` |  | 200 | 1.5 / 4 | Pi:Res Fi:VRes Po:Imm Sp:Weak |
| `Charred_Twitcher` |  | 220 | 1 / 6 | Pi:Res Fi:VRes Po:Imm Sp:Weak |
| `staff_greenroots_tentaroot` |  | 250 | 0 / 0 | Fi:Res Po:Imm |
| `GoblinDeepNorth` |  | 250 | 5 / 6 | Sp:Imm |
| `BlobLava` |  | 300 | 5 / 2 | Bl:Weak Pi:Res Fi:Imm Fr:Weak Li:Weak Po:Res |
| `Fenring` |  | 300 | 5 / 7 | Fi:Weak Po:Res |
| `DvergerMageFire` |  | 350 | 2 / 4 | Fi:Res Fr:Res Sp:Imm |
| `Elaking` |  | 350 | 1.6 / 6 | Fi:Weak Fr:Res Sp:Imm |
| `DvergerMageIce` |  | 350 | 2 / 4 | Fi:Res Fr:Res Sp:Imm |
| `DvergerMage` |  | 350 | 2 / 4 | Fi:Res Fr:Res Sp:Imm |
| `ElakingLantern` |  | 350 | 1.6 / 6 | Fi:Weak Fr:Res Sp:Imm |
| `Dverger` |  | 350 | 2 / 7 | Sp:Imm |
| `DvergerMageSupport` |  | 350 | 2 / 4 | Fi:Res Fr:Res Sp:Imm |
| `Skeleton_Friendly` |  | 400 | 0.5 / 4 | Bl:Weak Pi:Res Fi:Weak Fr:Res Po:Imm |
| `Serpent` |  | 400 | 5 / 4 | Fi:Imm Fr:Weak Po:Res Sp:Imm |
| `Seal` |  | 400 | 2 / 3 | Fi:Weak Sp:Imm |
| `Writhan` |  | 400 | 1 / 2 | Bl:Res Sl:Weak Fi:Res Po:Imm |
| `Asksvin_hatchling` | asksvin | 400 | 3 / 9 | Fi:Res Po:Res Sp:Imm |
| `Eikthyr` |  | 500 | 5 / 8 |  |
| `Bjorn` | bjorn | 500 | 1.5 / 7 | Bl:Res Pi:Res Fi:Weak Fr:Res Sp:Imm |
| `Bjorn_sleeping` | bjorn | 500 | 1.5 / 7 | Bl:Res Pi:Res Fi:Weak Fr:Res Sp:Imm |
| `Ghost_Void` |  | 600 | 5 / 4 | Bl:Res Sl:Res Pi:Res Po:Imm Sp:Weak |
| `Troll_sleeping` |  | 600 | 5 / 6 | Bl:Res Pi:Weak Sp:Imm |
| `Troll` |  | 600 | 5 / 6 | Bl:Res Pi:Weak Sp:Imm |
| `Charred_Melee` |  | 600 | 1.5 / 4 | Pi:Res Fi:VRes Po:Imm Sp:Weak |
| `Skeleton_Hildir_nochest` |  | 600 | 0.5 / 4 | Bl:Weak Pi:Res Fi:Imm Fr:Weak Po:Imm |
| `Charred_Mage` |  | 600 | 1.5 / 4 | Pi:Res Fi:VRes Fr:Res Po:Imm Sp:Weak |
| `BogWitchKvastur` |  | 700 | 5 / 6 | Fi:VWeak Po:Imm Sp:Imm |
| `ShadowPerson` |  | 750 | 1.6 / 7 |  |
| `FallenWarrior` |  | 750 | 1.6 / 7 | Bl:Res Sl:Res Pi:Res Fi:Res Po:Imm Sp:Weak |
| `GoblinBrute` |  | 800 | 5 / 5 | Sp:Imm |
| `JotunWitch` |  | 800 | 1.5 / 4 | Fi:Weak Fr:VRes Po:Imm Sp:Imm |
| `StoneGolem` |  | 800 | 5 / 4 | Sl:Res Pi:Res Fi:Imm Fr:Imm Po:Imm Sp:Imm |
| `Wolf_spiritcaller` |  | 800 | 5 / 8 | Sp:Imm |
| `Asksvin` | asksvin | 800 | 3 / 9 | Fi:Res Po:Res Sp:Imm |
| `Abomination` |  | 800 | 4 / 5 | Bl:Res Pi:VRes Fi:Weak Fr:Imm Po:Imm Sp:Imm |
| `GoblinBrute_Hildir` |  | 800 | 5 / 5 | Sp:Imm |
| `Moose_calf` | moose | 1000 | 2.2 / 12.6 | Bl:Res Sl:Res Fi:Weak Fr:Res Sp:Imm |
| `DvergerAshlands` |  | 1000 | 2 / 7 | Sp:Imm |
| `Lox` | lox | 1000 | 2 / 7 | Bl:Res Sl:Res Fi:Weak Fr:Res Sp:Imm |
| `Tendril_back` |  | 1000 | 0 / 0 | Bl:Imm Sl:Imm Pi:Imm Fi:Imm Fr:Imm Li:Imm Po:Imm Sp:Imm |
| `Moose` | moose | 1000 | 2.2 / 12.6 | Bl:Res Sl:Res Fi:Weak Fr:Res Sp:Imm |
| `Goblin_Gem` |  | 1000 | 5 / 12 | Sp:Imm |
| `Boar_spiritcaller` |  | 1000 | 5 / 8 | Sp:Imm |
| `Moose_spiritcaller` |  | 1100 | 2.2 / 12.6 | Bl:Res Sl:Res Fi:Weak Fr:Res Sp:Imm |
| `BonemawSerpent` |  | 1100 | 5 / 8 | Fi:Imm Fr:Weak Po:Res Sp:Imm |
| `Skeleton_Hildir` |  | 1200 | 0.5 / 4 | Bl:Weak Pi:Res Fi:Imm Fr:Weak Po:Imm |
| `GoblinShaman_Hildir_nochest` |  | 1200 | 1 / 2 | Sp:Imm |
| `Unbjorn` | bjorn | 1200 | 1.5 / 7 | Bl:Res Sl:Res Pi:Res Fi:Weak Fr:Res Po:Imm Sp:Weak |
| `JotunWarriorDualWield` |  | 1300 | 2 / 4 | Pi:Res Fr:VRes Po:Imm |
| `JotunWarrior` |  | 1300 | 2 / 4 | Pi:Res Fr:VRes Po:Imm |
| `ElakingMole` |  | 1400 | 1.5 / 2 | Fr:Res Sp:Imm |
| `SeekerBrute` |  | 1500 | 2 / 6 | Bl:Res Sl:Res Pi:Res Sp:Imm |
| `FallenValkyrie` |  | 1500 | 10 / 20 | Fi:Res Po:Imm Sp:Weak |
| `Gjall` |  | 1500 | 5 / 2 | Fi:Res Sp:Imm |
| `Aspect_Moder` |  | 1500 | 5 / 6 | Fi:Weak Fr:Imm Sp:Imm |
| `DvergerDeepNorth` |  | 1500 | 2 / 7 | Sp:Imm |
| `Bjorn_spiritcaller` |  | 1500 | 1.5 / 7 | Bl:Res Pi:Res Fi:Weak Fr:Res Sp:Imm |
| `Morgen` |  | 1600 | 3 / 8.6 | Bl:Res Sl:Res Pi:Res Fi:Res Li:Weak |
| `Aspect_Bonemass` |  | 1600 | 5 / 4 | Bl:Weak Sl:Res Pi:VRes Fi:VRes Fr:Weak Po:Imm |
| `Aspect_Elder` |  | 1600 | 5 / 6 | Fi:VWeak Po:Imm Sp:Imm |
| `Morgen_NonSleeping` |  | 1600 | 3 / 8.6 | Bl:Res Sl:Res Pi:Res Fi:Res Li:Weak |
| `Aspect_Fader` |  | 1700 | 4 / 8 | Pi:Res Fi:Imm Sp:Imm |
| `Aspect_Yagluth` |  | 1700 | 5 / 4 | Pi:VRes Fi:Res Po:Imm |
| `Aspect_SeekerQueen` |  | 1700 | 2 / 8 | Pi:Res Sp:Imm |
| `Fenring_Cultist_Hildir_nochest` |  | 1850 | 5 / 5 | Fi:Weak Fr:Imm |
| `Troll_Summoned` |  | 2000 | 5 / 6 | Bl:Res Fi:Imm Fr:Weak Sp:Imm |
| `GoblinBruteBros_nochest` |  | 2100 | 5 / 5 | Sp:Imm |
| `Barka` |  | 2200 | 4 / 6 | Bl:Res Sl:Res Pi:Res Fi:Weak Fr:Res Li:Res Po:Imm Sp:Imm |
| `GoblinShaman_Hildir` |  | 2400 | 1 / 2 | Sp:Imm |
| `gd_king` |  | 2500 | 5 / 6 | Fi:VWeak Po:Imm Sp:Imm |
| `Charred_Melee_Dyrnwyn` |  | 2500 | 1.5 / 4 | Pi:Res Fi:Res Fr:Res Po:Imm Sp:Weak |
| `TrollFrost` |  | 3000 | 2 / 3 | Bl:Res Sl:Res Pi:Res Fi:Imm Fr:Res Sp:Imm |
| `Aspect_Eikthyr` |  | 3000 | 5 / 8 |  |
| `Fenring_Cultist_Hildir` |  | 3700 | 5 / 5 | Fi:Weak Fr:Imm |
| `GoblinBruteBros` |  | 4200 | 5 / 5 | Sp:Imm |
| `Bonemass` |  | 5000 | 5 / 4 | Bl:Weak Sl:Res Pi:VRes Fi:VRes Fr:Weak Po:Imm |
| `TheHive` |  | 5000 | 5 / 3 | Bl:Imm Sl:Imm Pi:Imm Fi:Imm Fr:Imm Li:Imm Po:Imm Sp:Imm |
| `FrozenKing_p2` |  | 7000 | 0 / 0 | Bl:Imm Sl:Imm Pi:Imm Fi:Imm Fr:Imm Li:Imm Po:Imm Sp:Imm |
| `Dragon` |  | 7500 | 5 / 6 | Fi:Weak Fr:Imm Sp:Imm |
| `GoblinKing` |  | 10000 | 5 / 4 | Pi:VRes Fi:Res Po:Imm |
| `Hive` |  | 10000 | 0 / 0 | Bl:Weak Sl:Res Pi:VRes Fi:VRes Fr:Weak Po:Imm |
| `FrozenKing` |  | 10000 | 5 / 8 | Pi:Res Fi:Res Fr:Res Li:Res Sp:Imm |
| `SeekerQueen` |  | 12500 | 2 / 8 | Pi:Res Sp:Imm |
| `Fader` |  | 25000 | 4 / 8 | Pi:Res Fi:Imm Sp:Imm |
| `FrozenKing_p3` |  | 30000 | 5 / 8 | Pi:Res Fi:Res Fr:Res Li:Res Sp:Imm |
| `TrainingDummy` |  | 40000 | 0 / 0 |  |

